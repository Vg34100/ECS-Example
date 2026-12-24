using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.GardenCrew.Components;
using ECS_Base.Mechanics.GardenCrew.Data;
using ECS_Base.Mechanics.GardenCrew.Systems;
using ECS_Base.Mechanics.Navigation.Data;
using ECS_Base.Mechanics.Playtest;
using ECS_Base.Mechanics.Rendering3D.Components;
using ECS_Base.Mechanics.Squad.Components;
using ECS_Base.Mechanics.Squad.Data;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.Terrain3D.Data;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace ECS_Base.Mechanics.GardenCrew.Playtest
{
    /// <summary>
    /// Footage bot for GARDEN CREW (tools\playtest.cmd ... pikmin). It plays like a person: walks the keeper (keys, on
    /// routes from the ground navigation), aims the mouse at a job, swaps to the right helper type and throws, pulls
    /// cocoons it walks past, whistles stragglers back. The bot name picks the jobs it wants:
    /// default/tour (title, tutorial, food), lawn (twigs, bridge), rockery (golems: cracks and plates), shed
    /// (fairies: lanterns), boss / fight (creatures), dusk (head home and whistle), win (dial pieces), menus (shell screens),
    /// walk (a walk across the open garden on <see cref="WalkRoute"/>: bridge, hill, pond, rockery terraces, shed ramp;
    /// swings the camera behind now and then), vista (stand still, camera turns slowly: stills of the terrain),
    /// camera (stand still and show the camera: zoom stops, turning, behind, lock-on), map (opens the map screen),
    /// follow (the walk without ever pressing C: shows the camera swinging behind by itself), still / lineup (stand still:
    /// look comparisons with lookcycle:N, the model lineup with the lineup key).
    /// Footage only, not balance.
    /// </summary>
    public sealed class GardenPlaytestBot : IPlaytestBot
    {
        private readonly string _mode;
        private readonly GardenSession _session;
        private float _throwTimer, _swapTimer, _whistleTimer, _pullTimer, _menuTimer, _confirmTimer;
        private int _menuStep;
        private string _lastLog = string.Empty;
        private int _lastTrace = -1;
        private Vector3 _whistleAt;
        private int _routeIndex;
        private float _recenterTimer, _cameraStep;
        private float _bestDist = float.MaxValue, _stuckTimer;

        /// <summary>The garden walk (meters, X east / Z south): camp, bridge, hill top, pond, rockery ramps and terraces, shed.</summary>
        public static readonly Vector2[] WalkRoute =
        {
            new Vector2(0f, 12f), new Vector2(0f, 24f), new Vector2(0f, 36f), new Vector2(-12f, 45f), new Vector2(-24f, 51f), new Vector2(-34f, 57f),
            new Vector2(-24f, 52f), new Vector2(-8f, 44f), new Vector2(12f, 44f), new Vector2(26f, 48f), new Vector2(14f, 40f), new Vector2(2f, 36f),
            new Vector2(0f, 24f), new Vector2(10f, 16f), new Vector2(20f, 14f), new Vector2(26f, 12f), new Vector2(25f, -8f), new Vector2(25f, -14f),
            new Vector2(33f, -14f), new Vector2(38f, -4f), new Vector2(41f, 6f), new Vector2(49f, 6f), new Vector2(54f, -12f), new Vector2(57f, -24f),
            new Vector2(65f, -24f), new Vector2(72f, -14f), new Vector2(65f, -24f), new Vector2(57f, -24f), new Vector2(49f, 6f), new Vector2(41f, 6f),
            new Vector2(33f, -14f), new Vector2(25f, -14f), new Vector2(14f, -16f), new Vector2(0f, -18f), new Vector2(0f, -30f), new Vector2(0f, -38f),
        };

        public GardenPlaytestBot(string name, GardenSession session)
        {
            _mode = string.IsNullOrWhiteSpace(name) ? "default" : name.ToLowerInvariant();
            _session = session;
        }

        private enum JobKind { None, Loot, Site, Creature, Cocoon, Home }

        private struct Job
        {
            public JobKind Kind;
            public Entity Target;
            public Vector3 Position;
            public int HelperKind; // -1 any
            public string Label;
        }

        public void Step(World world, float time, float deltaTime, BotInput input)
        {
            input.ReleaseAll();
            _throwTimer -= deltaTime; _swapTimer -= deltaTime; _whistleTimer -= deltaTime; _pullTimer -= deltaTime; _menuTimer -= deltaTime; _confirmTimer -= deltaTime;
            var screen = GardenFlow.Screen(world);
            switch (screen)
            {
                case GardenScreen.Title:
                    if (_mode == "menus") { Menus(input, screen); return; }
                    if (time > 2.5f && _confirmTimer <= 0f) { input.Tap(Keys.Enter); _confirmTimer = 2f; }
                    return;
                case GardenScreen.DaySummary:
                case GardenScreen.Win:
                    if (_confirmTimer <= 0f && FlowTime(world) > 4f) { input.Tap(Keys.Enter); _confirmTimer = 2f; }
                    return;
                case GardenScreen.NestPanel:
                    if (_mode == "nest") { NestPanelScript(input, time); return; }
                    if (_confirmTimer <= 0f) { input.Tap(Keys.Escape); _confirmTimer = 1f; }
                    return;
                case GardenScreen.Paused:
                case GardenScreen.Settings:
                case GardenScreen.Controls:
                    if (_mode == "menus") Menus(input, screen);
                    else if (_confirmTimer <= 0f) { input.Tap(Keys.Escape); _confirmTimer = 1f; }
                    return;
            }
            if (_mode == "menus") { Menus(input, screen); }
            if (_mode == "still" || _mode == "lineup") return; // stand still: look comparisons, the model lineup
            Play(world, time, input);
        }

        private static float FlowTime(World world)
        {
            foreach (var e in world.Query<GardenFlowComponent>()) return world.GetComponent<GardenFlowComponent>(e).ScreenTime;
            return 0f;
        }

        // ------------------------------------------------------------------ menus

        private void Menus(BotInput input, GardenScreen screen)
        {
            if (_menuTimer > 0f) return;
            _menuTimer = .7f;
            // A short tour: title > settings (move, change a slider) > controls > back > back > new game > pause > resume.
            var script = new (GardenScreen Screen, Keys Key)[]
            {
                (GardenScreen.Title, Keys.Down), (GardenScreen.Title, Keys.Enter),                    // SETTINGS
                (GardenScreen.Settings, Keys.Left), (GardenScreen.Settings, Keys.Left), (GardenScreen.Settings, Keys.Right),
                (GardenScreen.Settings, Keys.Down), (GardenScreen.Settings, Keys.Down), (GardenScreen.Settings, Keys.Down), (GardenScreen.Settings, Keys.Enter), // CONTROLS
                (GardenScreen.Controls, Keys.Down), (GardenScreen.Controls, Keys.Down), (GardenScreen.Controls, Keys.Escape),
                (GardenScreen.Settings, Keys.Escape),
                (GardenScreen.Title, Keys.Up), (GardenScreen.Title, Keys.Enter),                       // NEW GAME
                (GardenScreen.Playing, Keys.Escape), (GardenScreen.Paused, Keys.Down), (GardenScreen.Paused, Keys.Up), (GardenScreen.Paused, Keys.Enter),
            };
            while (_menuStep < script.Length && script[_menuStep].Screen != screen && _menuStep < script.Length - 1 && script[_menuStep + 1].Screen == screen) _menuStep++;
            if (_menuStep >= script.Length || script[_menuStep].Screen != screen) return;
            input.Tap(script[_menuStep].Key);
            _menuStep++;
        }

        // ------------------------------------------------------------------ play

        private void Play(World world, float time, BotInput input)
        {
            var keeper = world.Query<KeeperComponent>().FirstOrDefault();
            if (keeper == null) return;
            var kp = world.GetComponent<Transform3DComponent>(keeper).Position;
            var leader = world.GetComponent<SquadLeaderComponent>(keeper);
            if (time < 1.2f) { Aim(world, input, kp + new Vector3(0f, 0f, -3f)); return; }
            if (_mode == "vista")
            {
                // A slow pan: the turn key held one frame in five.
                input.Hold(GardenControls.Map, GardenControls.TurnRight, ((int)(time * 60f)) % 5 == 0);
                Aim(world, input, kp + SquadRules.Forward(GardenInputSystem.CameraYaw(world)) * 3f);
                return;
            }
            if (_mode == "camera") { CameraTour(world, time, input, kp); return; }
            if (_mode == "lab") { LabTour(world, time, input, kp, leader); return; }
            if (_mode == "aim") { AimTour(world, time, input, kp, leader); return; }
            if (_mode == "nest") { NestTour(world, time, input, kp); return; }
            if (_mode == "fairy") { FairyTour(world, time, input, kp, leader, keeper.Id); return; }
            if (_mode == "hose") { HoseTour(world, time, input, kp, leader); return; }
            if (_mode == "map")
            {
                if (time > 2f && time < 2.2f && GardenFlow.Screen(world) == GardenScreen.Playing) input.Tap(Keys.M);
                return;
            }
            if (_mode == "walk" || _mode == "follow") { WalkTour(world, input, kp, 1f / 60f); return; }

            // Pull cocoons in reach (any mode: a bigger crew makes better footage).
            var cocoon = GardenInputSystem.NearestCocoon(world, kp);
            if (cocoon != null && _pullTimer <= 0f) { input.Tap(Keys.F); _pullTimer = .25f; }

            var job = PickJob(world, kp, leader, keeper.Id);
            Log(job.Label + (job.Target != null ? $" #{job.Target.Id} at {job.Position.X:0.0},{job.Position.Z:0.0}" : ""));
            if (job.Kind == JobKind.None) { Aim(world, input, kp + new Vector3(0f, 0f, -3f)); return; }

            int followersOfKind = CountFollowers(world, keeper.Id, job.HelperKind);
            int idleNear = CountIdleNear(world, kp, 9f);
            bool needCrew = leader.FollowerCount == 0 || (job.HelperKind >= 0 && followersOfKind == 0);

            // Whistle stragglers back when the squad is short and helpers stand idle (aimed at them, so carriers keep working).
            if (job.Kind == JobKind.Home || _whistleTimer > 0f || (needCrew && idleNear > 0))
            {
                if (_whistleTimer <= 0f) { _whistleTimer = job.Kind == JobKind.Home ? 1.2f : .55f; _whistleAt = IdleCentroid(world, kp, 9f) ?? kp; }
                Aim(world, input, job.Kind == JobKind.Home ? kp : _whistleAt);
                input.Hold(GardenControls.Map, GardenControls.Whistle, true);
                if (job.Kind == JobKind.Home) Walk(world, input, kp, job.Position, 1.5f);
                return;
            }

            if (job.Kind == JobKind.Cocoon) { Walk(world, input, kp, job.Position, .6f); Aim(world, input, job.Position); return; }

            float reach = MathF.Min(GardenRules.ThrowRange * .75f, 6.5f);
            float d = SquadRules.DistanceXZ(kp, job.Position);
            // Sight to the near face of the job (walls and gates sit inside their own blockers).
            var toKeeper = new Vector3(kp.X - job.Position.X, 0f, kp.Z - job.Position.Z);
            var face = toKeeper.LengthSquared() > .01f ? job.Position + Vector3.Normalize(toKeeper) * 1.6f : job.Position;
            bool sight = GroundNavigation.For(world).HasLineOfSight(kp, face);
            if (d > reach || !sight) Walk(world, input, kp, sight ? job.Position : face, sight ? reach * .8f : .5f);
            Aim(world, input, job.Position);

            if (job.HelperKind >= 0 && leader.SelectedKind != job.HelperKind && followersOfKind > 0 && _swapTimer <= 0f)
            {
                input.Tap(Keys.R);
                _swapTimer = .25f;
                return;
            }
            if (d <= reach + 1.5f && sight && leader.FollowerCount > 0 && _throwTimer <= 0f &&
                (job.HelperKind < 0 || leader.SelectedKind == job.HelperKind))
            {
                input.Tap(Keys.Space);
                _throwTimer = job.Kind == JobKind.Creature ? .16f : .22f;
            }
        }

        private void WalkTour(World world, BotInput input, Vector3 kp, float dt)
        {
            var cocoon = GardenInputSystem.NearestCocoon(world, kp);
            if (cocoon != null && _pullTimer <= 0f) { input.Tap(Keys.F); _pullTimer = .25f; }
            if (_routeIndex >= WalkRoute.Length) { Aim(world, input, kp + new Vector3(0f, 0f, -3f)); return; }
            var goal = new Vector3(WalkRoute[_routeIndex].X, kp.Y, WalkRoute[_routeIndex].Y);
            float dist = SquadRules.DistanceXZ(kp, goal);
            // Stuck (8-way keys against a rail or post): give up on this point after 2.5 s without progress.
            if (dist < _bestDist - .4f) { _bestDist = dist; _stuckTimer = 0f; }
            else _stuckTimer += dt;
            if (dist < 1.6f || _stuckTimer > 2.5f)
            {
                if (dist >= 1.6f) Log($"walk point {_routeIndex} skipped (stuck at {kp.X:0.0},{kp.Z:0.0})");
                _routeIndex++;
                _bestDist = float.MaxValue; _stuckTimer = 0f;
                Log($"walk point {_routeIndex}/{WalkRoute.Length} at {kp.X:0.0},{kp.Y:0.0},{kp.Z:0.0}");
                return;
            }
            Walk(world, input, kp, goal, 1f);
            Aim(world, input, goal);
            // Bring the camera round behind the keeper every few seconds (shows the recenter and keeps the view ahead).
            _recenterTimer -= dt;
            // "follow" never presses C: the camera swings behind on its own (rig auto-follow).
            if (_recenterTimer <= 0f && _mode != "follow") { input.Tap(Keys.C); _recenterTimer = 3.5f; }
            // Whistle now and then so the crew keeps up.
            if (_whistleTimer <= 0f) { _whistleTimer = 6f; }
            if (_whistleTimer > 5.4f) { Aim(world, input, kp); input.Hold(GardenControls.Map, GardenControls.Whistle, true); }
        }

        /// <summary>
        /// The helper lab: stands still, then for each helper type in turn swaps to it, aims at its job (the pointer on the
        /// target's body, so the aim assist snaps) and throws two. 5 s per type, carrier bug to leaf scout.
        /// </summary>
        private void LabTour(World world, float time, BotInput input, Vector3 kp, SquadLeaderComponent leader)
        {
            float t = time - 2.5f;
            if (t < 0f || GardenLab.Jobs.Count == 0) { Aim(world, input, kp + SquadRules.Forward(GardenInputSystem.CameraYaw(world)) * 4f); return; }
            int step = (int)(t / 5f);
            if (step >= GardenLab.Jobs.Count) { Aim(world, input, kp + SquadRules.Forward(GardenInputSystem.CameraYaw(world)) * 6f); return; }
            var (kind, id) = GardenLab.Jobs[step];
            if (!world.TryGetEntity(id, out var target) || !world.TryGetComponent<Transform3DComponent>(target, out var tt)) return;
            Aim(world, input, tt.Position + new Vector3(0f, .3f, 0f));
            Log($"lab: {kind} -> #{id} (aimed {leader.HasThrowTarget} {leader.ThrowTargetId})");
            if (leader.SelectedKind != (int)kind)
            {
                if (_swapTimer <= 0f) { input.Tap(Keys.R); _swapTimer = .2f; }
                return;
            }
            float inStep = t - step * 5f;
            if (inStep > .4f && inStep < 1.6f && _throwTimer <= 0f) { input.Tap(Keys.Space); _throwTimer = .45f; }
        }

        /// <summary>
        /// The aim stage (lab:aim): lock on (T) and cycle through the four targets, throwing at each, the first one right
        /// in front of the keeper; then the lock goes off and a free throw at the mite lands on its body.
        /// </summary>
        private void AimTour(World world, float time, BotInput input, Vector3 kp, SquadLeaderComponent leader)
        {
            float t = time - 1.5f;
            // The pointer rests between the targets (the lock is what aims, not the mouse).
            Aim(world, input, kp + SquadRules.Forward(GardenInputSystem.CameraYaw(world)) * 5f);
            if (t < 0f) return;
            float[] lockAt = { 0f, 3.6f, 7.2f, 10.8f, 14.4f };
            for (int i = 0; i < lockAt.Length; i++)
                if (t >= lockAt[i] && t < lockAt[i] + 1f / 60f + .001f) input.Tap(Keys.T);
            int step = 0;
            while (step + 1 < lockAt.Length && t >= lockAt[step + 1]) step++;
            float inStep = t - lockAt[step];
            if (step < 4 && inStep > .6f && inStep < 2.6f && _throwTimer <= 0f) { input.Tap(Keys.Space); _throwTimer = .4f; }
            if (step == 4 && GardenLab.Jobs.Count > 0 && world.TryGetEntity(GardenLab.Jobs[0].TargetId, out var mite))
            {
                // Lock off: point straight at the mite's body; the aim assist still finds it.
                Aim(world, input, world.GetComponent<Transform3DComponent>(mite).Position + new Vector3(0f, .3f, 0f));
                if (inStep > .8f && inStep < 2.4f && _throwTimer <= 0f) { input.Tap(Keys.Space); _throwTimer = .4f; }
            }
            Log($"aim step {step} locked {leader.HasThrowTarget} #{leader.ThrowTargetId}");
        }

        /// <summary>The nest: walk up, open it, call helpers out, close, throw a few, reopen and send the whole squad in.</summary>
        private void NestTour(World world, float time, BotInput input, Vector3 kp)
        {
            var nest = GardenRules.NestPosition;
            Aim(world, input, nest);
            if (!GardenNest.InReach(kp)) { Walk(world, input, kp, nest, GardenRules.NestReach * .6f); return; }
            if ((time > 2.5f && time < 2.6f) || (time > 15f && time < 15.1f)) input.Tap(Keys.F);
            if (time > 10f && time < 13f && _throwTimer <= 0f)
            {
                Aim(world, input, kp + SquadRules.Forward(GardenInputSystem.CameraYaw(world)) * 5f);
                input.Tap(Keys.Space); _throwTimer = .35f;
            }
        }

        /// <summary>Keys inside the nest panel (rows: carrier, golem, send squad in, close).</summary>
        private void NestPanelScript(BotInput input, float time)
        {
            if (_menuTimer > 0f) return;
            _menuTimer = .55f;
            Keys[] first = { Keys.Right, Keys.Right, Keys.Enter, Keys.Down, Keys.Right, Keys.Enter, Keys.Down, Keys.Down, Keys.Enter };
            Keys[] second = { Keys.Down, Keys.Down, Keys.Enter, Keys.Down, Keys.Enter };
            var script = time < 14f ? first : second;
            if (time >= 14f && _menuStep < first.Length + 100) { _menuStep = first.Length + 100; }
            int i = time < 14f ? _menuStep : _menuStep - (first.Length + 100);
            if (i < 0 || i >= script.Length) { input.Tap(Keys.Escape); return; }
            input.Tap(script[i]);
            _menuStep++;
        }

        /// <summary>Fairy loot: two carriers thrown at a glow spore leave it, then fairies lift it and the keeper walks home with them.</summary>
        private void FairyTour(World world, float time, BotInput input, Vector3 kp, SquadLeaderComponent leader, int keeperId)
        {
            Entity spore = null; float best = float.MaxValue;
            foreach (var e in world.Query<LootComponent>())
            {
                var shape = world.GetComponent<LootComponent>(e).Shape;
                if (shape != LootShape.Spore && shape != LootShape.Pollen) continue;
                if (world.GetComponent<CarryableComponent>(e).Carriers > 0 && time > 7f) continue;
                float d = SquadRules.DistanceXZ(world.GetComponent<Transform3DComponent>(e).Position, kp);
                if (d < best) { best = d; spore = e; }
            }
            int want = time < 4.5f ? (int)HelperKind.Carrier : (int)HelperKind.Fairy;
            if (time < 14f && spore != null)
            {
                Aim(world, input, world.GetComponent<Transform3DComponent>(spore).Position);
                if (leader.SelectedKind != want) { if (_swapTimer <= 0f) { input.Tap(Keys.R); _swapTimer = .3f; } return; }
                if (time > 1.8f && _throwTimer <= 0f && (time < 3.5f || time > 5f)) { input.Tap(Keys.Space); _throwTimer = time < 4.5f ? .7f : .4f; }
                return;
            }
            // Walk home a little behind the fairies.
            Walk(world, input, kp, GardenRules.NestPosition, 3f);
            Aim(world, input, GardenRules.NestPosition);
        }

        /// <summary>The sprinkler puzzle: golems onto the valve, then carriers take the nozzle to the hook; walk over the hose.</summary>
        private void HoseTour(World world, float time, BotInput input, Vector3 kp, SquadLeaderComponent leader)
        {
            var valve = GardenMap.SprinklerValve;
            var hose = TerrainGround.For(world)?.Deck(GardenMap.HoseDeck);
            Entity nozzle = null;
            foreach (var e in world.Query<LootComponent>())
                if (world.GetComponent<LootComponent>(e).Shape == LootShape.Nozzle) nozzle = e;
            if (time < 6f)
            {
                Aim(world, input, valve);
                if (leader.SelectedKind != (int)HelperKind.Golem) { if (_swapTimer <= 0f) { input.Tap(Keys.R); _swapTimer = .3f; } return; }
                if (time > 2f && _throwTimer <= 0f && time < 4.2f) { input.Tap(Keys.Space); _throwTimer = .5f; }
                return;
            }
            if (nozzle != null && time < 16f && world.GetComponent<CarryableComponent>(nozzle).Carriers < 4)
            {
                var np = world.GetComponent<Transform3DComponent>(nozzle).Position;
                Aim(world, input, np);
                if (SquadRules.DistanceXZ(kp, np) > 6f) { Walk(world, input, kp, np, 5.5f); return; }
                if (leader.SelectedKind != (int)HelperKind.Carrier) { if (_swapTimer <= 0f) { input.Tap(Keys.R); _swapTimer = .3f; } return; }
                if (_throwTimer <= 0f) { input.Tap(Keys.Space); _throwTimer = .35f; }
                return;
            }
            var goal = hose != null && hose.Enabled ? new Vector3(GardenMap.Island.X, 0f, GardenMap.Island.Y) : GardenMap.HoseHook + new Vector3(-2.5f, 0f, -1f);
            if (hose != null && hose.Enabled && kp.X < GardenMap.HoseMin.X) goal = new Vector3(GardenMap.HoseMin.X - .5f, 0f, (GardenMap.HoseMin.Y + GardenMap.HoseMax.Y) / 2f);
            if (hose != null && hose.Enabled && kp.X >= GardenMap.HoseMin.X - 1f) goal = new Vector3(GardenMap.Island.X, 0f, (GardenMap.HoseMin.Y + GardenMap.HoseMax.Y) / 2f);
            Walk(world, input, kp, goal, 1f);
            Aim(world, input, goal);
        }

        /// <summary>Stand still and show the camera: turn, zoom stops, swing behind, lock on to the nearest creature.</summary>
        private void CameraTour(World world, float time, BotInput input, Vector3 kp)
        {
            Aim(world, input, kp + new Vector3(2f, 0f, -3f));
            float t = time - 1.2f;
            if (t < 4f) { input.Hold(GardenControls.Map, GardenControls.TurnRight, true); return; }
            int step = (int)((t - 4f) / 2.5f);
            if (step == (int)_cameraStep) return;
            _cameraStep = step;
            switch (step % 6)
            {
                case 0: case 1: case 2: input.Tap(Keys.Z); Log("camera zoom"); break;
                case 3: input.Tap(Keys.C); Log("camera behind"); break;
                case 4: input.Tap(Keys.T); Log("camera lock on"); break;
                case 5: input.Tap(Keys.T); Log("camera lock off"); break;
            }
        }

        private void Log(string label)
        {
            if (label == _lastLog) return;
            _lastLog = label;
            Console.WriteLine($"[garden-bot] {_mode}: {label}");
        }

        private static void Aim(World world, BotInput input, Vector3 at)
        {
            if (GardenInputSystem.TryProject(world, at, out var screen))
                input.MousePosition = Vector2.Clamp(screen, new Vector2(8f, 8f), new Vector2(1272f, 712f));
        }

        private static bool Trace = Environment.GetEnvironmentVariable("GARDEN_WALK_TRACE") != null;

        private static void Walk(World world, BotInput input, Vector3 from, Vector3 to, float stopAt)
        {
            if (SquadRules.DistanceXZ(from, to) <= stopAt) return;
            var nav = GroundNavigation.For(world);
            var dir = nav.SteerToward(new Vector3(from.X, 0f, from.Z), new Vector3(to.X, 0f, to.Z), Vector3.Zero, .45f);
            dir.Y = 0f;
            if (dir.LengthSquared() < .01f) dir = new Vector3(to.X - from.X, 0f, to.Z - from.Z);
            if (dir.LengthSquared() < .0001f) return;
            dir.Normalize();
            // World direction -> stick space (x right, y forward) relative to the camera.
            float yaw = GardenInputSystem.CameraYaw(world);
            var local = Vector3.Transform(dir, Matrix.CreateRotationY(-yaw));
            float x = local.X, y = -local.Z;
            if (Trace) Console.WriteLine($"[garden-walk] from {from.X:0.0},{from.Z:0.0} to {to.X:0.0},{to.Z:0.0} dir {dir.X:0.00},{dir.Z:0.00} yaw {yaw:0.00} in {x:0.00},{y:0.00}");
            const float t = .38f;
            input.Hold(GardenControls.Map, GardenControls.MoveRight, x > t);
            input.Hold(GardenControls.Map, GardenControls.MoveLeft, x < -t);
            input.Hold(GardenControls.Map, GardenControls.MoveUp, y > t);
            input.Hold(GardenControls.Map, GardenControls.MoveDown, y < -t);
        }

        private static int CountFollowers(World world, int leaderId, int kind)
        {
            int n = 0;
            foreach (var e in world.Query<SquadMemberComponent>())
            {
                var m = world.GetComponent<SquadMemberComponent>(e);
                if (m.LeaderId == leaderId && m.State == SquadState.Following && (kind < 0 || m.Kind == kind)) n++;
            }
            return n;
        }

        private static Vector3? IdleCentroid(World world, Vector3 at, float radius)
        {
            Vector3 sum = Vector3.Zero; int n = 0;
            foreach (var e in world.Query<SquadMemberComponent>())
            {
                if (world.GetComponent<SquadMemberComponent>(e).State != SquadState.Idle) continue;
                var p = world.GetComponent<Transform3DComponent>(e).Position;
                if (SquadRules.DistanceXZ(p, at) > radius) continue;
                sum += p; n++;
            }
            return n == 0 ? null : sum / n;
        }

        private static int CountIdleNear(World world, Vector3 at, float radius)
        {
            int n = 0;
            foreach (var e in world.Query<SquadMemberComponent>())
            {
                var m = world.GetComponent<SquadMemberComponent>(e);
                if (m.State != SquadState.Idle) continue;
                if (SquadRules.DistanceXZ(world.GetComponent<Transform3DComponent>(e).Position, at) <= radius) n++;
            }
            return n;
        }

        // ------------------------------------------------------------------ jobs

        private Job PickJob(World world, Vector3 kp, SquadLeaderComponent leader, int keeperId)
        {
            if (DayClockSystemTryDusk(world) && _mode != "boss" && _mode != "fight")
                return new Job { Kind = JobKind.Home, Position = GardenRules.CampCenter, HelperKind = -1, Label = "dusk: home" };

            var candidates = new List<(Job Job, float Score)>();
            if (ECS_Base.Mechanics.Tutorial.Systems.TutorialSequenceSystem.CurrentStepId(world) == "whistle" && _whistleTimer <= 0f)
            { _whistleTimer = .8f; _whistleAt = kp; } // the tutorial asks for a whistle
            bool wantCocoons = leader.FollowerCount < 12;
            foreach (var e in world.Query<CocoonComponent>())
            {
                var c = world.GetComponent<CocoonComponent>(e);
                if (c.Wild && !_session.Progress.IsUnlocked(c.Kind) && _mode != "rockery" && _mode != "shed") continue;
                var p = world.GetComponent<Transform3DComponent>(e).Position;
                float d = SquadRules.DistanceXZ(kp, p);
                if (d > 22f || (!wantCocoons && d > 4f)) continue;
                if (d > 3f && !GroundNavigation.For(world).HasLineOfSight(kp, p) && d > 12f) continue;
                candidates.Add((new Job { Kind = JobKind.Cocoon, Target = e, Position = p, HelperKind = -1, Label = "pull cocoons" }, d * .5f - 4f));
            }

            foreach (var e in world.Query<CarryableComponent>())
            {
                var c = world.GetComponent<CarryableComponent>(e);
                if (c.Moving || c.Carriers >= c.MaxCarriers || c.Stalled) continue;
                var p = world.GetComponent<Transform3DComponent>(e).Position;
                float d = SquadRules.DistanceXZ(kp, p);
                bool treasure = world.HasComponent<TreasureComponent>(e);
                bool twig = world.TryGetComponent<LootComponent>(e, out var loot) && loot.Shape == LootShape.Twig;
                float bias = _mode switch
                {
                    "lawn" => twig ? -30f : 0f,
                    "win" => treasure ? -40f : 10f,
                    "boss" => treasure ? (_session.Progress.Has(GardenFlag.BossDefeated) ? -60f : 15f) : 25f,
                    "fight" => 25f,
                    _ => treasure ? -6f : 0f,
                };
                if (twig && _session.Progress.Has(GardenFlag.BridgeBuilt)) continue;
                candidates.Add((new Job { Kind = JobKind.Loot, Target = e, Position = p, HelperKind = c.Weight >= 4 && _session.Progress.IsUnlocked(HelperKind.Golem) ? (int)HelperKind.Golem : (int)HelperKind.Carrier, Label = treasure ? "carry treasure" : twig ? "carry twig" : "carry food" }, d + bias));
            }

            foreach (var e in world.Query<WorkSiteComponent>())
            {
                var s = world.GetComponent<WorkSiteComponent>(e);
                if (s.Done || s.Workers >= s.MaxWorkers || s.Type == WorkSiteType.Build) continue;
                int kind = s.Type switch
                {
                    WorkSiteType.Break => (int)HelperKind.Golem,
                    WorkSiteType.Light => (int)HelperKind.Fairy,
                    _ => s.Pressing >= s.PressNeeded ? -2 : (_session.Progress.IsUnlocked(HelperKind.Golem) ? (int)HelperKind.Golem : (int)HelperKind.Carrier),
                };
                if (kind == -2 || !_session.Progress.IsUnlocked((HelperKind)kind)) continue;
                var p = world.GetComponent<Transform3DComponent>(e).Position;
                float d = SquadRules.DistanceXZ(kp, p);
                float bias = _mode switch
                {
                    "rockery" => s.Type != WorkSiteType.Light ? -30f : 0f,
                    "shed" => s.Type == WorkSiteType.Light ? -30f : -5f,
                    "boss" or "fight" => 25f,
                    _ => 5f,
                };
                candidates.Add((new Job { Kind = JobKind.Site, Target = e, Position = p, HelperKind = kind, Label = "work " + s.Type }, d + bias));
            }

            foreach (var e in world.Query<SwarmTargetComponent>())
            {
                if (world.HasComponent<SquadIgnoredComponent>(e)) continue;
                if (world.TryGetComponent<StatsComponent>(e, out var st) && st.IsDead) continue;
                if (world.TryGetComponent<GardenCreatureComponent>(e, out var gc) && gc.Kind == CreatureKind.GloomMoth && !world.GetComponent<Creatures3D.Components.CreatureComponent>(e).Asleep) continue;
                var p = world.GetComponent<Transform3DComponent>(e).Position;
                float d = SquadRules.DistanceXZ(kp, p);
                bool boss = gc.Kind == CreatureKind.Ironhorn;
                float bias = _mode switch
                {
                    "boss" => boss ? -50f : -10f,
                    "fight" => -25f,
                    _ => boss ? 30f : (d < 10f ? -2f : 12f),
                };
                if (!boss && d < 7f) bias -= 40f; // deal with whatever is about to bite the crew
                candidates.Add((new Job { Kind = JobKind.Creature, Target = e, Position = p, HelperKind = -1, Label = "fight " + gc.Kind }, d + bias));
            }

            candidates.RemoveAll(c => !Reachable(c.Job.Position));
            if (candidates.Count == 0) return new Job { Kind = JobKind.None, Label = "idle" };
            return candidates.OrderBy(c => c.Score).First().Job;
        }

        /// <summary>Areas the keeper can walk into today (stream needs the bridge, the shed its broken wall).</summary>
        private bool Reachable(Vector3 p)
        {
            var progress = _session.Progress;
            if (GardenMap.RegionAt(p).Area is GardenArea.Hill or GardenArea.Pond && !progress.Has(GardenFlag.BridgeBuilt)) return false;
            if (p.Z > 33f && !progress.Has(GardenFlag.BridgeBuilt)) return false;
            if (GardenMap.RegionAt(p).Area == GardenArea.Shed && !progress.Has(GardenFlag.ShedWallBroken)) return false;
            if (p.Z < -57.5f && p.X < -24f && !progress.Has(GardenFlag.DialRoomWallBroken)) return false;
            return true;
        }

        private static bool DayClockSystemTryDusk(World world) =>
            DayCycle.Systems.DayClockSystem.TryGet(world, out var clock) && (clock.IsDusk || clock.Remaining < 25f);
    }
}
