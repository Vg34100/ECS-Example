using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Camera3D.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Creatures3D.Components;
using ECS_Base.Mechanics.GardenCrew.Components;
using ECS_Base.Mechanics.GardenCrew.Data;
using ECS_Base.Mechanics.GardenCrew.Systems;
using ECS_Base.Mechanics.Particles.Systems;
using ECS_Base.Mechanics.Rendering.PostProcess;
using ECS_Base.Mechanics.Rendering3D.Data;
using ECS_Base.Mechanics.Terrain3D.Presentation;
using ECS_Base.Mechanics.Rendering3D.Components;
using ECS_Base.Mechanics.Rendering3D.Utilities;
using ECS_Base.Mechanics.Squad.Components;
using ECS_Base.Mechanics.Squad.Data;
using ECS_Base.Mechanics.Squad.Systems;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.Terrain3D.Data;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ECS_Base.Mechanics.GardenCrew.Presentation
{
    /// <summary>
    /// GARDEN CREW's 3D look: the textured terrain, water, props and sky (<see cref="GardenScenery"/>, N64 atlas) and the
    /// four characters from the bundled OBJ models with procedural animation (<see cref="GardenModels"/>) through the
    /// shared <see cref="MeshBatch3D"/>; sites, loot, creatures, the camp and cursor rings stay simple primitives
    /// (<see cref="PrimitiveBatch3D"/>) placed on the terrain. Missing model files fall back to primitives.
    /// Reads gameplay components only.
    /// </summary>
    public class GardenRenderSystem : IDisposable
    {
        private readonly GraphicsDevice _device;
        private readonly PrimitiveBatch3D _batch;
        private readonly MeshBatch3D _mesh;
        private TerrainHeightField _builtFor;
        private VertexBuffer _terrainBuffer, _propsBuffer, _skyBuffer;
        private int _terrainTris, _propsTris, _skyTris;
        private VertexPositionNormalColorTexture[] _water;
        private Texture2D _atlas;
        private GpuModel _model;
        private bool _modelTried;
        private readonly Dictionary<string, List<GardenRigPart>> _rigs = new();
        private TerrainHeightField _terrain;
        private List<(Vector3 P, float R)> _lights = new();
        private float _time;
        private Vector3 _keeper, _camera;
        private bool _hasKeeper;

        // Round 3: retro look, code-built models, ground-hugging shadows.
        private readonly Func<GardenLookLevel> _lookSource;
        private readonly PostProcessStack _post;
        private GardenLookProfile _look = GardenLook.Off;
        private GardenLookLevel _builtLook = (GardenLookLevel)(-1);
        private Texture2D _drawAtlas;
        private bool _ownsDrawAtlas;
        private GpuModel _shaded, _things;
        private Dictionary<ObjModelPart, GardenPartInfo> _thingInfo;
        private readonly Dictionary<string, List<(GpuModelPart Gpu, GardenPartInfo Info)>> _thingRigs = new();
        private readonly List<VertexPositionNormalColorTexture> _shadows = new();
        private readonly Dictionary<int, Vector3> _lastPos = new();
        private float[] _occlusion;
        private float _fogStart, _fogEnd;

        /// <summary>The look in use (for tests and footage logs).</summary>
        public GardenLookLevel Look => _look.Level;

        public static readonly Color DarkGround = new Color(38, 42, 50);
        public static readonly Color LitGround = new Color(150, 142, 100);

        public GardenRenderSystem(GraphicsDevice device, Func<GardenLookLevel> look = null)
        {
            _device = device;
            _batch = new PrimitiveBatch3D(device);
            _mesh = new MeshBatch3D(device);
            _post = new PostProcessStack(device);
            _lookSource = look;
        }

        public void Dispose()
        {
            _batch.Dispose();
            _mesh.Dispose();
            _post.Dispose();
            DisposeStatic();
            DisposeLook();
        }

        private void DisposeLook()
        {
            _things?.Dispose(); _things = null;
            _shaded?.Dispose(); _shaded = null;
            if (_ownsDrawAtlas) _drawAtlas?.Dispose();
            _drawAtlas = null; _ownsDrawAtlas = false;
            _thingRigs.Clear();
            _rigs.Clear();
        }

        /// <summary>Rebuilds what depends on the look: graded atlas, shaded character copy, creature/loot models, baked terrain.</summary>
        private void EnsureLook()
        {
            if (_builtLook == _look.Level) return;
            _builtLook = _look.Level;
            DisposeLook();
            DisposeStatic();
            string dir = System.IO.Path.Combine(AppContext.BaseDirectory, GardenAtlas.Folder);
            string atlasPath = System.IO.Path.Combine(dir, GardenAtlas.AtlasFile);
            _drawAtlas = _atlas;
            if (_atlas != null && _look.UsesAtlasGrade && System.IO.File.Exists(atlasPath))
            {
                try { _drawAtlas = ModelCache3D.LoadMipmapped(_device, atlasPath, _look.Grade); _ownsDrawAtlas = true; }
                catch (Exception ex) { Console.WriteLine($"[garden] atlas grade failed: {ex.Message}"); _drawAtlas = _atlas; }
            }
            if (_atlas == null) return; // no atlas: primitives only
            if (_model != null && _look.ModelBase < .999f)
            {
                float baseLight = _look.ModelBase;
                var copy = _model.Data.Recolored((g, part, v) =>
                {
                    float span = MathF.Max(.01f, g.Bounds.Max.Y - g.Bounds.Min.Y);
                    float t = Math.Clamp((v.Position.Y - g.Bounds.Min.Y) / span, 0f, 1f);
                    return new Color(v.Color.ToVector3() * MathHelper.Lerp(baseLight, 1f, MathF.Sqrt(t)));
                });
                _shaded = ModelCache3D.Upload(_device, copy, part => copy.Materials.TryGetValue(part.Material, out var m) && m.Glow);
            }
            var (data, info) = GardenCreatureModels.Build(_look.ModelBase);
            _thingInfo = info;
            _things = ModelCache3D.Upload(_device, data, part => info.TryGetValue(part, out var i) && i.Glow);
        }

        private void DisposeStatic()
        {
            _terrainBuffer?.Dispose(); _propsBuffer?.Dispose(); _skyBuffer?.Dispose();
            _terrainBuffer = _propsBuffer = _skyBuffer = null;
            _builtFor = null;
        }

        /// <summary>Ground height under a point (0 without terrain).</summary>
        private float G(float x, float z) => _terrain?.HeightAt(x, z) ?? 0f;
        private float G(Vector3 p) => G(p.X, p.Z);

        private void EnsureStatic(World world)
        {
            if (!_modelTried)
            {
                _modelTried = true;
                string dir = System.IO.Path.Combine(AppContext.BaseDirectory, GardenAtlas.Folder);
                _model = ModelCache3D.Get(_device, System.IO.Path.Combine(dir, GardenAtlas.ModelFile));
                _atlas = _model?.Atlas ?? ModelCache3D.Texture(_device, System.IO.Path.Combine(dir, GardenAtlas.AtlasFile));
            }
            EnsureLook();
            if (_terrain == null || ReferenceEquals(_terrain, _builtFor)) return;
            DisposeStatic();
            _builtFor = _terrain;
            var verts = GardenScenery.Terrain(_terrain, _look, out _occlusion);
            _terrainTris = verts.Length / 3;
            if (verts.Length > 0)
            {
                _terrainBuffer = new VertexBuffer(_device, VertexPositionNormalColorTexture.Declaration, verts.Length, BufferUsage.WriteOnly);
                _terrainBuffer.SetData(verts);
            }
            _water = GardenScenery.Water(_terrain);
            var props = GardenScenery.Props(world, _terrain, _look, _occlusion);
            _propsTris = props.Triangles;
            _propsBuffer = props.ToBuffer(_device);
            var sky = GardenScenery.Sky();
            _skyTris = sky.Triangles;
            _skyBuffer = sky.ToBuffer(_device);
        }

        private List<GardenRigPart> Rig(string group)
        {
            if (_model == null) return null;
            if (!_rigs.TryGetValue(group, out var rig)) _rigs[group] = rig = GardenModels.BuildRig(_shaded ?? _model, group);
            return rig;
        }

        /// <summary>Draws a character model standing on <paramref name="feet"/>; false when the model is missing.</summary>
        private bool DrawCharacter(string group, Vector3 feet, float yaw, float scale, in GardenPose pose, Color tint, float emissive, Matrix pre)
        {
            var rig = Rig(group);
            if (rig == null || rig.Count == 0) return false;
            Matrix root = pre * Matrix.CreateScale(scale) * Matrix.CreateRotationY(yaw) * Matrix.CreateTranslation(feet);
            foreach (var part in rig)
                _mesh.Draw(part.Gpu, GardenModels.PartMatrix(part, pose, group) * root, _drawAtlas ?? _model.Atlas, tint, 1f, emissive);
            return true;
        }

        /// <summary>Draws a code-built creature / loot model; false when it is missing (draw primitives instead).</summary>
        private bool DrawThing(string group, Vector3 at, float yaw, float scale, in GardenPose pose, Color tint, float emissive, Matrix pre)
        {
            if (_things == null || group == null) return false;
            if (!_thingRigs.TryGetValue(group, out var rig))
            {
                rig = null;
                var g = _things.Data.Group(group);
                if (g != null)
                {
                    rig = new List<(GpuModelPart, GardenPartInfo)>();
                    foreach (var part in g.Parts)
                    {
                        var gpu = _things.Part(part);
                        if (gpu != null && _thingInfo.TryGetValue(part, out var info)) rig.Add((gpu, info));
                    }
                }
                _thingRigs[group] = rig;
            }
            if (rig == null || rig.Count == 0) return false;
            Matrix root = pre * Matrix.CreateScale(scale) * Matrix.CreateRotationY(yaw) * Matrix.CreateTranslation(at);
            foreach (var (gpu, info) in rig)
                _mesh.Draw(gpu, GardenCreatureModels.PartMatrix(info, pose, group) * root, _drawAtlas, tint, 1f, emissive);
            return true;
        }

        /// <summary>Height of a code-built model (0 when missing).</summary>
        private float ThingHeight(string group) => _things?.Data.Group(group) is { } g ? g.Bounds.Max.Y - g.Bounds.Min.Y : 0f;

        /// <summary>A blob shadow lying on the terrain (fades out into the fog).</summary>
        private void Shadow(Vector3 ground, float radius, float alpha = .28f)
        {
            if (_fogEnd > _fogStart)
            {
                float d = Vector3.Distance(ground, _camera);
                alpha *= 1f - MathHelper.Clamp((d - _fogStart) / (_fogEnd - _fogStart), 0f, 1f);
            }
            TerrainDecal.Disc(_shadows, _terrain, ground, radius, Color.Black, alpha, .05f, 12);
        }

        private float Speed(int id, Vector3 p)
        {
            float speed = _lastPos.TryGetValue(id, out var last) ? new Vector2(p.X - last.X, p.Z - last.Z).Length() * 60f : 0f;
            _lastPos[id] = p;
            return speed > 30f ? 0f : speed;
        }

        private static Render3DEnvironmentComponent Adjust(Render3DEnvironmentComponent env, GardenLookProfile look)
        {
            if (look.Level == GardenLookLevel.Off) return env;
            if (look.FogEnd > look.FogStart && look.FogEnd > 0f) { env.FogStart = look.FogStart; env.FogEnd = look.FogEnd; }
            if (look.FogIsSky) env.FogColor = env.SkyColor;
            Color Scale(Color c, float k) => new Color(c.ToVector3() * k);
            env.SunColor = Scale(env.SunColor, look.SunScale);
            env.AmbientColor = Scale(env.AmbientColor, look.AmbientScale);
            env.FillColor = Scale(env.FillColor, look.AmbientScale);
            if (MathF.Abs(look.SunElevation - 1f) > .001f && env.SunDirection != Vector3.Zero)
            {
                var d = env.SunDirection;
                env.SunDirection = Vector3.Normalize(new Vector3(d.X, d.Y * look.SunElevation, d.Z));
            }
            return env;
        }

        public void Draw(World world)
        {
            Camera3DComponent cam = default;
            bool found = false;
            foreach (var e in world.Query<Camera3DComponent>()) { cam = world.GetComponent<Camera3DComponent>(e); found = true; break; }
            if (!found) return;
            _time += 1f / 60f;

            var level = _lookSource?.Invoke() ?? GardenLookLevel.Off;
            if (level != _look.Level) _look = GardenLook.Get(level);
            var env = Adjust(Render3DEnvironmentComponent.Find(world), _look);
            _fogStart = env.FogStart; _fogEnd = env.FogEnd;
            _terrain = TerrainGround.For(world);
            bool post = _look.Level != GardenLookLevel.Off;
            if (post) _post.BeginScene(_look.Post, env.SkyColor, depth: true);
            else _device.Clear(ClearOptions.Target | ClearOptions.DepthBuffer, env.SkyColor, 1f, 0);
            EnsureStatic(world);
            _shadows.Clear();
            var view = cam.ViewMatrix;
            var projection = cam.ProjectionMatrix(_device.Viewport.AspectRatio);
            _lights = GardenLight.Collect(world);
            _camera = cam.Position;
            _hasKeeper = false;
            foreach (var e in world.Query<KeeperComponent>()) { _keeper = world.GetComponent<Transform3DComponent>(e).Position; _hasKeeper = true; break; }

            // Textured pass: sky, terrain, props, characters.
            _mesh.ApplyEnvironment(env);
            _mesh.Begin(view, projection, cam.Position);
            var atlas = _drawAtlas ?? _atlas;
            if (_skyBuffer != null) _mesh.Draw(_skyBuffer, _skyTris, Matrix.CreateScale(.38f) * Matrix.CreateTranslation(cam.Position.X, 0f, cam.Position.Z), atlas, Color.White, 1f, 0f, unlit: true);
            if (_terrainBuffer != null) _mesh.Draw(_terrainBuffer, _terrainTris, Matrix.Identity, atlas, Color.White);
            if (_propsBuffer != null) _mesh.Draw(_propsBuffer, _propsTris, Matrix.Identity, atlas, Color.White);
            bool keeperModel = DrawKeeperModel(world);
            var modelHelpers = DrawHelperModels(world);
            _mesh.End();

            // Primitives and code-built models share this pass (both batches draw immediately; translucent ones sort at End).
            _mesh.Begin(view, projection, cam.Position);
            _batch.ApplyEnvironment(env);
            _batch.Begin(view, projection, cam.Position);
            if (_terrainBuffer == null) DrawGround(world);
            DrawScenery(world);
            DrawDarkness(world);
            DrawSites(world);
            DrawRound4Sites(world);
            DrawCamp(world);
            DrawCocoons(world);
            DrawLoot(world);
            DrawCreatures(world);
            DrawShowcase(world);
            DrawHelpers(world, modelHelpers);
            if (!keeperModel) DrawKeeper(world);
            else DrawKeeperExtras(world);
            DrawProjectiles(world);
            _batch.Offset = Vector3.Zero;
            Particle3DSystem.DrawAll(world, _batch);
            DrawCursor(world);
            _batch.Offset = Vector3.Zero;
            _batch.End();
            _mesh.End();

            // Blob shadows on the ground (one translucent unlit list).
            if (_shadows.Count >= 3)
            {
                _mesh.Begin(view, projection, cam.Position);
                _mesh.DrawUser(_shadows.ToArray(), _shadows.Count / 3, Matrix.Identity, null, Color.Black, .99f, 0f, unlit: true);
                _mesh.End();
            }

            // Water last (see-through over what lies under it).
            if (_water != null && _water.Length > 0)
            {
                _mesh.Begin(view, projection, cam.Position);
                float shimmer = .9f + MathF.Sin(_time * 1.3f) * .05f;
                _mesh.DrawUser(_water, _water.Length / 3, Matrix.Identity, _drawAtlas ?? _atlas, new Color(shimmer, shimmer, 1f), .72f, .1f);
                _mesh.End();
            }
            if (post) _post.EndScene();
        }

        // ------------------------------------------------------------------ models

        private bool DrawKeeperModel(World world)
        {
            if (_model == null) return false;
            bool drawn = false;
            foreach (var e in world.Query<KeeperComponent>())
            {
                var k = world.GetComponent<KeeperComponent>(e);
                var t = world.GetComponent<Transform3DComponent>(e);
                bool ko = k.KnockedOut;
                bool invuln = world.TryGetComponent<StatsComponent>(e, out var stats) && stats.IsInvulnerable && !ko;
                drawn = true;
                if (invuln && (int)(_time * 20f) % 2 == 0) continue;
                float speed = world.TryGetComponent<ECS_Base.Mechanics.Movement3D.Components.CharacterController3DComponent>(e, out var cc) ? new Vector2(cc.Velocity.X, cc.Velocity.Z).Length() : 0f;
                world.TryGetComponent<SquadLeaderComponent>(e, out var leader);
                var pose = new GardenPose
                {
                    Walk = _time * 11f,
                    Stride = MathHelper.Clamp(speed / GardenRules.KeeperSpeed, 0f, 1f),
                    Time = _time,
                    ArmUp = leader.Whistling ? 1f : 0f,
                    Throw = leader.ThrowCooldown > 0f ? MathHelper.Clamp(leader.ThrowTimer / leader.ThrowCooldown, 0f, 1f) : 0f,
                };
                float bob = MathF.Abs(MathF.Sin(pose.Walk)) * .05f * pose.Stride;
                var feet = new Vector3(t.Position.X, G(t.Position) + bob, t.Position.Z);
                Color tint = Color.Lerp(Color.White, new Color(255, 120, 110), k.HurtFlash * .8f);
                if (Dark(world, t.Position)) tint = Shade(tint, true);
                Matrix pre = ko ? Matrix.CreateRotationX(-MathHelper.PiOver2) * Matrix.CreateTranslation(0f, .25f, 0f) : Matrix.Identity;
                DrawCharacter(GardenModels.Keeper, feet, t.Rotation.Y, GardenModels.KeeperScale, pose, tint, k.HurtFlash * .4f, pre);
            }
            return drawn;
        }

        /// <summary>Draws every helper whose model exists; returns their kinds' coverage (false = draw primitives).</summary>
        private bool DrawHelperModels(World world)
        {
            if (_model == null) return false;
            foreach (var e in world.Query<SquadMemberComponent>())
            {
                var m = world.GetComponent<SquadMemberComponent>(e);
                var t = world.GetComponent<Transform3DComponent>(e);
                var a = world.GetComponent<SquadAbilitiesComponent>(e);
                var kind = (HelperKind)m.Kind;
                string group = GardenModels.GroupOf(kind);
                float scale = GardenModels.ScaleOf(kind);
                var p = t.Position;
                bool moving = m.State == SquadState.Following || (m.State == SquadState.Working && (!m.Arrived || m.Job == SquadJob.Carry));
                bool flying = m.State == SquadState.Thrown || m.State == SquadState.Knocked;
                string thing = GardenHelperModels.GroupOf(kind);
                if (thing != null)
                {
                    DrawNewHelper(world, e, m, a, t, thing, moving, flying);
                    continue;
                }
                bool fairy = kind == HelperKind.Fairy;
                var pose = new GardenPose
                {
                    Walk = m.StateTime * (kind == HelperKind.Golem ? 7f : 16f) + e.Id,
                    Stride = moving && !flying ? 1f : 0f,
                    Time = _time + e.Id * .37f,
                    Flap = _time * 24f + e.Id,
                    FlapAmount = .55f,
                };
                float ground = G(p);
                Vector3 feet;
                if (fairy)
                {
                    var g = _model.Data.Group(group);
                    float mid = g != null ? (g.Bounds.Min.Y + g.Bounds.Max.Y) * .5f : .6f;
                    feet = new Vector3(p.X, p.Y - mid * scale + MathF.Sin(_time * 5f + e.Id) * .06f, p.Z);
                }
                else
                {
                    float hop = moving ? MathF.Abs(MathF.Sin(pose.Walk)) * (kind == HelperKind.Golem ? .03f : .06f) : 0f;
                    feet = new Vector3(p.X, MathF.Max(ground, p.Y - SquadRules.RestHeight(a)) + hop, p.Z);
                }
                Matrix pre = Matrix.Identity;
                if (flying)
                {
                    float mid = .3f;
                    pre = Matrix.CreateTranslation(0f, -mid, 0f) * Matrix.CreateRotationX(t.Rotation.X) * Matrix.CreateTranslation(0f, mid, 0f);
                }
                else if (kind == HelperKind.Golem && moving)
                {
                    // Heavy steps: a little squash on each footfall.
                    float squash = MathF.Max(0f, -MathF.Cos(pose.Walk * 2f)) * .06f;
                    pre = Matrix.CreateScale(1f + squash * .5f, 1f - squash, 1f + squash * .5f);
                }
                bool dark = Dark(world, p) && !fairy;
                Color tint = dark ? Shade(Color.White, true) : Color.White;
                DrawCharacter(group, feet, t.Rotation.Y, scale, pose, tint, fairy ? .35f : 0f, pre);
            }
            return true;
        }

        /// <summary>A round-4 helper (code-built model): walk, carry (arms up), act (ranger strike, scout dig, cotton soak), thrown tumble.</summary>
        private void DrawNewHelper(World world, Entity e, in SquadMemberComponent m, in SquadAbilitiesComponent a, in Transform3DComponent t, string group, bool moving, bool flying)
        {
            var p = t.Position;
            float act = 0f;
            if (world.TryGetComponent<SquadRangedComponent>(e, out var ranged) && ranged.SinceShot < .4f) act = 1f - ranged.SinceShot / .4f;
            else if (m.State == SquadState.Working && m.Job == SquadJob.Site && m.Arrived) act = MathF.Max(0f, MathF.Sin(_time * 7f + e.Id));
            var pose = new GardenPose
            {
                Walk = m.StateTime * 13f + e.Id,
                Stride = moving && !flying ? 1f : 0f,
                Time = _time + e.Id * .37f,
                Act = act,
                Carry = m.State == SquadState.Working && m.Job == SquadJob.Carry && m.Arrived ? 1f : 0f,
            };
            float ground = G(p);
            float hop = moving ? MathF.Abs(MathF.Sin(pose.Walk)) * .05f : 0f;
            // Floaters (cotton) drift a little above the ground and over water instead of at the fliers' hover height.
            float feetY = a.Can(SquadAbility.Fly)
                ? MathF.Max(ground, GardenMap.WaterLevel) + .1f + MathF.Sin(_time * 3f + e.Id) * .04f
                : MathF.Max(ground, p.Y - SquadRules.RestHeight(a)) + hop;
            Matrix pre = Matrix.Identity;
            if (flying) pre = Matrix.CreateTranslation(0f, -.3f, 0f) * Matrix.CreateRotationX(t.Rotation.X) * Matrix.CreateTranslation(0f, .3f, 0f);
            bool dark = Dark(world, p);
            DrawThing(group, new Vector3(p.X, flying ? p.Y - .3f : feetY, p.Z), t.Rotation.Y, 1f, pose, dark ? Shade(Color.White, true) : Color.White, .12f, pre);
        }

        /// <summary>Shadow, whistle beacon and glow round the keeper model.</summary>
        private void DrawKeeperExtras(World world)
        {
            _batch.Offset = Vector3.Zero;
            foreach (var e in world.Query<KeeperComponent>())
            {
                var t = world.GetComponent<Transform3DComponent>(e);
                var g = new Vector3(t.Position.X, G(t.Position), t.Position.Z);
                Shadow(g + new Vector3(0f, .03f, 0f), .5f, .32f);
                if (world.TryGetComponent<SquadLeaderComponent>(e, out var leader) && leader.Whistling)
                    _batch.Sphere(g + new Vector3(0f, 2.15f, 0f), new Vector3(.22f), new Color(255, 120, 90), 0f, 1f, 1f);
            }
        }

        /// <summary>Alpha for a tall box: see-through when it stands between the camera and the keeper.</summary>
        private float Occlusion(Vector3 center, Vector3 size)
        {
            if (!_hasKeeper) return 1f;
            var a = new Vector2(_keeper.X, _keeper.Z);
            var b = new Vector2(_camera.X, _camera.Z);
            var d = b - a;
            float len = d.Length();
            if (len < .01f) return 1f;
            d /= len;
            len = MathF.Min(len, 12f);
            float minX = center.X - size.X / 2f - .4f, maxX = center.X + size.X / 2f + .4f;
            float minZ = center.Z - size.Z / 2f - .4f, maxZ = center.Z + size.Z / 2f + .4f;
            float t0 = 0f, t1 = len;
            if (!Slab(a.X, d.X, minX, maxX, ref t0, ref t1) || !Slab(a.Y, d.Y, minZ, maxZ, ref t0, ref t1)) return 1f;
            return .28f;
        }

        private static bool Slab(float origin, float dir, float min, float max, ref float t0, ref float t1)
        {
            if (MathF.Abs(dir) < 1e-5f) return origin >= min && origin <= max;
            float ta = (min - origin) / dir, tb = (max - origin) / dir;
            if (ta > tb) (ta, tb) = (tb, ta);
            t0 = MathF.Max(t0, ta); t1 = MathF.Min(t1, tb);
            return t0 <= t1;
        }

        private bool Dark(World world, Vector3 p) => GardenLight.IsDark(world, p, _lights);

        private static Color Shade(Color c, bool dark) => dark ? new Color((int)(c.R * .42f), (int)(c.G * .42f), (int)(c.B * .5f)) : c;

        // ------------------------------------------------------------------ ground + scenery

        private void DrawGround(World world)
        {
            var min = GardenRules.BoundsMin; var max = GardenRules.BoundsMax;
            var c = new Vector3((min.X + max.X) / 2f, -.25f, (min.Y + max.Y) / 2f);
            _batch.Cube(c, new Vector3(max.X - min.X + 60f, .5f, max.Y - min.Y + 60f), GardenLayout.GrassColor);
        }

        private void DrawScenery(World world)
        {
            _batch.Offset = Vector3.Zero;
            foreach (var e in world.Query<SceneryComponent>())
            {
                var s = world.GetComponent<SceneryComponent>(e);
                var p = world.GetComponent<Transform3DComponent>(e).Position;
                switch (s.Look)
                {
                    case SceneryLook.Hedge:
                    {
                        float alpha = Occlusion(p, s.Size);
                        _batch.Cube(new Vector3(p.X, p.Y + s.Size.Y / 2f - .2f, p.Z), s.Size + new Vector3(0f, .4f, 0f), s.Color, 0f, alpha);
                        if (alpha >= 1f)
                        {
                            _batch.Cube(new Vector3(p.X, p.Y + s.Size.Y + .02f, p.Z), new Vector3(s.Size.X * .96f, .14f, s.Size.Z * .96f), new Color(78, 140, 80));
                            // Lumpy top so it reads as a bush, not a box.
                            int lumps = Math.Max(2, (int)(MathF.Max(s.Size.X, s.Size.Z) / 1.3f));
                            bool alongX = s.Size.X > s.Size.Z;
                            for (int i = 0; i < lumps; i++)
                            {
                                float t = (i + .5f) / lumps - .5f;
                                var c = new Vector3(p.X + (alongX ? t * s.Size.X : 0f), p.Y + s.Size.Y, p.Z + (alongX ? 0f : t * s.Size.Z));
                                float r = MathF.Min(s.Size.X, s.Size.Z) * (.9f + (i % 3) * .12f);
                                _batch.Sphere(c, new Vector3(r, r * .7f, r), Color.Lerp(s.Color, new Color(90, 150, 80), (i % 2) * .4f));
                            }
                        }
                    }
                        break;
                    case SceneryLook.Shed:
                    {
                        float alpha = Occlusion(p, s.Size);
                        bool dark = Dark(world, p);
                        _batch.Cube(new Vector3(p.X, p.Y + s.Size.Y / 2f - .2f, p.Z), s.Size + new Vector3(0f, .4f, 0f), Shade(s.Color, dark), 0f, alpha);
                        if (alpha >= 1f)
                        {
                            _batch.Cube(new Vector3(p.X, p.Y + s.Size.Y + .03f, p.Z), new Vector3(s.Size.X + .1f, .1f, s.Size.Z + .1f), new Color(90, 74, 66));
                            // Plank seams.
                            bool alongX = s.Size.X > s.Size.Z;
                            float len = alongX ? s.Size.X : s.Size.Z;
                            for (float u = -len / 2f + 1.2f; u < len / 2f; u += 1.2f)
                            {
                                var off = alongX ? new Vector3(u, 0f, 0f) : new Vector3(0f, 0f, u);
                                _batch.Cube(new Vector3(p.X, p.Y + s.Size.Y / 2f, p.Z) + off, alongX ? new Vector3(.06f, s.Size.Y, s.Size.Z + .04f) : new Vector3(s.Size.X + .04f, s.Size.Y, .06f), Shade(new Color(84, 66, 58), dark));
                            }
                        }
                    }
                        break;
                    case SceneryLook.Crate:
                    {
                        bool dark = Dark(world, p);
                        var c = new Vector3(p.X, p.Y + s.Size.Y / 2f, p.Z);
                        _batch.Cube(c, s.Size, Shade(s.Color, dark));
                        _batch.Cube(c + new Vector3(0f, s.Size.Y / 2f, 0f), new Vector3(s.Size.X * 1.02f, .08f, s.Size.Z * 1.02f), Shade(new Color(110, 86, 60), dark));
                        _batch.Cube(c, new Vector3(s.Size.X * 1.02f, .12f, s.Size.Z * 1.02f), Shade(new Color(110, 86, 60), dark));
                    }
                        break;
                    case SceneryLook.Lattice:
                    {
                        // Garden lattice skirt: a frame and crossing slats with gaps you can see through.
                        float alpha = Occlusion(p, s.Size);
                        bool alongX = s.Size.X > s.Size.Z;
                        float len = alongX ? s.Size.X : s.Size.Z, h = s.Size.Y;
                        var axis = alongX ? Vector3.UnitX : Vector3.UnitZ;
                        var c0 = new Vector3(p.X, p.Y, p.Z);
                        Color wood = s.Color, darkWood = new Color(120, 96, 70);
                        _batch.Cube(c0 + new Vector3(0f, h, 0f), alongX ? new Vector3(len, .16f, .3f) : new Vector3(.3f, .16f, len), darkWood, 0f, alpha);
                        _batch.Cube(c0 + new Vector3(0f, .08f, 0f), alongX ? new Vector3(len, .16f, .3f) : new Vector3(.3f, .16f, len), darkWood, 0f, alpha);
                        for (float u = -len / 2f; u <= len / 2f + .01f; u += 2.4f)
                            _batch.Cube(c0 + axis * u + new Vector3(0f, h / 2f, 0f), new Vector3(.24f, h, .24f), darkWood, 0f, alpha);
                        for (float u = -len / 2f; u < len / 2f; u += .9f)
                        {
                            var a0 = c0 + axis * u + new Vector3(0f, .1f, 0f);
                            var a1 = c0 + axis * MathF.Min(len / 2f, u + h) + new Vector3(0f, h, 0f);
                            var b0 = c0 + axis * MathF.Min(len / 2f, u + h) + new Vector3(0f, .1f, 0f);
                            var b1 = c0 + axis * u + new Vector3(0f, h, 0f);
                            if (alpha >= 1f) { _batch.Segment(a0, a1, .06f, wood); _batch.Segment(b0, b1, .06f, wood); }
                        }
                    }
                        break;
                    case SceneryLook.Post:
                        _batch.Cube(new Vector3(p.X, p.Y + s.Size.Y / 2f, p.Z), new Vector3(s.Size.X, s.Size.Y, s.Size.Z), Shade(new Color(110, 88, 66), Dark(world, p)));
                        _batch.Cube(new Vector3(p.X, p.Y + s.Size.Y, p.Z), new Vector3(s.Size.X * 6f, .2f, .3f), new Color(96, 76, 58));
                        break;
                    case SceneryLook.Rock:
                    case SceneryLook.Pot:
                    case SceneryLook.Fence:
                    case SceneryLook.Boundary:
                    case SceneryLook.Stem:
                    case SceneryLook.Trunk:
                        if (_propsBuffer == null) Primitive(s, p);
                        break;
                }
            }
        }

        /// <summary>Fallback look for baked props when there is no atlas/GPU buffer.</summary>
        private void Primitive(SceneryComponent s, Vector3 p)
        {
            switch (s.Look)
            {
                case SceneryLook.Rock:
                    _batch.Sphere(new Vector3(p.X, p.Y + s.Size.Y * .35f, p.Z), s.Size * 1.1f, s.Color);
                    break;
                case SceneryLook.Pot:
                    _batch.Cylinder(new Vector3(p.X, p.Y + s.Size.Y / 2f, p.Z), new Vector3(s.Size.X * 1.2f, s.Size.Y, s.Size.Z * 1.2f), s.Color);
                    break;
                default:
                    _batch.Cube(new Vector3(p.X, p.Y + s.Size.Y / 2f, p.Z), s.Size, s.Color);
                    break;
            }
        }

        private void DrawDarkness(World world)
        {
            foreach (var e in world.Query<DarkZoneComponent>())
            {
                var z = world.GetComponent<DarkZoneComponent>(e);
                float floor = G((z.Min.X + z.Max.X) / 2f, (z.Min.Y + z.Max.Y) / 2f);
                _batch.Offset = new Vector3(0f, floor, 0f);
                _batch.Cube(new Vector3((z.Min.X + z.Max.X) / 2f, .02f, (z.Min.Y + z.Max.Y) / 2f), new Vector3(z.Max.X - z.Min.X, .01f, z.Max.Y - z.Min.Y), DarkGround, 0f, GardenRules.DarkVeilAlpha);
                // Shed roof posts give the dark a silhouette.
                for (float x = z.Min.X + 4f; x < z.Max.X; x += 10f)
                    for (float zz = z.Min.Y + 4f; zz < z.Max.Y; zz += 12f)
                        _batch.Cube(new Vector3(x, 1.5f, zz), new Vector3(.35f, 3f, .35f), new Color(52, 46, 46));
            }
            foreach (var (p, r) in _lights)
            {
                if (!GardenLight.InDarkZone(world, p)) continue;
                _batch.Offset = new Vector3(0f, G(p), 0f);
                bool small = r < 4f;
                _batch.Cylinder(new Vector3(p.X, small ? .04f : .035f, p.Z), new Vector3(r * 2f, .01f, r * 2f), small ? new Color(150, 160, 112) : LitGround, 0f, small ? .4f : .5f, .25f);
            }
            _batch.Offset = Vector3.Zero;
        }

        // ------------------------------------------------------------------ sites

        private void DrawSites(World world)
        {
            foreach (var e in world.Query<BreakWallComponent>())
            {
                var w = world.GetComponent<BreakWallComponent>(e);
                var site = world.GetComponent<WorkSiteComponent>(e);
                var p = world.GetComponent<Transform3DComponent>(e).Position;
                _batch.Offset = new Vector3(0f, p.Y, 0f);
                if (site.Done)
                {
                    for (int i = 0; i < 5; i++)
                    {
                        float t = i / 4f - .5f;
                        var rp = w.Size.X > w.Size.Z ? new Vector3(p.X + t * w.Size.X * .9f, .15f, p.Z + (i % 2 - .5f) * .8f) : new Vector3(p.X + (i % 2 - .5f) * .8f, .15f, p.Z + t * w.Size.Z * .9f);
                        _batch.Cube(rp, new Vector3(.5f, .3f, .5f), GardenLayout.CrackColor, i);
                    }
                    continue;
                }
                bool dark = Dark(world, p + new Vector3(0f, 0f, -1.5f)) && Dark(world, p + new Vector3(0f, 0f, 1.5f));
                float shake = w.Shake > 0f ? MathF.Sin(_time * 70f) * .05f * w.Shake : 0f;
                var center = new Vector3(p.X + shake, w.Size.Y / 2f, p.Z);
                _batch.Cube(center, w.Size, Shade(GardenLayout.CrackColor, dark), 0f, Occlusion(p, w.Size));
                // Cracks: dark zig-zag stripes on both faces + a progress band of chips.
                bool alongX = w.Size.X > w.Size.Z;
                for (int i = 0; i < 4; i++)
                {
                    float t = (i + .5f) / 4f - .5f;
                    float len = alongX ? w.Size.X : w.Size.Z;
                    var off = alongX ? new Vector3(t * len, 0f, 0f) : new Vector3(0f, 0f, t * len);
                    var face = alongX ? new Vector3(0f, 0f, w.Size.Z / 2f + .01f) : new Vector3(w.Size.X / 2f + .01f, 0f, 0f);
                    var a = center + off + face + new Vector3(0f, .7f, 0f);
                    var b = center + off + face + new Vector3(alongX ? .3f : 0f, -.4f, alongX ? 0f : .3f);
                    _batch.Segment(a, b, .09f, new Color(70, 52, 40));
                    _batch.Segment(a - face * 2f, b - face * 2f, .09f, new Color(70, 52, 40));
                }
            }

            foreach (var e in world.Query<PlateGateComponent>())
            {
                var g = world.GetComponent<PlateGateComponent>(e);
                var p = world.GetComponent<Transform3DComponent>(e).Position;
                _batch.Offset = new Vector3(0f, p.Y, 0f);
                float h = g.Size.Y * (1f - g.Open * .95f);
                _batch.Cube(new Vector3(p.X, h / 2f, p.Z), new Vector3(g.Size.X, h, g.Size.Z), new Color(92, 110, 140));
                _batch.Cube(new Vector3(p.X, h + .05f, p.Z), new Vector3(g.Size.X * 1.1f, .1f, g.Size.Z * 1.02f), new Color(160, 190, 230));
                if (world.TryGetEntity(g.PlateId, out var plateEntity))
                {
                    var plate = world.GetComponent<WorkSiteComponent>(plateEntity);
                    var pp = world.GetComponent<Transform3DComponent>(plateEntity).Position;
                    _batch.Offset = new Vector3(0f, pp.Y, 0f);
                    float sink = plate.Held ? .02f : .1f;
                    _batch.Cylinder(new Vector3(pp.X, .02f, pp.Z), new Vector3(plate.Radius * 2.3f, .04f, plate.Radius * 2.3f), new Color(70, 80, 100));
                    _batch.Cylinder(new Vector3(pp.X, sink, pp.Z), new Vector3(plate.Radius * 2f, .12f, plate.Radius * 2f), plate.Held ? new Color(150, 200, 255) : new Color(120, 140, 170), 0f, 1f, plate.Held ? .3f : 0f);
                    // Weight pips round the plate (one per point of weight needed).
                    int pips = (int)plate.PressNeeded;
                    for (int i = 0; i < pips; i++)
                    {
                        float a = i / (float)pips * MathHelper.TwoPi;
                        bool on = i < (int)MathF.Round(plate.Pressing);
                        var pip = new Vector3(pp.X + MathF.Cos(a) * (plate.Radius * 1.25f), .08f, pp.Z + MathF.Sin(a) * (plate.Radius * 1.25f));
                        _batch.Cube(pip, new Vector3(.22f, .1f, .22f), on ? new Color(255, 230, 120) : new Color(60, 66, 80), a, 1f, on ? .6f : 0f);
                    }
                    // A cable from plate to gate.
                    _batch.Offset = Vector3.Zero;
                    CableOnGround(new Vector3(pp.X, 0f, pp.Z), new Vector3(p.X, 0f, p.Z), plate.Held ? new Color(150, 200, 255) : new Color(70, 80, 100));
                }
            }

            foreach (var e in world.Query<BridgeComponent>())
            {
                var site = world.GetComponent<WorkSiteComponent>(e);
                var p = world.GetComponent<Transform3DComponent>(e).Position;
                int logs = site.Done ? 3 : (int)site.Work;
                float deck = _terrain?.Deck(GardenMap.BridgeDeck)?.Height ?? .2f;
                var c = new Vector3(GardenMap.BridgeCenter.X, deck, GardenMap.BridgeCenter.Z);
                float len = GardenMap.BridgeMax.Y - GardenMap.BridgeMin.Y;
                _batch.Offset = Vector3.Zero;
                var wood = new Color(170, 128, 84);
                for (int i = 0; i < logs; i++)
                {
                    float x = -1.5f + i * 1.5f;
                    _batch.Segment(c + new Vector3(x, -.12f, -len / 2f), c + new Vector3(x + (i - 1) * .1f, -.12f, len / 2f), .55f, Color.Lerp(wood, new Color(140, 100, 64), i * .3f));
                }
                if (site.Done)
                {
                    for (int k = -1; k <= 1; k += 2)
                    {
                        _batch.Segment(c + new Vector3(k * 2.3f, .45f, -len / 2f), c + new Vector3(k * 2.3f, .45f, len / 2f), .14f, new Color(130, 96, 62));
                        for (int j = 0; j < 4; j++)
                        {
                            float z = -len / 2f + j * len / 3f;
                            _batch.Segment(c + new Vector3(k * 2.3f, -.3f, z), c + new Vector3(k * 2.3f, .5f, z), .16f, new Color(120, 88, 56));
                        }
                    }
                }
                else
                {
                    // Build marker on the near bank: posts + pips for the twigs.
                    _batch.Offset = new Vector3(0f, p.Y, 0f);
                    _batch.Cube(new Vector3(p.X - 2f, .4f, p.Z), new Vector3(.25f, .8f, .25f), new Color(130, 96, 62));
                    _batch.Cube(new Vector3(p.X + 2f, .4f, p.Z), new Vector3(.25f, .8f, .25f), new Color(130, 96, 62));
                    for (int i = 0; i < 3; i++)
                        _batch.Cube(new Vector3(p.X - .8f + i * .8f, .08f, p.Z), new Vector3(.4f, .1f, .4f), i < logs ? new Color(255, 230, 120) : new Color(90, 80, 60), 0f, 1f, i < logs ? .5f : 0f);
                }
            }

            foreach (var e in world.Query<LanternComponent>())
            {
                var l = world.GetComponent<LanternComponent>(e);
                var site = world.GetComponent<WorkSiteComponent>(e);
                var p = world.GetComponent<Transform3DComponent>(e).Position;
                _batch.Offset = new Vector3(0f, p.Y, 0f);
                _batch.Cylinder(new Vector3(p.X, .8f, p.Z), new Vector3(.14f, 1.6f, .14f), new Color(70, 110, 64));
                _batch.Segment(new Vector3(p.X, 1.4f, p.Z), new Vector3(p.X + .4f, 1.2f, p.Z), .08f, new Color(70, 110, 64));
                var bulb = new Vector3(p.X, 1.75f, p.Z);
                Color bulbColor = l.Lit ? new Color(255, 232, 140) : Color.Lerp(new Color(80, 86, 96), new Color(255, 232, 140), l.Glow);
                _batch.Sphere(bulb, new Vector3(.6f, .5f, .6f), bulbColor, 0f, 1f, l.Lit ? 1f : l.Glow);
                if (l.Lit) _batch.Sphere(bulb, new Vector3(1.4f), new Color(255, 240, 170), 0f, .18f + MathF.Sin(_time * 3f) * .04f, 1f);
                else
                    for (int i = 0; i < 4; i++)
                    {
                        float a = i * MathHelper.PiOver2 + _time;
                        bool on = site.Progress * 4f > i;
                        _batch.Cube(bulb + new Vector3(MathF.Cos(a) * .55f, -.1f, MathF.Sin(a) * .55f), new Vector3(.1f), on ? new Color(255, 232, 140) : new Color(60, 64, 72), a, 1f, on ? 1f : 0f);
                    }
                Shadow(new Vector3(p.X, 0f, p.Z), .4f);
            }
            _batch.Offset = Vector3.Zero;
        }

        /// <summary>A cable lying on the terrain between two points (follows the ground in short pieces).</summary>
        /// <summary>Puddles (shrink while soaked), buried spots (a soil mound with a twig marker), the sprinkler and the hose / roots decks.</summary>
        private void DrawRound4Sites(World world)
        {
            _batch.Offset = Vector3.Zero;
            foreach (var e in world.Query<PuddleComponent>())
            {
                var pd = world.GetComponent<PuddleComponent>(e);
                var site = world.GetComponent<WorkSiteComponent>(e);
                if (site.Done) continue;
                var p = world.GetComponent<Transform3DComponent>(e).Position;
                float r = pd.Radius * (1f - site.Progress * .85f);
                float shimmer = MathF.Sin(_time * 2f + e.Id) * .04f;
                _batch.Cylinder(new Vector3(p.X, p.Y + .05f, p.Z), new Vector3(r * 2f, .04f, r * 1.7f), new Color(96, 156, 210), 0f, .78f, .15f + shimmer);
                _batch.Cylinder(new Vector3(p.X + r * .2f, p.Y + .07f, p.Z - r * .15f), new Vector3(r * .7f, .02f, r * .5f), new Color(190, 226, 250), 0f, .5f, .4f);
            }
            foreach (var e in world.Query<BuriedComponent>())
            {
                var site = world.GetComponent<WorkSiteComponent>(e);
                var p = world.GetComponent<Transform3DComponent>(e).Position;
                bool dark = Dark(world, p);
                float shake = site.Workers > 0 ? MathF.Sin(_time * 30f) * .04f : 0f;
                _batch.Sphere(new Vector3(p.X + shake, p.Y + .05f, p.Z), new Vector3(1.3f, .45f, 1.1f) * (1f - site.Progress * .4f), Shade(new Color(110, 82, 56), dark));
                // A crossed twig marker so it reads as "dig here".
                var top = new Vector3(p.X, p.Y + .35f, p.Z);
                _batch.Segment(top + new Vector3(-.25f, 0f, -.25f), top + new Vector3(.25f, .35f, .25f), .05f, Shade(new Color(150, 110, 70), dark));
                _batch.Segment(top + new Vector3(.25f, 0f, -.25f), top + new Vector3(-.25f, .35f, .25f), .05f, Shade(new Color(150, 110, 70), dark));
            }
            DrawSprinklers(world);
        }

        private void CableOnGround(Vector3 a, Vector3 b, Color color)
        {
            int n = Math.Max(1, (int)(Vector3.Distance(a, b) / 1.5f));
            Vector3 prev = new Vector3(a.X, G(a) + .06f, a.Z);
            for (int i = 1; i <= n; i++)
            {
                var q = Vector3.Lerp(a, b, i / (float)n);
                q.Y = G(q) + .06f;
                _batch.Segment(prev, q, .08f, color);
                prev = q;
            }
        }

        // ------------------------------------------------------------------ camp

        private void DrawCamp(World world)
        {
            foreach (var e in world.Query<NestComponent>())
            {
                var n = world.GetComponent<NestComponent>(e);
                var p = world.GetComponent<Transform3DComponent>(e).Position;
                _batch.Offset = new Vector3(0f, p.Y, 0f);
                float pulse = 1f + n.Pulse * .12f;
                _batch.Cylinder(new Vector3(p.X, .1f, p.Z), new Vector3(3.6f, .2f, 3.6f), new Color(150, 116, 74));
                _batch.Sphere(new Vector3(p.X, .9f, p.Z), new Vector3(2.6f, 1.8f, 2.6f) * pulse, new Color(222, 176, 96));
                _batch.Sphere(new Vector3(p.X, 1.8f, p.Z), new Vector3(1.6f, 1.2f, 1.6f) * pulse, new Color(236, 196, 118));
                _batch.Sphere(new Vector3(p.X, 1.2f, p.Z + 1.05f), new Vector3(.8f, .7f, .4f), new Color(80, 56, 40));
                _batch.Sphere(new Vector3(p.X, 2.6f, p.Z), new Vector3(.4f), new Color(255, 236, 160), 0f, 1f, .5f + n.Pulse * .5f);
            }
            int pieces = 0;
            foreach (var t in GardenTreasures.All) if (t.IsDialPiece && GardenSessionView.Progress != null && GardenSessionView.Progress.HasTreasure(t.Id)) pieces++;
            foreach (var e in world.Query<SundialComponent>())
            {
                var p = world.GetComponent<Transform3DComponent>(e).Position;
                _batch.Offset = new Vector3(0f, p.Y, 0f);
                _batch.Cylinder(new Vector3(p.X, .35f, p.Z), new Vector3(1.1f, .7f, 1.1f), new Color(170, 166, 160));
                _batch.Cylinder(new Vector3(p.X, .75f, p.Z), new Vector3(1.7f, .1f, 1.7f), new Color(120, 118, 114));
                for (int i = 0; i < 4; i++)
                {
                    float a = i * MathHelper.PiOver2 + MathHelper.PiOver4;
                    var qp = new Vector3(p.X + MathF.Cos(a) * .42f, .83f, p.Z + MathF.Sin(a) * .42f);
                    bool have = i < pieces;
                    _batch.Cube(qp, new Vector3(.62f, .08f, .62f), have ? new Color(250, 214, 88) : new Color(80, 78, 74), a, 1f, have ? .4f : 0f);
                }
                _batch.Segment(new Vector3(p.X, .8f, p.Z), new Vector3(p.X + .1f, 1.6f, p.Z - .4f), .1f, pieces >= 4 ? new Color(250, 214, 88) : new Color(140, 136, 130));
            }
            _batch.Offset = Vector3.Zero;
        }

        // ------------------------------------------------------------------ things

        private void DrawCocoons(World world)
        {
            foreach (var e in world.Query<CocoonComponent>())
            {
                var c = world.GetComponent<CocoonComponent>(e);
                var p = world.GetComponent<Transform3DComponent>(e).Position;
                _batch.Offset = new Vector3(0f, p.Y, 0f);
                float wiggle = MathF.Sin(_time * 5f + e.Id) * .08f;
                bool dark = Dark(world, p);
                if (DrawThing(GardenCreatureModels.CocoonOf(c.Kind), new Vector3(p.X, p.Y, p.Z), e.Id * 1.3f, 1f,
                        new GardenPose { Time = _time * 1.6f + e.Id }, dark ? Shade(Color.White, true) : Color.White, c.Kind == HelperKind.Fairy ? .15f : 0f, Matrix.Identity)) continue;
                _batch.Sphere(new Vector3(p.X, .04f, p.Z), new Vector3(.8f, .16f, .8f), Shade(new Color(110, 84, 58), dark));
                var color = Shade(GardenKinds.Of(c.Kind).Color, dark);
                switch (c.Kind)
                {
                    case HelperKind.Golem:
                        _batch.Cube(new Vector3(p.X, .22f, p.Z), new Vector3(.42f, .36f, .42f), color, wiggle * 2f);
                        _batch.Cube(new Vector3(p.X, .44f, p.Z), new Vector3(.12f, .12f, .12f), new Color(110, 220, 255), 0f, 1f, .8f);
                        break;
                    case HelperKind.Fairy:
                        _batch.Segment(new Vector3(p.X, .05f, p.Z), new Vector3(p.X + wiggle, .5f, p.Z), .06f, new Color(80, 140, 60));
                        _batch.Sphere(new Vector3(p.X + wiggle, .55f, p.Z), new Vector3(.32f, .4f, .32f), color, 0f, 1f, .5f);
                        break;
                    default:
                        _batch.Sphere(new Vector3(p.X + wiggle * .5f, .25f, p.Z), new Vector3(.34f, .46f, .34f), color);
                        _batch.Segment(new Vector3(p.X, .45f, p.Z), new Vector3(p.X + wiggle, .75f, p.Z), .04f, new Color(70, 40, 24));
                        break;
                }
            }
        }

        private void DrawLoot(World world)
        {
            _batch.Offset = Vector3.Zero;
            foreach (var e in world.Query<CarryableComponent>())
            {
                var c = world.GetComponent<CarryableComponent>(e);
                var t = world.GetComponent<Transform3DComponent>(e);
                var p = t.Position;
                bool dark = Dark(world, p);
                Shadow(new Vector3(p.X, G(p) + .02f, p.Z), c.Radius * .9f);
                if (world.TryGetComponent<TreasureComponent>(e, out var tr))
                {
                    var def = GardenTreasures.Get(tr.TreasureId);
                    if (!DrawThing(GardenCreatureModels.GroupOf(def.Shape), p, t.Rotation.Y + (def.IsDialPiece ? 0f : _time * .4f), 1f, new GardenPose { Time = _time },
                            dark ? Shade(Color.White, true) : Color.White, dark ? 0f : .18f, Matrix.Identity))
                        DrawTreasure(def, p, dark);
                    if (def.IsDialPiece && !c.Moving)
                        _batch.Cylinder(new Vector3(p.X, G(p) + 4f, p.Z), new Vector3(.35f, 8f, .35f), new Color(255, 230, 120), 0f, .22f, 1f);
                    continue;
                }
                if (!world.TryGetComponent<LootComponent>(e, out var loot)) continue;
                if (_things != null)
                {
                    Color lt = dark ? Shade(Color.White, true) : Color.White;
                    if (loot.Shape == LootShape.Carcass)
                    {
                        // The creature's own model on its back, a bit smaller and darker.
                        string cg = GardenCreatureModels.GroupOf(loot.FromCreature);
                        float s = MathHelper.Clamp(c.Radius / .6f, .5f, 1.2f) * .8f;
                        float h = ThingHeight(cg) * s;
                        var flip = Matrix.CreateRotationZ(MathHelper.Pi) * Matrix.CreateTranslation(0f, h / MathF.Max(.01f, s), 0f);
                        if (DrawThing(cg, new Vector3(p.X, G(p) - h * .15f, p.Z), t.Rotation.Y, s, new GardenPose { Time = 0f }, new Color(lt.ToVector3() * .75f), 0f, flip)) continue;
                    }
                    else if (DrawThing(GardenCreatureModels.GroupOf(loot.Shape), p, t.Rotation.Y + e.Id * .7f, 1f, new GardenPose { Time = _time }, lt, 0f, Matrix.Identity)) continue;
                }
                switch (loot.Shape)
                {
                    case LootShape.Seed:
                        _batch.Sphere(p, new Vector3(.5f, .36f, .7f), Shade(new Color(214, 186, 120), dark), e.Id);
                        break;
                    case LootShape.Berry:
                        _batch.Sphere(p, new Vector3(.9f), Shade(new Color(200, 50, 70), dark));
                        _batch.Cube(p + new Vector3(0f, .48f, 0f), new Vector3(.3f, .08f, .2f), new Color(60, 120, 50));
                        break;
                    case LootShape.Acorn:
                        _batch.Sphere(p, new Vector3(1.2f, 1.4f, 1.2f), Shade(new Color(170, 110, 60), dark));
                        _batch.Sphere(p + new Vector3(0f, .55f, 0f), new Vector3(1.3f, .55f, 1.3f), Shade(new Color(110, 78, 50), dark));
                        break;
                    case LootShape.Twig:
                        _batch.Cylinder(p, new Vector3(.24f, 2f, .24f) , new Color(140, 100, 64), 0f);
                        _batch.Segment(p + new Vector3(0f, 0f, -.9f), p + new Vector3(0f, 0f, .9f), .24f, Shade(new Color(150, 108, 68), dark));
                        _batch.Segment(p + new Vector3(0f, 0f, .2f), p + new Vector3(.45f, .1f, .5f), .1f, Shade(new Color(150, 108, 68), dark));
                        break;
                    case LootShape.Carcass:
                        _batch.Sphere(p, new Vector3(c.Radius * 1.8f, c.Radius * 1.1f, c.Radius * 1.8f), Shade(CreatureColor(loot.FromCreature), dark) * .8f);
                        _batch.Segment(p + new Vector3(-.3f, .2f, 0f), p + new Vector3(-.5f, .6f, .1f), .06f, new Color(40, 30, 30));
                        _batch.Segment(p + new Vector3(.3f, .2f, 0f), p + new Vector3(.5f, .6f, -.1f), .06f, new Color(40, 30, 30));
                        break;
                }
            }
        }

        private void DrawTreasure(TreasureDef def, Vector3 p, bool dark)
        {
            var color = Shade(def.Color, dark);
            float glow = dark ? 0f : .25f;
            switch (def.Shape)
            {
                case TreasureShape.Dial:
                    _batch.Cylinder(p, new Vector3(1.8f, .22f, 1.8f), color, MathHelper.PiOver4, 1f, glow);
                    _batch.Cube(p + new Vector3(0f, .12f, 0f), new Vector3(1.1f, .06f, .12f), new Color(120, 90, 30), _time * .2f);
                    _batch.Cube(p + new Vector3(.35f, .12f, .3f), new Vector3(.12f, .08f, .12f), new Color(120, 90, 30));
                    break;
                case TreasureShape.Thimble:
                    _batch.Cylinder(p + new Vector3(0f, .1f, 0f), new Vector3(.8f, .9f, .8f), color, 0f, 1f, glow);
                    _batch.Sphere(p + new Vector3(0f, .55f, 0f), new Vector3(.8f, .4f, .8f), color, 0f, 1f, glow);
                    break;
                case TreasureShape.Marble:
                    _batch.Sphere(p + new Vector3(0f, .1f, 0f), new Vector3(.9f), color, 0f, 1f, glow + .2f);
                    _batch.Sphere(p + new Vector3(.15f, .3f, .15f), new Vector3(.3f), Color.White, 0f, .6f, 1f);
                    break;
                case TreasureShape.Button:
                    _batch.Cylinder(p, new Vector3(1.2f, .25f, 1.2f), color, 0f, 1f, glow);
                    for (int i = 0; i < 4; i++)
                        _batch.Cylinder(p + new Vector3((i % 2 - .5f) * .3f, .14f, (i / 2 - .5f) * .3f), new Vector3(.15f, .05f, .15f), new Color(90, 60, 20));
                    break;
                case TreasureShape.Spool:
                    _batch.Cylinder(p + new Vector3(0f, .2f, 0f), new Vector3(.9f, .7f, .9f), color, 0f, 1f, glow);
                    _batch.Cylinder(p + new Vector3(0f, -.15f, 0f), new Vector3(1.1f, .1f, 1.1f), new Color(190, 150, 100));
                    _batch.Cylinder(p + new Vector3(0f, .58f, 0f), new Vector3(1.1f, .1f, 1.1f), new Color(190, 150, 100));
                    break;
                case TreasureShape.Coin:
                    _batch.Cylinder(p, new Vector3(1f, .12f, 1f), color, 0f, 1f, glow);
                    _batch.Cube(p + new Vector3(0f, .07f, 0f), new Vector3(.4f, .04f, .1f), new Color(120, 96, 40));
                    break;
            }
        }

        public static Color CreatureColor(CreatureKind kind) => kind switch
        {
            CreatureKind.Mite => new Color(176, 70, 58),
            CreatureKind.SnapBulb => new Color(150, 70, 170),
            CreatureKind.ShellBeetle => new Color(40, 110, 120),
            CreatureKind.SpitGrub => new Color(186, 196, 70),
            CreatureKind.GloomMoth => new Color(128, 112, 160),
            CreatureKind.Ironhorn => new Color(66, 74, 104),
            _ => Color.Red,
        };

        private void DrawCreatures(World world)
        {
            foreach (var e in world.Query<GardenCreatureComponent>())
            {
                var gc = world.GetComponent<GardenCreatureComponent>(e);
                var t = world.GetComponent<Transform3DComponent>(e);
                var p = t.Position;
                world.TryGetComponent<CreatureComponent>(e, out var c);
                bool hasBrain = world.HasComponent<CreatureComponent>(e);
                bool windup = hasBrain && c.Mode == CreatureMode.Windup;
                float tell = windup ? .5f + .5f * MathF.Sin(_time * 30f) : 0f;
                bool shake = world.TryGetComponent<SwarmTargetComponent>(e, out var st) && st.ShakeTelegraph;
                bool dark = Dark(world, p);
                Color body = Shade(CreatureColor(gc.Kind), dark && gc.Kind != CreatureKind.GloomMoth);
                if (gc.HurtFlash > 0f) body = Color.Lerp(body, Color.White, gc.HurtFlash * .45f);
                if (windup) body = Color.Lerp(body, new Color(255, 60, 40), tell * .6f);
                float emissive = windup ? tell * .6f : gc.HurtFlash * .5f;
                float yaw = t.Rotation.Y;
                if (shake) yaw += MathF.Sin(_time * 50f) * .15f;
                float deadScale = gc.Dead ? MathF.Max(0f, 1f - gc.DeadTime * 1.4f) : 1f;
                Vector3 fwd = SquadRules.Forward(yaw), right = new Vector3(-fwd.Z, 0f, fwd.X);
                float bob = MathF.Sin(_time * 8f + e.Id) * .03f;
                float ground = G(p);
                _batch.Offset = new Vector3(0f, gc.Kind == CreatureKind.GloomMoth ? 0f : ground, 0f);
                Shadow(new Vector3(p.X, gc.Kind == CreatureKind.GloomMoth ? ground : 0f, p.Z), (hasBrain ? c.Radius : .6f) * deadScale);
                if (deadScale <= 0f) continue;
                if (_things != null && DrawCreatureModel(world, e, gc, c, hasBrain, p, ground, yaw, deadScale, windup, tell, dark, emissive)) continue;

                switch (gc.Kind)
                {
                    case CreatureKind.Mite:
                    {
                        var center = new Vector3(p.X, .4f * deadScale + bob, p.Z);
                        _batch.Sphere(center, new Vector3(.8f, .55f, 1f) * deadScale, body, yaw, 1f, emissive);
                        var head = center + fwd * (.5f + (windup ? .15f : 0f)) + new Vector3(0f, windup ? .15f : .05f, 0f);
                        _batch.Sphere(head, new Vector3(.45f) * deadScale, body * .85f, yaw, 1f, emissive);
                        Eyes(head, fwd, right, .12f, .1f);
                        Legs(center, fwd, right, 4, .55f, .3f, new Color(60, 30, 26), e.Id);
                        break;
                    }
                    case CreatureKind.SnapBulb:
                    {
                        float lean = windup ? .45f : (c.Mode == CreatureMode.Recover ? -.1f : .1f);
                        _batch.Cylinder(new Vector3(p.X, .6f, p.Z), new Vector3(.25f, 1.2f, .25f), new Color(70, 120, 60));
                        for (int i = 0; i < 3; i++)
                        {
                            float a = i * 2.1f;
                            _batch.Cube(new Vector3(p.X + MathF.Cos(a) * .5f, .05f, p.Z + MathF.Sin(a) * .5f), new Vector3(.8f, .05f, .3f), new Color(80, 140, 64), a);
                        }
                        var head = new Vector3(p.X, 1.35f, p.Z) + fwd * lean;
                        _batch.Sphere(head, new Vector3(1.1f, .9f, 1.1f) * deadScale, body, yaw, 1f, emissive);
                        float jaw = windup ? .35f : .1f;
                        _batch.Sphere(head + fwd * .45f + new Vector3(0f, jaw * .5f, 0f), new Vector3(.7f, .25f, .5f), new Color(240, 220, 230), yaw);
                        _batch.Sphere(head + fwd * .45f - new Vector3(0f, jaw * .5f, 0f), new Vector3(.7f, .25f, .5f), new Color(240, 220, 230), yaw);
                        break;
                    }
                    case CreatureKind.ShellBeetle:
                    {
                        var center = new Vector3(p.X, .45f + bob, p.Z);
                        _batch.Sphere(center, new Vector3(1.4f, .9f, 1.7f) * deadScale, body, yaw, 1f, emissive);
                        _batch.Segment(center + new Vector3(0f, .45f, 0f) - fwd * .8f, center + new Vector3(0f, .45f, 0f) + fwd * .6f, .05f, new Color(20, 60, 66));
                        var head = center + fwd * .9f + new Vector3(0f, windup ? .1f : -.05f, 0f);
                        _batch.Sphere(head, new Vector3(.55f, .45f, .5f), new Color(30, 40, 46), yaw);
                        _batch.Segment(head + right * .15f, head + right * .25f + fwd * .45f + new Vector3(0f, .2f, 0f), .07f, new Color(30, 40, 46));
                        _batch.Segment(head - right * .15f, head - right * .25f + fwd * .45f + new Vector3(0f, .2f, 0f), .07f, new Color(30, 40, 46));
                        Eyes(head, fwd, right, .14f, .08f);
                        Legs(center, fwd, right, 3, .8f, .45f, new Color(24, 40, 44), e.Id);
                        break;
                    }
                    case CreatureKind.SpitGrub:
                    {
                        for (int i = 0; i < 4; i++)
                        {
                            float s = .75f - i * .1f;
                            var seg = new Vector3(p.X, s * .5f + MathF.Abs(MathF.Sin(_time * 4f + i)) * .05f, p.Z) - fwd * (i * .45f - .4f);
                            _batch.Sphere(seg, new Vector3(s) * deadScale, i == 0 ? body : body * .85f, yaw, 1f, emissive);
                        }
                        var mouth = new Vector3(p.X, .5f, p.Z) + fwd * .75f;
                        _batch.Sphere(mouth, new Vector3(windup ? .42f : .25f), new Color(90, 40, 40));
                        Eyes(new Vector3(p.X, .5f, p.Z) + fwd * .45f, fwd, right, .17f, .1f);
                        break;
                    }
                    case CreatureKind.GloomMoth:
                    {
                        float flap = MathF.Sin(_time * (c.Asleep ? 2f : 16f) + e.Id) * (c.Asleep ? .1f : .7f);
                        var center = new Vector3(p.X, MathF.Max(ground + .3f, p.Y), p.Z);
                        _batch.Sphere(center, new Vector3(.4f, .4f, .9f), body, yaw, 1f, emissive);
                        for (int side = -1; side <= 1; side += 2)
                        {
                            var wing = center + right * side * .55f + new Vector3(0f, flap * .3f * side * side, 0f);
                            _batch.Draw(PrimitiveShape3D.Cube, Matrix.CreateScale(1f, .04f, .8f) * Matrix.CreateRotationZ(flap * side) * Matrix.CreateRotationY(yaw) * Matrix.CreateTranslation(wing),
                                Color.Lerp(body, new Color(200, 190, 230), .3f), 1f, emissive);
                        }
                        Eyes(center + fwd * .35f, fwd, right, .12f, .09f, new Color(255, 230, 120));
                        if (c.Asleep && !gc.Dead)
                            for (int i = 0; i < 3; i++)
                                _batch.Cube(center + new Vector3(MathF.Cos(_time * 3f + i * 2.1f) * .6f, .7f, MathF.Sin(_time * 3f + i * 2.1f) * .6f), new Vector3(.12f), new Color(255, 240, 150), _time, 1f, 1f);
                        break;
                    }
                    case CreatureKind.Ironhorn:
                    {
                        bool charging = hasBrain && c.Mode == CreatureMode.Charge;
                        bool stunned = hasBrain && c.Stunned;
                        var center = new Vector3(p.X, 1.05f + (charging ? MathF.Abs(MathF.Sin(_time * 20f)) * .15f : bob), p.Z);
                        _batch.Sphere(center, new Vector3(2.6f, 1.8f, 3.3f) * deadScale, body, yaw, 1f, emissive);
                        _batch.Segment(center + new Vector3(0f, .9f, 0f) - fwd * 1.4f, center + new Vector3(0f, .9f, 0f) + fwd * 1.2f, .08f, new Color(40, 46, 70));
                        float headDrop = windup ? -.35f : 0f;
                        var head = center + fwd * 1.7f + new Vector3(0f, -.25f + headDrop, 0f);
                        _batch.Sphere(head, new Vector3(1.1f, .9f, 1f), new Color(36, 40, 58), yaw, 1f, emissive);
                        _batch.Segment(head + fwd * .3f, head + fwd * 1.5f + new Vector3(0f, .9f + headDrop, 0f), .3f, new Color(200, 196, 180));
                        _batch.Segment(head + fwd * 1.1f + new Vector3(0f, .5f + headDrop * .7f, 0f), head + fwd * 1.4f + new Vector3(0f, .2f, 0f) + right * .4f, .14f, new Color(200, 196, 180));
                        Eyes(head + new Vector3(0f, .1f, 0f), fwd, right, .3f, .14f, windup ? new Color(255, 80, 60) : Color.White);
                        Legs(center, fwd, right, 3, 1.5f, 1f, new Color(30, 34, 50), e.Id, charging ? 3f : 1f);
                        if (stunned)
                            for (int i = 0; i < 4; i++)
                            {
                                float a = _time * 4f + i * MathHelper.PiOver2;
                                _batch.Cube(head + new Vector3(MathF.Cos(a) * .9f, 1.1f, MathF.Sin(a) * .9f), new Vector3(.22f), new Color(255, 236, 120), a, 1f, 1f);
                            }
                        break;
                    }
                }
            }
        }

        /// <summary>Footage lineup models (no gameplay).</summary>
        private void DrawShowcase(World world)
        {
            foreach (var e in world.Query<GardenShowcaseComponent>())
            {
                var sc = world.GetComponent<GardenShowcaseComponent>(e);
                var p = world.GetComponent<Transform3DComponent>(e).Position;
                bool big = sc.Group == GardenCreatureModels.Ironhorn;
                var pose = new GardenPose
                {
                    Time = _time + e.Id * .37f,
                    Walk = _time * (big ? 6f : 11f) + e.Id,
                    Stride = sc.Walk ? 1f : 0f,
                    Windup = sc.Walk ? MathF.Max(0f, MathF.Sin(_time * 1.3f + e.Id)) : 0f,
                    Lean = sc.Group == GardenCreatureModels.SnapBulb ? MathF.Max(0f, MathF.Sin(_time * 1.3f + e.Id)) * .45f : 0f,
                    Flap = _time * 14f, FlapAmount = .7f,
                };
                float r = MathF.Max(.3f, ThingHeight(sc.Group) * (big ? .9f : .5f));
                float lift = sc.Lift < 0f ? -(_things?.Data.Group(sc.Group)?.Bounds.Min.Y ?? 0f) : sc.Lift;
                Shadow(p, sc.Lift > 0f ? r * .6f : r, .3f);
                DrawThing(sc.Group, p + new Vector3(0f, lift, 0f), sc.Yaw, sc.Scale <= 0f ? 1f : sc.Scale, pose, Color.White, 0f, Matrix.Identity);
            }
        }

        /// <summary>A creature from its code-built model, plus the tells that stay primitives (stun stars, sleep motes).</summary>
        private bool DrawCreatureModel(World world, Entity e, GardenCreatureComponent gc, CreatureComponent c, bool hasBrain, Vector3 p, float ground, float yaw,
            float deadScale, bool windup, float tell, bool dark, float emissive)
        {
            string group = GardenCreatureModels.GroupOf(gc.Kind);
            bool moth = gc.Kind == CreatureKind.GloomMoth;
            bool charging = hasBrain && c.Mode == CreatureMode.Charge;
            float speed = Speed(e.Id, p);
            var pose = new GardenPose
            {
                Time = _time + e.Id * .37f,
                Walk = _time * (gc.Kind == CreatureKind.Ironhorn ? (charging ? 15f : 6f) : 13f) + e.Id,
                Stride = gc.Dead ? 0f : MathHelper.Clamp(speed / 1.4f, 0f, 1f),
                Windup = windup ? .65f + .35f * tell : 0f,
                Lean = gc.Kind == CreatureKind.SnapBulb ? (windup ? .45f : hasBrain && c.Mode == CreatureMode.Recover ? -.12f : .06f) : 0f,
                Flap = _time * (c.Asleep ? 2f : 16f) + e.Id,
                FlapAmount = c.Asleep ? .1f : .75f,
            };
            Vector3 at = moth ? new Vector3(p.X, MathF.Max(ground + .3f, p.Y), p.Z) : new Vector3(p.X, ground + (charging ? MathF.Abs(MathF.Sin(_time * 20f)) * .12f : 0f), p.Z);
            Color tint = dark && !moth ? Shade(Color.White, true) : Color.White;
            if (windup) tint = Color.Lerp(tint, new Color(255, 110, 90), tell * .55f);
            if (!DrawThing(group, at, yaw, deadScale, pose, tint, emissive, Matrix.Identity)) return false;

            _batch.Offset = Vector3.Zero;
            var fwd = SquadRules.Forward(yaw);
            if (gc.Kind == CreatureKind.Ironhorn && hasBrain && c.Stunned)
            {
                var head = at + fwd * 1.9f + new Vector3(0f, 1.6f, 0f);
                for (int i = 0; i < 4; i++)
                {
                    float a = _time * 4f + i * MathHelper.PiOver2;
                    _batch.Cube(head + new Vector3(MathF.Cos(a) * .9f, 0f, MathF.Sin(a) * .9f), new Vector3(.22f), new Color(255, 236, 120), a, 1f, 1f);
                }
            }
            if (moth && c.Asleep && !gc.Dead)
                for (int i = 0; i < 3; i++)
                    _batch.Cube(at + new Vector3(MathF.Cos(_time * 3f + i * 2.1f) * .6f, .7f, MathF.Sin(_time * 3f + i * 2.1f) * .6f), new Vector3(.12f), new Color(255, 240, 150), _time, 1f, 1f);
            return true;
        }

        private void Eyes(Vector3 head, Vector3 fwd, Vector3 right, float spread, float size, Color? color = null)
        {
            var c = color ?? Color.White;
            _batch.Sphere(head + fwd * .2f + right * spread + new Vector3(0f, .08f, 0f), new Vector3(size), c, 0f, 1f, .4f);
            _batch.Sphere(head + fwd * .2f - right * spread + new Vector3(0f, .08f, 0f), new Vector3(size), c, 0f, 1f, .4f);
        }

        private void Legs(Vector3 center, Vector3 fwd, Vector3 right, int pairs, float reach, float height, Color color, int seed, float speed = 1f)
        {
            for (int i = 0; i < pairs; i++)
            {
                float along = (i - (pairs - 1) / 2f) * (reach * .6f);
                float step = MathF.Sin(_time * 10f * speed + i * 1.7f + seed) * .12f;
                for (int side = -1; side <= 1; side += 2)
                {
                    var hip = center + fwd * along + right * side * reach * .35f;
                    var foot = new Vector3(hip.X, 0f, hip.Z) + right * side * reach * .45f + fwd * step * side;
                    var knee = (hip + foot) * .5f + new Vector3(0f, height * .5f, 0f);
                    _batch.Segment(hip, knee, .06f + reach * .02f, color);
                    _batch.Segment(knee, foot, .05f + reach * .02f, color);
                }
            }
        }

        private void DrawHelpers(World world, bool modelsDrawn)
        {
            _batch.Offset = Vector3.Zero;
            foreach (var e in world.Query<SquadMemberComponent>())
            {
                var m = world.GetComponent<SquadMemberComponent>(e);
                var t = world.GetComponent<Transform3DComponent>(e);
                var a = world.GetComponent<SquadAbilitiesComponent>(e);
                var p = t.Position;
                var recipe = GardenKinds.Of(m.Kind);
                bool dark = Dark(world, p);
                Color body = Shade(recipe.Color, dark && m.Kind != (int)HelperKind.Fairy);
                float yaw = t.Rotation.Y;
                Vector3 fwd = SquadRules.Forward(yaw), right = new Vector3(-fwd.Z, 0f, fwd.X);
                bool moving = m.State == SquadState.Following || (m.State == SquadState.Working && (!m.Arrived || m.Job == SquadJob.Carry));
                float hop = moving ? MathF.Abs(MathF.Sin(m.StateTime * 14f + e.Id)) * .05f : 0f;
                bool flying = m.State == SquadState.Thrown || m.State == SquadState.Knocked;
                float ground = G(p);
                Shadow(new Vector3(p.X, ground + .02f, p.Z), a.Radius * (flying ? .7f : 1f), flying ? .18f : .28f);
                if (modelsDrawn)
                {
                    if (m.Kind == (int)HelperKind.Fairy && GardenLight.InDarkZone(world, p))
                        _batch.Sphere(p, new Vector3(.8f), new Color(220, 255, 170), 0f, .07f, 1f);
                    continue;
                }
                Matrix spin = flying ? Matrix.CreateRotationX(t.Rotation.X) : Matrix.Identity;

                switch ((HelperKind)m.Kind)
                {
                    case HelperKind.Golem:
                    {
                        var c = p + new Vector3(0f, hop, 0f);
                        float s = a.Radius * 2f;
                        _batch.Draw(PrimitiveShape3D.Cube, Matrix.CreateScale(s, s * .9f, s) * spin * Matrix.CreateRotationY(yaw) * Matrix.CreateTranslation(c), body);
                        _batch.Draw(PrimitiveShape3D.Cube, Matrix.CreateScale(s * .6f) * spin * Matrix.CreateRotationY(yaw + .3f) * Matrix.CreateTranslation(c + new Vector3(0f, s * .6f, 0f) + fwd * s * .1f), Shade(recipe.Accent, dark));
                        _batch.Cube(c + new Vector3(0f, s * .65f, 0f) + fwd * s * .42f, new Vector3(s * .18f, s * .12f, .04f), new Color(110, 220, 255), yaw, 1f, .9f);
                        if (!flying)
                        {
                            float swing = moving ? MathF.Sin(m.StateTime * 10f) * .15f : 0f;
                            _batch.Cube(c + right * s * .62f + fwd * swing, new Vector3(s * .3f, s * .55f, s * .3f), body * .9f, yaw);
                            _batch.Cube(c - right * s * .62f - fwd * swing, new Vector3(s * .3f, s * .55f, s * .3f), body * .9f, yaw);
                        }
                        break;
                    }
                    case HelperKind.Fairy:
                    {
                        var c = p + new Vector3(0f, MathF.Sin(_time * 5f + e.Id) * .08f, 0f);
                        _batch.Sphere(c, new Vector3(.32f, .4f, .32f), body, yaw, 1f, .55f);
                        _batch.Sphere(c + new Vector3(0f, .27f, 0f), new Vector3(.24f), new Color(236, 255, 200), yaw, 1f, .7f);
                        float flap = MathF.Sin(_time * 22f + e.Id) * .6f;
                        for (int side = -1; side <= 1; side += 2)
                        {
                            var wing = c + right * side * .28f + new Vector3(0f, .1f, 0f) - fwd * .05f;
                            _batch.Draw(PrimitiveShape3D.Cube, Matrix.CreateScale(.42f, .03f, .26f) * Matrix.CreateRotationZ(flap * side + .3f * side) * Matrix.CreateRotationY(yaw) * Matrix.CreateTranslation(wing),
                                new Color(180, 240, 140), 1f, .6f);
                        }
                        if (GardenLight.InDarkZone(world, p))
                            _batch.Sphere(c, new Vector3(.8f), new Color(220, 255, 170), 0f, .07f, 1f);
                        break;
                    }
                    default:
                    {
                        var c = p + new Vector3(0f, hop, 0f);
                        _batch.Draw(PrimitiveShape3D.Sphere, Matrix.CreateScale(.42f, .34f, .56f) * spin * Matrix.CreateRotationY(yaw) * Matrix.CreateTranslation(c), body);
                        var head = c + fwd * .3f + new Vector3(0f, .1f, 0f);
                        _batch.Sphere(head, new Vector3(.26f), Shade(recipe.Accent, dark), yaw);
                        _batch.Sphere(head + fwd * .1f + right * .07f + new Vector3(0f, .05f, 0f), new Vector3(.08f), Color.White, 0f, 1f, .3f);
                        _batch.Sphere(head + fwd * .1f - right * .07f + new Vector3(0f, .05f, 0f), new Vector3(.08f), Color.White, 0f, 1f, .3f);
                        _batch.Segment(head + right * .06f, head + right * .14f + fwd * .15f + new Vector3(0f, .25f, 0f), .025f, recipe.Accent);
                        _batch.Segment(head - right * .06f, head - right * .14f + fwd * .15f + new Vector3(0f, .25f, 0f), .025f, recipe.Accent);
                        if (!flying)
                            for (int i = -1; i <= 1; i++)
                                for (int side = -1; side <= 1; side += 2)
                                {
                                    float step = moving ? MathF.Sin(m.StateTime * 18f + i * 2f + side) * .06f : 0f;
                                    var hip = c + fwd * (i * .14f) + right * side * .12f;
                                    var foot = new Vector3(hip.X, ground, hip.Z) + right * side * .14f + fwd * step;
                                    _batch.Segment(hip, foot, .03f, recipe.Accent);
                                }
                        break;
                    }
                }
            }
        }

        private void DrawKeeper(World world)
        {
            foreach (var e in world.Query<KeeperComponent>())
            {
                var k = world.GetComponent<KeeperComponent>(e);
                var t = world.GetComponent<Transform3DComponent>(e);
                var p = new Vector3(t.Position.X, G(t.Position), t.Position.Z);
                bool ko = k.KnockedOut;
                bool invuln = world.TryGetComponent<StatsComponent>(e, out var stats) && stats.IsInvulnerable && !ko;
                if (invuln && (int)(_time * 20f) % 2 == 0) { Shadow(p, .45f); continue; }
                float yaw = t.Rotation.Y;
                Vector3 fwd = SquadRules.Forward(yaw), right = new Vector3(-fwd.Z, 0f, fwd.X);
                float speed = world.TryGetComponent<ECS_Base.Mechanics.Movement3D.Components.CharacterController3DComponent>(e, out var cc) ? new Vector2(cc.Velocity.X, cc.Velocity.Z).Length() : 0f;
                float walk = speed > .3f ? MathF.Sin(_time * 12f) : 0f;
                Color coat = Color.Lerp(new Color(52, 92, 170), Color.White, k.HurtFlash * .7f);
                Shadow(p, .45f, .32f);
                if (ko)
                {
                    _batch.Draw(PrimitiveShape3D.Cylinder, Matrix.CreateScale(.62f, .9f, .62f) * Matrix.CreateRotationX(MathHelper.PiOver2) * Matrix.CreateRotationY(yaw) * Matrix.CreateTranslation(p + new Vector3(0f, .3f, 0f)), coat);
                    continue;
                }
                // Legs, body, head, beacon antenna (the swarm's rally point).
                _batch.Cube(p + right * .14f + fwd * walk * .12f + new Vector3(0f, .22f, 0f), new Vector3(.16f, .44f, .18f), new Color(60, 50, 44), yaw);
                _batch.Cube(p - right * .14f - fwd * walk * .12f + new Vector3(0f, .22f, 0f), new Vector3(.16f, .44f, .18f), new Color(60, 50, 44), yaw);
                _batch.Cylinder(p + new Vector3(0f, .78f, 0f), new Vector3(.64f, .7f, .64f), coat, yaw);
                _batch.Cube(p + new Vector3(0f, .85f, 0f) - fwd * .3f, new Vector3(.45f, .5f, .2f), new Color(150, 110, 70), yaw); // satchel
                _batch.Cube(p + right * .38f + new Vector3(0f, .85f, 0f) - fwd * walk * .1f, new Vector3(.14f, .5f, .14f), coat * .85f, yaw);
                _batch.Cube(p - right * .38f + new Vector3(0f, .85f, 0f) + fwd * walk * .1f, new Vector3(.14f, .5f, .14f), coat * .85f, yaw);
                var head = p + new Vector3(0f, 1.38f, 0f);
                _batch.Sphere(head, new Vector3(.52f), new Color(240, 214, 176), yaw);
                _batch.Sphere(head + fwd * .2f + right * .1f + new Vector3(0f, .04f, 0f), new Vector3(.09f), new Color(30, 30, 40));
                _batch.Sphere(head + fwd * .2f - right * .1f + new Vector3(0f, .04f, 0f), new Vector3(.09f), new Color(30, 30, 40));
                _batch.Segment(head + new Vector3(0f, .22f, 0f), head + new Vector3(0f, .7f, 0f) - fwd * .1f, .05f, new Color(80, 80, 90));
                bool whistling = world.TryGetComponent<SquadLeaderComponent>(e, out var leader) && leader.Whistling;
                var beacon = head + new Vector3(0f, .75f, 0f) - fwd * .1f;
                _batch.Sphere(beacon, new Vector3(whistling ? .26f : .18f), whistling ? new Color(255, 120, 90) : new Color(120, 230, 255), 0f, 1f, 1f);
            }
        }

        private void DrawProjectiles(World world)
        {
            foreach (var e in world.Query<CreatureProjectileComponent>())
            {
                var p = world.GetComponent<Transform3DComponent>(e).Position;
                _batch.Offset = Vector3.Zero;
                _batch.Sphere(p, new Vector3(.45f), new Color(170, 210, 80), 0f, 1f, .3f);
                Shadow(new Vector3(p.X, G(p) + .02f, p.Z), .3f, .2f);
            }
        }

        private void DrawSprinklers(World world)
        {
            foreach (var e in world.Query<SprinklerComponent>())
            {
                var s = world.GetComponent<SprinklerComponent>(e);
                var cycle = world.GetComponent<Hazard3D.Components.TimedCycleComponent>(e);
                var p = world.GetComponent<Transform3DComponent>(e).Position;
                // Post, spinning head, and a tell: drips before it turns on.
                _batch.Cylinder(p + new Vector3(0f, .5f, 0f), new Vector3(.25f, 1f, .25f), new Color(70, 120, 70));
                float spin = cycle.Active ? _time * 9f : _time * .3f;
                var head = p + new Vector3(0f, 1.05f, 0f);
                _batch.Cylinder(head, new Vector3(.55f, .18f, .55f), new Color(200, 196, 180));
                for (int k = 0; k < 2; k++)
                {
                    float a = spin + k * MathF.PI;
                    _batch.Segment(head, head + new Vector3(MathF.Cos(a) * .6f, .15f, MathF.Sin(a) * .6f), .06f, new Color(214, 170, 70));
                }
                if (cycle.Warning)
                    _batch.Sphere(head + new Vector3(0f, .3f + MathF.Abs(MathF.Sin(_time * 12f)) * .2f, 0f), new Vector3(.18f), new Color(150, 200, 255), 0f, .8f, .6f);
                if (cycle.Active)
                {
                    // The spray: translucent arcs out to the radius, and wet ground.
                    _batch.Cylinder(new Vector3(p.X, G(p) + .05f, p.Z), new Vector3(s.Radius * 2f, .02f, s.Radius * 2f), new Color(130, 180, 230), 0f, .28f, .2f);
                    for (int k = 0; k < 10; k++)
                    {
                        float a = spin * .35f + k * MathHelper.TwoPi / 10f;
                        for (int i = 1; i <= 5; i++)
                        {
                            float f = i / 5f;
                            var at = head + new Vector3(MathF.Cos(a) * s.Radius * f, MathF.Sin(f * MathF.PI) * 1.6f - f * .8f, MathF.Sin(a) * s.Radius * f);
                            _batch.Sphere(at, new Vector3(.22f), new Color(190, 225, 255), 0f, .55f, .5f);
                        }
                    }
                }
            }
            foreach (var e in world.Query<Data.ValveComponent>())
            {
                var p = world.GetComponent<Transform3DComponent>(e).Position;
                var site = world.GetComponent<WorkSiteComponent>(e);
                _batch.Cylinder(new Vector3(p.X, p.Y + .06f, p.Z), new Vector3(2.6f, .12f, 2.6f), site.Held ? new Color(120, 200, 120) : new Color(150, 150, 160));
                // A red valve wheel on a pipe stub that turns while held.
                var hub = p + new Vector3(0f, .9f, 0f);
                _batch.Cylinder(p + new Vector3(0f, .45f, 0f), new Vector3(.18f, .9f, .18f), new Color(120, 120, 130));
                float turn = site.Held ? _time * 3f : 0f;
                for (int k = 0; k < 4; k++)
                {
                    float a = turn + k * MathHelper.PiOver2;
                    _batch.Segment(hub, hub + new Vector3(MathF.Cos(a) * .55f, 0f, MathF.Sin(a) * .55f), .07f, new Color(200, 50, 40));
                }
                _batch.Cylinder(hub, new Vector3(1.15f, .1f, 1.15f), new Color(200, 50, 40), 0f, 1f, .1f);
                // Weight readout pips: how much weight is on it (whole pips, no ring).
                int need = (int)MathF.Ceiling(site.PressNeeded), have = (int)MathF.Floor(site.Pressing);
                for (int i = 0; i < need; i++)
                {
                    float x = (i - (need - 1) / 2f) * .32f;
                    _batch.Cube(hub + new Vector3(x, .7f, 0f), new Vector3(.22f), i < have ? new Color(255, 220, 90) : new Color(70, 70, 80), 0f, 1f, i < have ? .6f : 0f);
                }
            }
            // The hose: a coil by the hook until the nozzle arrives, then a green bridge to the island.
            var terrain = TerrainGround.For(world);
            var hose = terrain?.Deck(GardenMap.HoseDeck);
            if (hose != null)
            {
                var hook = GardenMap.HoseHook;
                var hp = new Vector3(hook.X, G(hook), hook.Z);
                _batch.Cylinder(hp + new Vector3(0f, .6f, 0f), new Vector3(.2f, 1.2f, .2f), new Color(110, 110, 120));
                if (hose.Enabled)
                {
                    float z = (hose.Min.Y + hose.Max.Y) / 2f;
                    for (float x = hose.Min.X; x < hose.Max.X; x += .5f)
                    {
                        float y = hose.Height - .05f + MathF.Sin(x * 1.7f) * .03f;
                        _batch.Segment(new Vector3(x, y, z - .35f), new Vector3(x + .55f, y, z - .35f), .32f, new Color(70, 150, 70));
                        _batch.Segment(new Vector3(x, y, z + .35f), new Vector3(x + .55f, y, z + .35f), .32f, new Color(60, 136, 62));
                    }
                }
                else
                    for (int k = 0; k < 3; k++)
                        _batch.Cylinder(hp + new Vector3(-1.4f, .15f + k * .28f, .8f), new Vector3(1.6f - k * .2f, .25f, 1.6f - k * .2f), new Color(70, 150, 70));
            }
            // Compost steam (soft puffs rising from the heap).
            var top = new Vector3(GardenMap.CompostTop.X, 0f, GardenMap.CompostTop.Y);
            top.Y = G(top);
            for (int k = 0; k < 5; k++)
            {
                float t = (_time * .25f + k / 5f) % 1f;
                float a = k * 2.1f;
                var at = top + new Vector3(MathF.Cos(a) * 2.5f, .5f + t * 4f, MathF.Sin(a) * 2.5f);
                _batch.Sphere(at, new Vector3(.8f + t * 1.4f), new Color(230, 230, 220), 0f, .22f * (1f - t), .3f);
            }
        }

        // ------------------------------------------------------------------ cursor

        private void DrawCursor(World world)
        {
            _batch.Offset = Vector3.Zero;
            if (!GardenFlow.IsPlaying(world)) return;
            foreach (var e in world.Query<SquadLeaderComponent>())
            {
                var leader = world.GetComponent<SquadLeaderComponent>(e);
                var kp = world.GetComponent<Transform3DComponent>(e).Position;
                var cursor = leader.Cursor;
                // Segmented ring at the cursor (the user dislikes smooth rings: segments only).
                Color ringColor = leader.SelectedKind >= 0 ? GardenKinds.ColorOf(leader.SelectedKind) : new Color(230, 230, 230);
                Ring(cursor, .55f, 10, ringColor, _time * 1.2f, .12f);

                if (leader.Whistling)
                    Ring(cursor, MathF.Max(.4f, leader.WhistleRadius), 28, new Color(255, 96, 60), -_time * 2f, .22f);

                // Aimed target (snap or lock): a marker on it, and the arc lands on it.
                Vector3 aim = cursor;
                bool locked = false;
                foreach (var ce in world.Query<ThirdPersonRigComponent>()) locked = world.GetComponent<ThirdPersonRigComponent>(ce).LockTargetId >= 0;
                if (leader.HasThrowTarget && world.TryGetEntity(leader.ThrowTargetId, out var aimed) && world.TryGetComponent<Transform3DComponent>(aimed, out var at))
                {
                    aim = SquadCommandSystem.LandingSpot(world, aimed, at.Position, kp);
                    DrawTargetMarker(world, aimed, at.Position, locked ? new Color(255, 236, 120) : ringColor, locked);
                }

                // Throw arc preview: dots on the path to the landing point.
                if (leader.FollowerCount > 0 && leader.SelectedKind >= 0)
                {
                    var abilities = GardenKinds.Of(leader.SelectedKind).Abilities;
                    var start = kp + new Vector3(0f, .9f, 0f);
                    var land = SquadCommandSystem.ClampThrow(kp, aim, leader.ThrowRange * abilities.ThrowRangeScale);
                    land.Y = SquadRules.RestHeight(abilities) + G(land);
                    var v = SquadCommandSystem.LaunchVelocity(start, land, abilities.ThrowAirTime);
                    float time = SquadRules.DistanceXZ(start, land) / MathF.Max(.01f, new Vector2(v.X, v.Z).Length());
                    for (int i = 1; i < 10; i++)
                    {
                        float tt = time * i / 10f;
                        var q = start + v * tt + new Vector3(0f, -.5f * SquadRules.Gravity * tt * tt, 0f);
                        _batch.Cube(q, new Vector3(.1f), ringColor, 0f, .7f, .5f);
                    }
                    Ring(land, .3f, 6, ringColor, 0f, .08f, .8f);
                }
            }
        }

        /// <summary>Marks the throw target: four corner brackets on the ground round it and a pip bobbing over it (bigger when locked).</summary>
        private void DrawTargetMarker(World world, Entity target, Vector3 p, Color color, bool locked)
        {
            float radius = .6f, height = 1f;
            if (world.TryGetComponent<SwarmTargetComponent>(target, out var st)) { radius = st.Radius; height = st.Radius * 1.4f + (p.Y - G(p)); }
            else if (world.TryGetComponent<CarryableComponent>(target, out var c)) { radius = c.Radius; height = c.Radius * 1.3f + .3f; }
            else if (world.TryGetComponent<ECS_Base.Mechanics.Navigation.Components.GroundBlockerComponent>(target, out var b) && b.Active) { radius = MathF.Max(b.Half.X, b.Half.Y); height = 2.4f; }
            else if (world.TryGetComponent<WorkSiteComponent>(target, out var site)) { radius = site.Radius * .8f; height = 1.2f; }
            float r = radius + .35f + MathF.Sin(_time * 6f) * .06f;
            float spin = _time * (locked ? 1.6f : .8f);
            for (int i = 0; i < 4; i++)
            {
                float a = spin + i * MathHelper.PiOver2;
                for (int k = -1; k <= 1; k += 2)
                {
                    var p0 = new Vector3(p.X + MathF.Cos(a) * r, 0f, p.Z + MathF.Sin(a) * r);
                    var p1 = new Vector3(p.X + MathF.Cos(a + k * .35f) * r, 0f, p.Z + MathF.Sin(a + k * .35f) * r);
                    p0.Y = G(p0) + .1f; p1.Y = G(p1) + .1f;
                    _batch.Segment(p0, p1, locked ? .2f : .14f, color, 1f, .9f);
                }
            }
            float top = G(p) + height + .45f + MathF.Abs(MathF.Sin(_time * 4f)) * .2f;
            var tip = new Vector3(p.X, top, p.Z);
            float s = locked ? .3f : .22f;
            _batch.Cube(tip, new Vector3(s, s * .6f, s), color, MathHelper.PiOver4, 1f, .9f);
            _batch.Cube(tip + new Vector3(0f, s * .9f, 0f), new Vector3(s * .5f, s * .9f, s * .5f), color, MathHelper.PiOver4, 1f, .9f);
        }

        private void Ring(Vector3 center, float radius, int segments, Color color, float phase, float thickness, float alpha = 1f)
        {
            float gap = .55f;
            for (int i = 0; i < segments; i++)
            {
                float a0 = phase + i * MathHelper.TwoPi / segments;
                float a1 = a0 + MathHelper.TwoPi / segments * gap;
                var p0 = new Vector3(center.X + MathF.Cos(a0) * radius, 0f, center.Z + MathF.Sin(a0) * radius);
                var p1 = new Vector3(center.X + MathF.Cos(a1) * radius, 0f, center.Z + MathF.Sin(a1) * radius);
                p0.Y = G(p0) + .08f;
                p1.Y = G(p1) + .08f;
                _batch.Segment(p0, p1, thickness, color, alpha, .8f);
            }
        }
    }

    /// <summary>Read-only view of the session for presentation code that has no constructor access (set by the config).</summary>
    public static class GardenSessionView
    {
        public static GardenProgress Progress;
    }
}
