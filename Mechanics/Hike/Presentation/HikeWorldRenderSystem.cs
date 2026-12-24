using System;
using System.Collections.Generic;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Hike.Components;
using ECS_Base.Mechanics.Hike.Data;
using ECS_Base.Mechanics.Minigames.Data;
using ECS_Base.Mechanics.SideScroller.Components;
using ECS_Base.Mechanics.SideScroller.Systems;
using ECS_Base.Mechanics.Rendering;
using ECS_Base.Mechanics.Rendering.PostProcess;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ECS_Base.Mechanics.Hike.Presentation
{
    /// <summary>
    /// Draws the island: sky, distant skyline, sea, cave back walls, terrain (baked per 256 px chunk from the pixel
    /// grid, re-baked when a cracked tile breaks), trees and huts, props, pickups, NPCs, critters, the hero, water and
    /// particles. Flat colors per region; outlines from the grid.
    /// </summary>
    public sealed partial class HikeWorldRenderSystem : IDisposable
    {
        private readonly GraphicsDevice _device;
        private readonly SpriteBatch _batch;
        private readonly HikeShapes _s;
        private Texture2D[,] _chunks;
        private HikeTerrain _builtFor;
        private bool _detail = true;
        private int[] _regionOfTile;
        private readonly List<(Vector2 foot, int kind, float size, Color leaves)> _trees = new List<(Vector2, int, float, Color)>();
        private float[] _skyline;
        private float _skylineSnow, _skylineMax;
        private int[,] _chunkUsed;
        private int _frame;
        private readonly PostProcessStack _post;
        private PostProcessProfile _look;
        private float _lastTime = -1f;
        private PostProcessProfile _profile = PostProcessProfile.Off;

        public HikeWorldRenderSystem(GraphicsDevice device)
        {
            _device = device;
            _batch = new SpriteBatch(device);
            _s = new HikeShapes(device) { Batch = _batch };
            _post = new PostProcessStack(device);
        }

        public static Matrix View(HikeGame game) => View(game, RenderResolution.Matrix, RenderResolution.Scale);

        /// <summary>World -> output: <paramref name="output"/> maps the virtual 1280x720 frame to the target, <paramref name="outputScale"/> is its scale.</summary>
        public static Matrix View(HikeGame game, Matrix output, float outputScale)
        {
            float zoom = game.Zoom;
            float scale = zoom * outputScale;
            var cam = game.Camera;
            if (game.Shake > 0f) cam += new Vector2(MathF.Sin(game.Time * 71f), MathF.Cos(game.Time * 53f)) * game.Shake / zoom;
            // Snap to whole output pixels so the terrain does not shimmer.
            cam = new Vector2(MathF.Round(cam.X * scale) / scale, MathF.Round(cam.Y * scale) / scale);
            return Matrix.CreateTranslation(-cam.X, -cam.Y, 0f) * Matrix.CreateScale(zoom, zoom, 1f) * Matrix.CreateTranslation(640f, 360f, 0f) * output;
        }

        /// <summary>Eases the post-process look toward the one for where Moss is (altitude, caves, the ending).</summary>
        private PostProcessProfile Look(HikeGame game)
        {
            if (!game.PostLook) return PostProcessProfile.Off;
            float dt = _lastTime < 0f ? 1f : Math.Clamp(game.Time - _lastTime, 0f, .25f);
            _lastTime = game.Time;
            var t = game.Terrain;
            float altitude = 1f - Math.Clamp(game.Camera.Y / (t.Height * .85f), 0f, 1f);
            var region = HikeContent.RegionAt((int)(game.Camera.X / HikeTerrain.TileSize), (int)(game.Camera.Y / HikeTerrain.TileSize));
            bool ending = game.Mode == HikeMode.Ending || game.Mode == HikeMode.Credits;
            var target = HikeLook.Target(altitude, region.Cave && game.HasPlayer, ending, game.DisplayTimeOfDay);
            if (_look == null || dt >= 1f) _look = target;
            else _look = PostProcessProfile.Lerp(_look, target, 1f - MathF.Exp(-dt * 3f / HikeLook.EaseSeconds));
            return _look;
        }

        public void Draw(World world)
        {
            var game = HikeGame.Of(world);
            if (game == null) return;
            var t = game.Terrain;
            if (_builtFor != t) Build(t);
            if (_detail != game.TerrainDetail)
            {
                _detail = game.TerrainDetail;
                foreach (var chunk in _chunks) chunk?.Dispose();
                Array.Clear(_chunks);
            }
            RefreshChunks(t, game);

            // Everything up to the UI goes through the post-process stack (chunky pixels, grade, vignette, glows).
            var look = Look(game);
            var sceneMatrix = _post.BeginScene(look, Color.Black);
            float sceneScale = _post.SceneScale;
            _profile = look;

            // ---------------------------------------------------------------- sky (screen space)
            _batch.Begin(samplerState: SamplerState.LinearClamp, transformMatrix: sceneMatrix);
            float height01 = Math.Clamp(game.Camera.Y / t.Height, 0f, 1f);
            var top = Color.Lerp(new Color(70, 120, 196), new Color(110, 160, 214), height01);
            var bottom = Color.Lerp(new Color(176, 214, 238), new Color(214, 232, 240), height01);
            float tod = game.DisplayTimeOfDay;
            var sky = HikeLook.DaySky(tod);
            top = Color.Lerp(top, sky.top, sky.weight);
            bottom = Color.Lerp(bottom, sky.bottom, sky.weight);
            for (int i = 0; i < 24; i++)
                _s.Rect(0, i * 30, 1280, 31, Color.Lerp(top, bottom, i / 23f));
            DrawSkyLights(tod, sky.stars);
            DrawSkyline(game);
            DrawClouds(game);
            _batch.End();

            // ---------------------------------------------------------------- world
            var view = View(game, sceneMatrix, sceneScale);
            var toScreen = View(game, Matrix.Identity, sceneScale);
            _batch.Begin(samplerState: SamplerState.PointClamp, transformMatrix: view);
            float vw = 1280f / game.Zoom + 64f, vh = 720f / game.Zoom + 64f;
            int tx0 = Math.Max(0, (int)((game.Camera.X - vw / 2f) / HikeTerrain.TileSize)), tx1 = Math.Min(t.TilesWide - 1, (int)((game.Camera.X + vw / 2f) / HikeTerrain.TileSize));
            int ty0 = Math.Max(0, (int)((game.Camera.Y - vh / 2f) / HikeTerrain.TileSize)), ty1 = Math.Min(t.TilesHigh - 1, (int)((game.Camera.Y + vh / 2f) / HikeTerrain.TileSize));

            // Cave back walls.
            for (int ty = ty0; ty <= ty1; ty++)
                for (int tx = tx0; tx <= tx1; tx++)
                {
                    var tile = t.TileAt(tx, ty);
                    if (HikeLegend.IsSolidTile(tile) && tile != HikeTile.SlopeUp && tile != HikeTile.SlopeDown && tile != HikeTile.GentleUpLow && tile != HikeTile.GentleUpHigh && tile != HikeTile.GentleDownHigh && tile != HikeTile.GentleDownLow) continue;
                    // Slope tiles are half air: use the cave shade of the open tiles around them.
                    float shade = HikeLegend.IsSolidTile(tile)
                        ? Math.Max(t.CaveShade(tx, ty - 1), Math.Max(t.CaveShade(tx - 1, ty), t.CaveShade(tx + 1, ty)))
                        : t.CaveShade(tx, ty);
                    if (shade <= 0f) continue;
                    var region = HikeContent.Regions[_regionOfTile[ty * t.TilesWide + tx]];
                    var wall = HikeShapes.Darken(Color.Lerp(HikeContent.RockAt(ty, t.TilesHigh), region.Back, .5f), .3f) * shade;
                    _s.Rect(tx * HikeTerrain.TileSize, ty * HikeTerrain.TileSize, HikeTerrain.TileSize, HikeTerrain.TileSize, wall);
                    // Glowworms hang from the grotto's ceilings (a thread and a soft green-blue dot).
                    if (region.Glowworms && HikeLegend.IsSolidTile(t.TileAt(tx, ty - 1)) && !HikeLegend.IsSolidTile(tile))
                    {
                        uint h = HikeTerrainPainter.Hash(tx, ty);
                        if (h % 3 == 0)
                        {
                            float gx = tx * HikeTerrain.TileSize + 6 + h % 20, len = 6 + (h >> 5) % 22;
                            float pulse = .7f + .3f * MathF.Sin(game.Time * 1.7f + h % 7);
                            _s.Rect(gx, ty * HikeTerrain.TileSize, 1f, len, new Color(140, 220, 210, 70));
                            _s.Rect(gx - .5f, ty * HikeTerrain.TileSize + len, 2f, 2f, new Color(170, 255, 230) * pulse);
                            if (h % 2 == 0) _post.Glow(Vector2.Transform(new Vector2(gx, ty * HikeTerrain.TileSize + len), toScreen), 18f, new Color(120, 255, 220) * (.3f * pulse));
                        }
                    }
                }

            // Trees and buildings behind everything.
            foreach (var tree in _trees)
                if (tree.foot.X > game.Camera.X - vw && tree.foot.X < game.Camera.X + vw && tree.foot.Y > game.Camera.Y - vh && tree.foot.Y < game.Camera.Y + vh + 60)
                    HikeActorPainter.Tree(_s, tree.foot, tree.kind, tree.size, tree.leaves, game.Time);
            DrawHuts(game);

            // Terrain (chunks are baked when they first come into view).
            for (int cy = 0; cy < _chunks.GetLength(1); cy++)
                for (int cx = 0; cx < _chunks.GetLength(0); cx++)
                {
                    float x = cx * HikeTerrain.ChunkSize, y = cy * HikeTerrain.ChunkSize;
                    if (x > game.Camera.X + vw / 2f || x + HikeTerrain.ChunkSize < game.Camera.X - vw / 2f) continue;
                    if (y > game.Camera.Y + vh / 2f || y + HikeTerrain.ChunkSize < game.Camera.Y - vh / 2f) continue;
                    if (_chunks[cx, cy] == null) BakeChunk(t, cx, cy);
                    _chunkUsed[cx, cy] = _frame;
                    _batch.Draw(_chunks[cx, cy], new Vector2(x, y), Color.White);
                }
            _frame++;

            // Brambles.
            for (int ty = ty0; ty <= ty1; ty++)
                for (int tx = tx0; tx <= tx1; tx++)
                {
                    var tile = t.TileAt(tx, ty);
                    if (tile == HikeTile.Bramble) Bramble(tx, ty);
                    else if (tile == HikeTile.Updraft)
                    {
                        // Updrafts read as a faint rising shimmer (round 3: the warm vents were an empty dark room).
                        float x = tx * HikeTerrain.TileSize, y = ty * HikeTerrain.TileSize;
                        _s.Rect(x, y, HikeTerrain.TileSize, HikeTerrain.TileSize, new Color(230, 240, 255) * .05f);
                        uint h = HikeTerrainPainter.Hash(tx, 3);
                        for (int k = 0; k < 2; k++)
                        {
                            float sx = x + 4 + (h >> (k * 4)) % 24;
                            float sy = y + HikeTerrain.TileSize - (game.Time * (70f + k * 30f) + (h % 64) + ty * 13) % HikeTerrain.TileSize;
                            _s.Rect(sx, sy, 1f, 6f, new Color(240, 248, 255) * .22f);
                        }
                    }
                }

            // Props.
            foreach (var e in world.Query<HikeCampfireComponent>())
            {
                var fire = world.GetComponent<HikeCampfireComponent>(e);
                bool lit = game.Progress.Campfires.Contains(fire.Id);
                HikeActorPainter.Campfire(_s, fire.Foot, lit, game.Time);
                float flicker = 1f + MathF.Sin(game.Time * 9f + fire.Foot.X) * .06f;
                _post.Glow(Vector2.Transform(fire.Foot - new Vector2(0, 10), toScreen), (lit ? HikeLook.CampfireGlowRadius : 44f) * flicker, lit ? HikeLook.CampfireGlow : new Color(255, 130, 60) * .16f);
            }
            foreach (var spot in t.Markers)
            {
                if (spot.Kind == HikeMarker.Sign) HikeActorPainter.Sign(_s, spot.Foot);
                else if (spot.Kind == HikeMarker.RaceFinish) HikeActorPainter.Flag(_s, spot.Foot, new Color(240, 200, 60), game.Time);
                else if (spot.Kind == HikeMarker.Summit) HikeActorPainter.Summit(_s, spot.Foot, game.Progress.Has(HikeFlags.Summit), game.Time);
                else if (spot.Kind == HikeMarker.Cairn) HikeActorPainter.Cairn(_s, spot.Foot, game.Progress.Collected.Contains(spot.Id), game.Time);
                else if (spot.Kind == HikeMarker.Lookout) HikeActorPainter.LookoutBench(_s, spot.Foot, game.Progress.Collected.Contains(spot.Id));
                else if (spot.Kind == HikeMarker.Landmark) HikeLandmarkPainter.Draw(_s, spot, HikeContent.LandmarkName(spot), game);
                else if (spot.Kind == HikeMarker.Lantern)
                {
                    bool lit = game.Progress.Collected.Contains(spot.Id) || game.Progress.Has(HikeFlags.LanternsDone);
                    HikeActorPainter.Lantern(_s, spot.Foot, lit, game.Time);
                    if (lit) _post.Glow(Vector2.Transform(spot.Foot + new Vector2(6, -16), toScreen), 70f, new Color(140, 255, 200) * .35f);
                }
            }
            foreach (var e in world.Query<HikePickupComponent>())
            {
                var pickup = world.GetComponent<HikePickupComponent>(e);
                HikeActorPainter.Pickup(_s, pickup, game.Time);
                if (pickup.Kind is HikeMarker.Seed or HikeMarker.Charm or HikeMarker.Bell)
                    _post.Glow(Vector2.Transform(pickup.Center, toScreen), 46f, pickup.Kind == HikeMarker.Charm ? new Color(120, 220, 255) * .5f : new Color(255, 210, 90) * .45f);
            }
            foreach (var spot in t.Markers)
                if (spot.Kind == HikeMarker.Summit && game.Progress.Has(HikeFlags.Summit))
                    _post.Glow(Vector2.Transform(spot.Foot - new Vector2(0, 20), toScreen), 160f, new Color(255, 170, 80) * .6f);

            DrawRound4Props(world, game, toScreen);

            // NPCs (Kip runs the race course while racing).
            foreach (var e in world.Query<HikeNpcComponent>())
            {
                var npc = world.GetComponent<HikeNpcComponent>(e);
                var data = HikeContent.Npc(npc.Id);
                if (data == null) continue;
                var foot = npc.Foot;
                int facing = npc.Facing;
                if (npc.Id == 7 && game.Race.State == RaceClock.Phase.Running)
                {
                    foot = KipRacePosition(game, game.Race.Elapsed / HikeTuning.RaceKipSeconds, out facing);
                }
                // A soft pale halo so NPCs separate from busy ground and read at a distance.
                _s.Ellipse(foot - new Vector2(0, data.Height * .5f), data.Width * .75f + 3f, data.Height * .6f + 3f, new Color(255, 250, 232) * .16f);
                HikeActorPainter.Npc(_s, data, foot, facing, game.Time);
                // Bram's lantern.
                if (npc.Id == 6) _post.Glow(Vector2.Transform(foot + new Vector2(facing * 7f, -24f), toScreen), 70f, new Color(255, 220, 140) * .5f);
            }

            // Critters.
            foreach (var e in world.Query<HikeCritterComponent, SideScrollerBodyComponent>())
            {
                var c = world.GetComponent<HikeCritterComponent>(e);
                if (c.Dead) continue;
                var body = world.GetComponent<SideScrollerBodyComponent>(e);
                if (HikeCritterRecipes.Of(c.Kind).UsesRules) { DrawRound4Critter(world, e, c, body, game, toScreen); continue; }
                int dir = world.TryGetComponent<PatrolWalkerComponent>(e, out var w) ? w.Direction : body.Facing;
                HikeActorPainter.Critter(_s, c, body, dir, game.Time);
            }

            // Hero.
            if (game.HasPlayer)
            {
                var body = world.GetComponent<SideScrollerBodyComponent>(game.Player);
                var motor = world.GetComponent<SideMoveStateComponent>(game.Player);
                var hero = world.GetComponent<HikePlayerComponent>(game.Player);
                if (!hero.Respawning || hero.RespawnTimer > .25f)
                    HikeActorPainter.Hero(_s, body, motor, hero, game.Progress.Abilities, game.Time);
            }

            // Water over everything it covers.
            for (int ty = ty0; ty <= ty1; ty++)
                for (int tx = tx0; tx <= tx1; tx++)
                {
                    if (t.TileAt(tx, ty) != HikeTile.Water) continue;
                    bool covered = t.IsCovered(tx, ty);
                    var color = covered ? new Color(30, 80, 140, 150) : new Color(50, 130, 200, 140);
                    _s.Rect(tx * HikeTerrain.TileSize, ty * HikeTerrain.TileSize, HikeTerrain.TileSize, HikeTerrain.TileSize, color);
                    var above = t.TileAt(tx, ty - 1);
                    if (above != HikeTile.Water && !HikeLegend.IsSolidTile(above))
                    {
                        for (int k = 0; k < 4; k++)
                        {
                            float wave = MathF.Sin(game.Time * 2.5f + tx * 1.7f + k) * 1.2f;
                            _s.Rect(tx * HikeTerrain.TileSize + k * 8, ty * HikeTerrain.TileSize + wave, 8, 2, new Color(200, 236, 255, 200));
                        }
                    }
                }

            // Particles.
            foreach (var p in game.Particles)
            {
                float a = Math.Clamp(p.Life / Math.Max(.01f, p.MaxLife), 0f, 1f);
                _s.Rect(p.Position.X - p.Size / 2f, p.Position.Y - p.Size / 2f, p.Size, p.Size, p.Color * a);
            }
            _batch.End();
            _post.EndScene();
        }

        /// <summary>Kip's race path (k = 0..1): from Kip's spot into the nearest updraft, up it, and over to the flag.</summary>
        public static Vector2 KipRacePosition(HikeGame game, float k, out int facing)
        {
            var path = RacePath(game.Terrain);
            k = Math.Clamp(k, 0f, 1f) * (path.Length - 1);
            int i = Math.Min(path.Length - 2, (int)k);
            var a = path[i] * HikeTerrain.TileSize; var b = path[i + 1] * HikeTerrain.TileSize;
            facing = b.X < a.X ? -1 : 1;
            return Vector2.Lerp(a, b, k - i);
        }

        /// <summary>Race path in tiles (feet): Kip, the updraft column nearest him, its top, the flag.</summary>
        public static Vector2[] RacePath(HikeTerrain t)
        {
            Point kip = Point.Zero, flag = Point.Zero;
            foreach (var m in t.Markers)
            {
                if (m.Kind == HikeMarker.Npc && HikeLegend.NpcId(m.Char) == 7) kip = m.Tile;
                else if (m.Kind == HikeMarker.RaceFinish) flag = m.Tile;
            }
            int column = kip.X;
            for (int d = 0; d < 16; d++)
            {
                if (t.TileAt(kip.X - d, kip.Y) == HikeTile.Updraft) { column = kip.X - d - 1; break; }
                if (t.TileAt(kip.X + d, kip.Y) == HikeTile.Updraft) { column = kip.X + d + 1; break; }
            }
            int top = kip.Y;
            while (top > 0 && t.TileAt(column, top - 1) == HikeTile.Updraft) top--;
            float cx = column + .5f;
            return new[]
            {
                new Vector2(kip.X + .5f, kip.Y + 1), new Vector2(cx, kip.Y + 1), new Vector2(cx, top - 1),
                new Vector2(flag.X + .5f, top - 1), new Vector2(flag.X + .5f, flag.Y + 1),
            };
        }

        private void Bramble(int tx, int ty)
        {
            float x = tx * HikeTerrain.TileSize, y = (ty + 1) * HikeTerrain.TileSize;
            for (int i = 0; i < 5; i++)
                _s.Tri(new Vector2(x + 3 + i * 6.5f, y), 7f, 14f + (i % 2) * 6f, new Color(60, 90, 50), (i - 2) * .2f);
            for (int i = 0; i < 3; i++) _s.Circ(new Vector2(x + 7 + i * 9f, y - 8 - (i % 2) * 5f), 1.8f, new Color(200, 50, 60));
        }

        private void DrawHuts(HikeGame game)
        {
            foreach (var spot in game.Terrain.Markers)
            {
                if (spot.Kind != HikeMarker.Npc) continue;
                var f = spot.Foot;
                switch (spot.Char)
                {
                    case '1': HikeActorPainter.Hut(_s, f + new Vector2(28, 0), 30, 24, new Color(150, 110, 76), new Color(84, 120, 70)); break;
                    case '2':
                        _s.Rect(f.X - 22, f.Y - 30, 3, 30, new Color(110, 76, 46)); _s.Rect(f.X + 19, f.Y - 30, 3, 30, new Color(110, 76, 46));
                        for (int i = 0; i < 6; i++) _s.Rect(f.X - 24 + i * 8, f.Y - 34, 8, 7, i % 2 == 0 ? new Color(220, 80, 70) : new Color(244, 236, 220));
                        _s.Rect(f.X - 20, f.Y - 10, 40, 10, new Color(160, 116, 74));
                        break;
                    case '3': HikeActorPainter.Hut(_s, f + new Vector2(-30, 0), 34, 26, new Color(200, 170, 130), new Color(170, 80, 60)); break;
                    case '5': HikeActorPainter.Hut(_s, f + new Vector2(-34, 32), 30, 26, new Color(140, 110, 84), new Color(80, 130, 80)); break;
                    case '6':
                        _s.Rect(f.X - 30, f.Y - 8, 12, 8, new Color(110, 80, 60));
                        _s.Circ(f + new Vector2(-24, -10), 3f, new Color(110, 110, 120));
                        break;
                    case '4': _s.Rect(f.X + 10, f.Y - 6, 8, 6, new Color(120, 90, 70)); break;
                    case '9':
                        // Mail hut with a red post box.
                        HikeActorPainter.Hut(_s, f + new Vector2(-30, 0), 28, 22, new Color(170, 150, 120), new Color(70, 90, 140));
                        _s.Rect(f.X + 14, f.Y - 16, 7, 9, new Color(200, 60, 50)); _s.Rect(f.X + 16.5f, f.Y - 7, 2, 7, new Color(90, 70, 50));
                        break;
                    case 'a':
                        // The bell post (empty until the bell is back).
                        _s.Rect(f.X + 18, f.Y - 40, 3, 40, new Color(110, 80, 56)); _s.Rect(f.X + 8, f.Y - 40, 22, 3, new Color(110, 80, 56));
                        if (game.Progress.Has(HikeFlags.BellDelivered))
                        {
                            float sw = MathF.Sin(game.Time * 2f) * 2f;
                            _s.Ellipse(new Vector2(f.X + 12 + sw, f.Y - 31), 4.5f, 5f, new Color(214, 170, 60));
                        }
                        break;
                    case 'b':
                        // Two hives.
                        for (int i = 0; i < 2; i++)
                        {
                            float hx = f.X - 34 + i * 16;
                            _s.Rect(hx, f.Y - 4, 12, 4, new Color(110, 80, 56));
                            for (int k = 0; k < 3; k++) _s.Rect(hx - 1 + k, f.Y - 8 - k * 4, 14 - k * 2, 4, k % 2 == 0 ? new Color(236, 200, 110) : new Color(214, 176, 90));
                        }
                        break;
                }
            }
        }

        /// <summary>Stars, and the sun or moon on an arc across the sky by the time of day.</summary>
        private void DrawSkyLights(float tod, float stars)
        {
            if (stars > .01f)
                for (int i = 0; i < 70; i++)
                {
                    uint h = (uint)(i * 2654435761u);
                    float x = h % 1280, y = (h >> 11) % 420;
                    float twinkle = .6f + .4f * MathF.Sin(tod * 900f + i);
                    _s.Rect(x, y, i % 7 == 0 ? 2f : 1f, i % 7 == 0 ? 2f : 1f, new Color(230, 236, 255) * (stars * twinkle));
                }
            // Sun from .25 to .75, moon from .75 to .25; both rise on the left and set on the right.
            bool sun = tod >= .25f && tod < .75f;
            float k = sun ? (tod - .25f) / .5f : ((tod + .25f) % 1f) / .5f;
            var at = new Vector2(120f + k * 1040f, 330f - MathF.Sin(k * MathF.PI) * 250f);
            if (sun)
            {
                var warm = Color.Lerp(new Color(255, 200, 150), new Color(255, 246, 220), MathF.Sin(k * MathF.PI));
                _s.Circ(at, 46f, warm * .28f);
                _s.Circ(at, 30f, warm);
            }
            else
            {
                _s.Circ(at, 34f, new Color(200, 214, 255) * .18f);
                _s.Circ(at, 20f, new Color(226, 232, 246));
                _s.Circ(at + new Vector2(7f, -4f), 17f, new Color(30, 36, 70) * .5f);
            }
        }

        private void DrawSkyline(HikeGame game)
        {
            if (_skyline == null) return;
            // Softened copies of the island's own skyline at two depths: the three peaks you can climb (OLD WATCH, the
            // SUMMIT, GALE RIDGE) read from anywhere on the island, and they move like real distant hills.
            // The horizon sinks as you climb (you see more sky from the peaks).
            float altitude = 1f - Math.Clamp(game.Camera.Y / (game.Terrain.Height * .85f), 0f, 1f);
            float baseY = 470f + altitude * 150f;
            Layer(1.15f, 190f, .03f, baseY - 10f, _profile.Haze(new Color(170, 198, 226), .9f));
            // Far sea, from the horizon down.
            _s.Rect(0, baseY, 1280, 720 - baseY, _profile.Haze(new Color(118, 168, 212), .7f));
            _s.Rect(0, baseY, 1280, 2, new Color(210, 234, 248));
            Layer(1.9f, 300f, .07f, baseY + 40f, _profile.Haze(new Color(142, 176, 206), .55f));

            // A copy of the island <widthScreens> screens wide whose tallest peak is <peak> px, drifting at <parallax>.
            void Layer(float widthScreens, float peak, float parallax, float y0, Color color)
            {
                float hscale = widthScreens * 1280f / game.Terrain.Width;
                float vscale = peak / Math.Max(1f, _skylineMax);
                float offset = 640f - (game.Camera.X - game.Terrain.Width * .5f) * parallax - game.Terrain.Width * hscale * .5f;
                for (int sx = 0; sx < 1280; sx += 3)
                {
                    float wx = (sx - offset) / hscale / HikeTerrain.TileSize - .5f;
                    if (wx < -2f || wx > _skyline.Length + 1f) continue;
                    float h = SkylineAt(wx) * vscale;
                    if (h <= 0f) continue;
                    _s.Rect(sx, y0 - h, 3, h + 2f, color);
                    // Snow caps on the tall ones.
                    float snow = h - _skylineSnow * vscale;
                    if (snow > 0f) _s.Rect(sx, y0 - h, 3, Math.Min(snow, peak * .12f), Color.Lerp(color, Color.White, .45f));
                }
            }
        }

        /// <summary>Skyline height at a fractional tile column, eased between columns and softened by its neighbors.</summary>
        private float SkylineAt(float x)
        {
            float Sample(int i) => i < 0 || i >= _skyline.Length ? 0f : _skyline[i];
            int i0 = (int)MathF.Floor(x);
            float f = x - i0;
            f = f * f * (3f - 2f * f);
            float a = (Sample(i0 - 1) + 2f * Sample(i0) + Sample(i0 + 1)) * .25f;
            float b = (Sample(i0) + 2f * Sample(i0 + 1) + Sample(i0 + 2)) * .25f;
            return MathHelper.Lerp(a, b, f);
        }

        private void DrawClouds(HikeGame game)
        {
            for (int i = 0; i < 7; i++)
            {
                float x = ((i * 293f + game.Time * (6f + i)) - game.Camera.X * .08f) % 1700f;
                if (x < 0) x += 1700f;
                x -= 200f;
                float y = 60f + (i * 97) % 260 - game.Camera.Y * .03f;
                var c = _profile.Haze(new Color(250, 252, 255, 200), .4f);
                _s.Ellipse(new Vector2(x, y), 46f, 14f, c);
                _s.Ellipse(new Vector2(x + 26f, y - 8f), 26f, 14f, c);
                _s.Ellipse(new Vector2(x - 24f, y - 4f), 22f, 11f, c);
            }
        }

        // ------------------------------------------------------------------ baking

        private void Build(HikeTerrain t)
        {
            if (_chunks != null) foreach (var c in _chunks) c?.Dispose();
            _builtFor = t;
            int cw = (t.Width + HikeTerrain.ChunkSize - 1) / HikeTerrain.ChunkSize, ch = (t.Height + HikeTerrain.ChunkSize - 1) / HikeTerrain.ChunkSize;
            _chunks = new Texture2D[cw, ch];
            _chunkUsed = new int[cw, ch];
            t.DirtyChunks.Clear();
            _regionOfTile = new int[t.TilesWide * t.TilesHigh];
            for (int ty = 0; ty < t.TilesHigh; ty++)
                for (int tx = 0; tx < t.TilesWide; tx++)
                    _regionOfTile[ty * t.TilesWide + tx] = Array.IndexOf(HikeContent.Regions, HikeContent.RegionAt(tx, ty));

            // Skyline heights above sea level for the background layers.
            int sea = t.TilesHigh;
            for (int ty = 0; ty < t.TilesHigh; ty++) if (t.TileAt(0, ty) == HikeTile.Water) { sea = ty; break; }
            _skyline = new float[t.TilesWide];
            for (int tx = 0; tx < t.TilesWide; tx++)
            {
                int ty = 0;
                while (ty < t.TilesHigh && !HikeLegend.IsSolidTile(t.TileAt(tx, ty))) ty++;
                _skyline[tx] = Math.Max(0, sea - ty) * HikeTerrain.TileSize;
            }
            _skylineSnow = (sea - 40) * HikeTerrain.TileSize;
            _skylineMax = 0f;
            foreach (var h in _skyline) _skylineMax = Math.Max(_skylineMax, h);

            // Trees on open, flat ground.
            _trees.Clear();
            for (int tx = 1; tx < t.TilesWide - 1; tx++)
                for (int ty = 1; ty < t.TilesHigh; ty++)
                {
                    if (t.TileAt(tx, ty) != HikeTile.Rock || HikeLegend.IsSolidTile(t.TileAt(tx, ty - 1)) || t.TileAt(tx, ty - 1) != HikeTile.Air) continue;
                    if (t.IsCovered(tx, ty - 1)) continue;
                    if (HikeLegend.IsSolidTile(t.TileAt(tx - 1, ty - 1)) || HikeLegend.IsSolidTile(t.TileAt(tx + 1, ty - 1))) continue;
                    int hash = (tx * 7919 + ty * 104729) & 1023;
                    var region = HikeContent.RegionAt(tx, ty);
                    if (region.Trees < 0) continue;
                    if (hash % 3 != 0) continue;
                    // Trees 3 = mixed forest (round and pine).
                    int kind = region.Trees == 3 ? (hash % 2 == 0 ? 0 : 2) : region.Trees;
                    var leaves = region.Leaves;
                    float size = .8f + (hash % 5) * .12f;
                    _trees.Add((new Vector2(tx * HikeTerrain.TileSize + 8 + hash % 16, ty * HikeTerrain.TileSize), kind, size, leaves));
                    break;
                }
        }

        /// <summary>Re-bakes changed chunks that are baked; drops chunks not drawn for a while (the island is big).</summary>
        private void RefreshChunks(HikeTerrain t, HikeGame game)
        {
            foreach (var chunk in t.DirtyChunks)
            {
                if (chunk.X < 0 || chunk.Y < 0 || chunk.X >= _chunks.GetLength(0) || chunk.Y >= _chunks.GetLength(1)) continue;
                if (_chunks[chunk.X, chunk.Y] != null) BakeChunk(t, chunk.X, chunk.Y);
            }
            t.DirtyChunks.Clear();
            if (_frame % 60 != 0) return;
            for (int cy = 0; cy < _chunks.GetLength(1); cy++)
                for (int cx = 0; cx < _chunks.GetLength(0); cx++)
                    if (_chunks[cx, cy] != null && _frame - _chunkUsed[cx, cy] > ChunkKeepFrames)
                    {
                        _chunks[cx, cy].Dispose();
                        _chunks[cx, cy] = null;
                    }
        }

        private void BakeChunk(HikeTerrain t, int cx, int cy)
        {
            var data = HikeTerrainPainter.Bake(t, _regionOfTile, cx, cy, _detail);
            _chunks[cx, cy] ??= new Texture2D(_device, HikeTerrain.ChunkSize, HikeTerrain.ChunkSize);
            _chunks[cx, cy].SetData(data);
        }

        /// <summary>Frames a chunk stays baked after it was last drawn.</summary>
        private const int ChunkKeepFrames = 600;

        private static bool Solid(byte[] px, int w, int h, int x, int y) => x < 0 || x >= w || y >= h || (y >= 0 && (px[y * w + x] & HikeTerrain.Solid) != 0);

        public void Dispose()
        {
            if (_chunks != null) foreach (var c in _chunks) c?.Dispose();
            _post.Dispose();
            _s.Dispose();
            _batch.Dispose();
        }
    }
}
