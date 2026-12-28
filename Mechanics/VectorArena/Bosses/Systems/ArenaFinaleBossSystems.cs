using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.Audio;
using ECS_Base.Mechanics.BossParts.Components;
using ECS_Base.Mechanics.BulletPatterns.Components;
using ECS_Base.Mechanics.BulletPatterns.Data;
using ECS_Base.Mechanics.BulletPatterns.Systems;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Hazards.Components;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;
using ECS_Base.Mechanics.VectorArena.Systems;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.VectorArena.Bosses
{
    /// <summary>
    /// The final bosses' <c>finale.*</c> recipe actions (telegraphs, beams, patterns, spawns). Called by
    /// <see cref="ArenaFinaleActionSystem"/> before the regular boss action adapter sees the request.
    /// </summary>
    public static class ArenaFinaleActions
    {
        public static bool TryHandle(World world, BossActionRequestComponent request, Entity source, Vector2 center)
        {
            if (!ArenaFinaleRecipes.Handles(request.ActionId)) return false;
            if (source == null || !world.HasComponent<PositionComponent>(source)) return true;
            Rectangle arena = world.TryGetComponent<BossPatternRunnerComponent>(source, out var runner) ? runner.Bounds : ArenaWorld.NavigationBounds(world);
            Vector2 player = ArenaWorld.TryGetPlayer(world, out _, out var p) ? p + new Vector2(14f) : new Vector2(arena.Center.X, arena.Bottom - 80);
            var random = WorldRandom.Get(world);
            switch (request.ActionId)
            {
                // ---------------- THE ARCHITECT
                case ArenaFinaleRecipes.ArchRise:
                    VectorAudioService.PlayWarning();
                    ArenaImpactFeedback.Shake(world, .35f);
                    return true;
                case ArenaFinaleRecipes.ArchSlam:
                    ArenaArchitect.StartSlams(world, source, Math.Max(1, (int)request.Magnitude), player);
                    return true;
                case ArenaFinaleRecipes.ArchSweep:
                    foreach (var hand in ArenaArchitect.LiveHands(world, source))
                    {
                        Vector2 from = Center(world, hand);
                        Vector2 aim = player - from;
                        if (aim.LengthSquared() < 1f) continue;
                        aim.Normalize();
                        Vector2 side = new(-aim.Y, aim.X);
                        for (int k = 0; k < 3; k++)
                        {
                            Vector2 dir = player + side * ArenaFinaleTuning.SweepOffset * (k - 1) - from;
                            ArenaFinaleBosses.Beam(world, from, dir, 1150f, 10f, ArenaFinaleTuning.SweepCharge + k * ArenaFinaleTuning.SweepGap, hand.Id);
                        }
                    }
                    VectorAudioService.PlayWarning();
                    return true;
                case ArenaFinaleRecipes.ArchEyeOpen:
                case ArenaFinaleRecipes.ArchCore:
                    VectorAudioService.PlayWarning();
                    ArenaImpactFeedback.Shake(world, .3f);
                    if (request.ActionId == ArenaFinaleRecipes.ArchCore) ArenaArchitect.StartFolding(world, source, arena);
                    return true;
                case ArenaFinaleRecipes.ArchRing:
                    foreach (var dir in ECS_Base.Mechanics.BulletPatterns.Data.BulletPatterns.Ring(ArenaFinaleTuning.EyeRingShots, (float)random.NextDouble() * MathF.Tau))
                        ArenaFinaleBosses.Shot(world, center, dir, ArenaFinaleTuning.EyeShotSpeed, 4f);
                    return true;
                case ArenaFinaleRecipes.ArchSpiral:
                {
                    var state = world.TryGetComponent<ArenaArchitectComponent>(source, out var a) ? a : default;
                    int arms = (state.Phase >= 2 ? 4 : 3) + (state.Twist >= 3 ? 1 : 0);
                    float turn = (random.Next(2) == 0 ? 1f : -1f) * 1.45f;
                    SpiralEmitterSystem.Start(world, new SpiralEmitterComponent(source.Id, arms, turn, .17f, ArenaFinaleTuning.SpiralShotSpeed, 1f,
                        Math.Max(.5f, request.Magnitude), (float)random.NextDouble() * MathF.Tau, 4f, ArenaFinaleShotTag.Red), center);
                    return true;
                }
                case ArenaFinaleRecipes.ArchMinions:
                    ArenaBossPatternActions.SpawnMinions(world, ArenaEnemyRole.Seeker, (int)request.Magnitude, center, 0f, true, arena);
                    return true;
                case ArenaFinaleRecipes.ArchCross:
                {
                    Vector2 aim = player - center;
                    float angle = aim.LengthSquared() > 1f ? MathF.Atan2(aim.Y, aim.X) : 0f;
                    for (int k = 0; k < 4; k++)
                    {
                        float a = angle + k * MathF.PI / 2f;
                        ArenaFinaleBosses.Beam(world, center, new Vector2(MathF.Cos(a), MathF.Sin(a)), 1150f, 11f, ArenaFinaleTuning.SweepCharge, source.Id);
                    }
                    VectorAudioService.PlayWarning();
                    return true;
                }

                // ---------------- THE FIREWALL
                case ArenaFinaleRecipes.FwStart:
                    VectorAudioService.PlayWarning();
                    ArenaImpactFeedback.Shake(world, .3f);
                    return true;
                case ArenaFinaleRecipes.FwBeam:
                    foreach (var eye in ArenaFirewall.Sockets(world, FirewallSocket.Eye))
                    {
                        Vector2 from = Center(world, eye);
                        Vector2 aim = player - from;
                        if (aim.LengthSquared() < 1f) continue;
                        aim.Normalize();
                        Vector2 side = new(-aim.Y, aim.X);
                        int beams = Math.Max(1, (int)request.Magnitude);
                        for (int k = 0; k < beams; k++)
                        {
                            float offset = beams == 1 ? 0f : (k - (beams - 1) / 2f) * 90f;
                            ArenaFinaleBosses.Beam(world, from, player + side * offset - from, 1150f, ArenaFinaleTuning.FirewallBeamWidth * .8f,
                                ArenaFinaleTuning.FirewallBeamCharge + k * .12f, eye.Id);
                        }
                    }
                    VectorAudioService.PlayWarning();
                    return true;
                case ArenaFinaleRecipes.FwSpit:
                    foreach (var mouth in ArenaFirewall.Sockets(world, FirewallSocket.Mouth))
                    {
                        int side = ArenaFirewall.SideOf(world, mouth);
                        Vector2 at = Center(world, mouth) + new Vector2(side * 56f, 0f);
                        int count = Math.Min((int)request.Magnitude, ArenaBossPatternActions.MinionCap - ArenaBossPatternActions.LiveMinions(world));
                        for (int i = 0; i < count; i++)
                        {
                            Vector2 spawn = at + new Vector2(0f, (i - (count - 1) / 2f) * 46f);
                            var minion = ArenaRunSystem.SpawnEnemyAt(world, i % 2 == 0 ? ArenaEnemyRole.Chaser : ArenaEnemyRole.Seeker, spawn);
                            world.AddComponent(minion, new ArenaNoExperienceDropComponent());
                            ArenaBossFactory.SpawnTelegraph(world, spawn, 18f, .4f);
                        }
                    }
                    return true;
                case ArenaFinaleRecipes.FwBreach:
                    ArenaFirewall.Breach(world, source, arena);
                    return true;
                case ArenaFinaleRecipes.FwLockdown:
                    ArenaFirewall.Lockdown(world, source, arena);
                    return true;

                // ---------------- THE PRISM QUEEN
                case ArenaFinaleRecipes.PqSpiral:
                case ArenaFinaleRecipes.PqTwinSpiral:
                {
                    var queen = world.TryGetComponent<ArenaPrismQueenComponent>(source, out var q) ? q : default;
                    bool twin = request.ActionId == ArenaFinaleRecipes.PqTwinSpiral;
                    int arms = twin ? 2 + (queen.Twist >= 1 ? 1 : 0) : 3 + (queen.Twist >= 1 ? 2 : 0);
                    float start = (float)random.NextDouble() * MathF.Tau;
                    float seconds = Math.Max(.5f, request.Magnitude);
                    SpiralEmitterSystem.Start(world, new SpiralEmitterComponent(source.Id, arms, 1.25f, .17f, ArenaFinaleTuning.PrismShotSpeed, 1f, seconds, start, 4f, ArenaFinaleShotTag.Rainbow), center);
                    if (twin) SpiralEmitterSystem.Start(world, new SpiralEmitterComponent(source.Id, arms, -1.25f, .17f, ArenaFinaleTuning.PrismShotSpeed, 1f, seconds, start + MathF.PI / arms, 4f, ArenaFinaleShotTag.Rainbow), center);
                    return true;
                }
                case ArenaFinaleRecipes.PqLances:
                {
                    var queen = world.TryGetComponent<ArenaPrismQueenComponent>(source, out var q) ? q : default;
                    int count = ArenaFinaleTuning.PrismLances + (queen.Twist >= 2 ? 4 : 0);
                    float radius = ArenaFinaleTuning.PrismLanceRadius;
                    foreach (var (origin, dir) in ECS_Base.Mechanics.BulletPatterns.Data.BulletPatterns.Converging(player, count, radius, (float)random.NextDouble() * MathF.Tau))
                        ArenaFinaleBosses.Beam(world, origin, dir, radius + 40f, 9f, ArenaFinaleTuning.PrismLanceCharge);
                    VectorAudioService.PlayWarning();
                    return true;
                }
                case ArenaFinaleRecipes.PqDashTell:
                {
                    var warning = world.CreateEntity();
                    world.AddComponent(warning, new PositionComponent(center.X, center.Y));
                    world.AddComponent(warning, new ArenaDashTelegraphComponent(request.Direction, Math.Max(.3f, request.Magnitude)));
                    if (world.TryGetComponent<ArenaPrismQueenComponent>(source, out var queen)) { queen.DashFrom = center; world.AddComponent(source, queen); }
                    VectorAudioService.PlayWarning();
                    return true;
                }
                case ArenaFinaleRecipes.PqTrail:
                {
                    if (!world.TryGetComponent<ArenaPrismQueenComponent>(source, out var queen)) return true;
                    Vector2 path = center - queen.DashFrom;
                    if (path.LengthSquared() < 400f) return true;
                    Vector2 along = Vector2.Normalize(path);
                    Vector2 side = new(-along.Y, along.X);
                    for (int k = 1; k <= 3; k++)
                    {
                        Vector2 at = queen.DashFrom + path * (k / 4f);
                        ArenaFinaleBosses.Beam(world, at - side * 180f, side, 360f, 9f, .75f + k * .08f);
                    }
                    return true;
                }
                case ArenaFinaleRecipes.PqBurst:
                {
                    var queen = world.TryGetComponent<ArenaPrismQueenComponent>(source, out var q) ? q : default;
                    float start = (float)random.NextDouble() * MathF.Tau;
                    int i = 0;
                    foreach (var dir in ECS_Base.Mechanics.BulletPatterns.Data.BulletPatterns.Ring(ArenaFinaleTuning.PrismBurstShots, start))
                        ArenaFinaleBosses.Shot(world, center, dir, ArenaFinaleTuning.PrismShotSpeed, 4f, ArenaFinaleTuning.Rainbow[i++ % ArenaFinaleTuning.Rainbow.Length]);
                    if (queen.Twist >= 3)
                    {
                        i = 0;
                        foreach (var dir in ECS_Base.Mechanics.BulletPatterns.Data.BulletPatterns.Ring(ArenaFinaleTuning.PrismBurstShots / 2, start + MathF.PI / ArenaFinaleTuning.PrismBurstShots))
                            ArenaFinaleBosses.Shot(world, center, dir, ArenaFinaleTuning.PrismShotSpeed * .7f, 5f, ArenaFinaleTuning.Rainbow[i++ % ArenaFinaleTuning.Rainbow.Length]);
                    }
                    return true;
                }
                case ArenaFinaleRecipes.PqGrid:
                {
                    float jitterX = ((float)random.NextDouble() - .5f) * 60f, jitterY = ((float)random.NextDouble() - .5f) * 40f;
                    for (int k = 1; k <= 3; k++)
                        ArenaFinaleBosses.Beam(world, new Vector2(arena.Left + arena.Width * k / 4f + jitterX, arena.Top), Vector2.UnitY, arena.Height, 9f, 1.3f);
                    for (int k = 1; k <= 2; k++)
                        ArenaFinaleBosses.Beam(world, new Vector2(arena.Left, arena.Top + arena.Height * k / 3f + jitterY), Vector2.UnitX, arena.Width, 9f, 1.3f);
                    VectorAudioService.PlayWarning();
                    return true;
                }
            }
            return true;
        }

        /// <summary>SpiralEmitterSystem's spawn delegate: red shots, or the PRISM QUEEN's rainbow by arm and volley.</summary>
        public static void SpawnPatternShot(World world, PatternShot shot)
        {
            Color? tint = shot.Tag == ArenaFinaleShotTag.Rainbow ? ArenaFinaleTuning.Rainbow[(shot.Arm + shot.Volley / 3) % ArenaFinaleTuning.Rainbow.Length] : null;
            ArenaFinaleBosses.Shot(world, shot.Origin, shot.Direction, shot.Speed, shot.Lifetime > 0f ? shot.Lifetime : 4f, tint, shot.Damage);
        }

        internal static Vector2 Center(World world, Entity entity) => ArenaWorld.GetCenter(world, entity, world.GetComponent<PositionComponent>(entity).Value);
    }

    /// <summary>Spiral emitter tags (palette).</summary>
    public static class ArenaFinaleShotTag { public const int Red = 0, Rainbow = 1; }

    /// <summary>Consumes <c>finale.*</c> boss action requests (placed just before ArenaBossActionRequestSystem).</summary>
    public class ArenaFinaleActionSystem
    {
        public void Update(World world)
        {
            foreach (var entity in world.Query<BossActionRequestComponent>().ToList())
            {
                var request = world.GetComponent<BossActionRequestComponent>(entity);
                if (!ArenaFinaleRecipes.Handles(request.ActionId)) continue;
                Entity source = EntityLookup.Find(world, request.SourceId);
                Vector2 center = request.Position;
                if (source != null && world.TryGetComponent<PositionComponent>(source, out var sourcePosition))
                    center = ArenaWorld.GetCenter(world, source, sourcePosition.Value);
                ArenaFinaleActions.TryHandle(world, request, source, center);
                world.RemoveEntity(entity);
            }
        }
    }

    /// <summary>THE ARCHITECT's body: rise, hands (slam, return), part gates, severed hands, folding walls.</summary>
    public static class ArenaArchitect
    {
        public static IEnumerable<Entity> Parts(World world, Entity controller)
        {
            foreach (var e in world.Query<ArenaArchitectPartComponent, AttachedPartComponent>().ToList())
                if (world.GetComponent<AttachedPartComponent>(e).OwnerId == controller.Id) yield return e;
        }

        public static List<Entity> LiveHands(World world, Entity controller) =>
            Parts(world, controller).Where(e => world.GetComponent<ArenaArchitectPartComponent>(e).IsHand && IsAlive(world, e)).ToList();

        private static bool IsAlive(World world, Entity e) => world.TryGetComponent<StatsComponent>(e, out var s) && !s.IsDead;

        public static Vector2 RestOffset(ArchitectPart part) => part switch
        {
            ArchitectPart.LeftHand => ArenaFinaleBosses.LeftHandOffset,
            ArchitectPart.RightHand => ArenaFinaleBosses.RightHandOffset,
            ArchitectPart.MidHand => ArenaFinaleBosses.MidHandOffset,
            _ => Vector2.Zero,
        };

        public static void StartSlams(World world, Entity controller, int count, Vector2 target)
        {
            var hands = LiveHands(world, controller).Where(h => world.GetComponent<ArenaArchitectPartComponent>(h).Mode == ArchitectHandMode.Idle).ToList();
            if (hands.Count == 0 || !world.TryGetComponent<ArenaArchitectComponent>(controller, out var state)) return;
            for (int i = 0; i < Math.Min(count, hands.Count); i++)
            {
                var hand = hands[(state.NextHand + i) % hands.Count];
                var part = world.GetComponent<ArenaArchitectPartComponent>(hand);
                part.Mode = ArchitectHandMode.Hover;
                part.Timer = ArenaFinaleTuning.SlamTell + i * .35f;
                part.Target = target + new Vector2(i == 0 ? 0f : (i % 2 == 0 ? -1 : 1) * 110f, 0f);
                world.AddComponent(hand, part);
                var attach = world.GetComponent<AttachedPartComponent>(hand);
                attach.Held = false;
                world.AddComponent(hand, attach);
            }
            state.NextHand++;
            world.AddComponent(controller, state);
            VectorAudioService.PlayWarning();
        }

        public static void StartFolding(World world, Entity controller, Rectangle arena)
        {
            if (world.Query<ArenaFinaleBoundsComponent>().Any()) return;
            var min = new Rectangle(arena.Center.X - ArenaFinaleTuning.FoldMinWidth / 2, arena.Center.Y - ArenaFinaleTuning.FoldMinHeight / 2 + 20,
                ArenaFinaleTuning.FoldMinWidth, ArenaFinaleTuning.FoldMinHeight);
            var entity = world.CreateEntity();
            world.AddComponent(entity, new ShrinkingBoundsComponent(arena, min, ArenaFinaleTuning.FoldStepX, ArenaFinaleTuning.FoldStepY,
                ArenaFinaleTuning.FoldInterval, ArenaFinaleTuning.FoldWarning, ArenaFinaleTuning.FoldClose, ArenaFinaleTuning.FoldFirstDelay));
            world.AddComponent(entity, new ArenaFinaleBoundsComponent());
        }

        /// <summary>One frame of every ARCHITECT in the world.</summary>
        public static void Step(World world, float dt)
        {
            foreach (var controller in world.Query<ArenaArchitectComponent, BossPatternRunnerComponent>().ToList())
            {
                var state = world.GetComponent<ArenaArchitectComponent>(controller);
                if (world.TryGetComponent<StatsComponent>(controller, out var bossStats) && bossStats.IsDead) continue;
                bool rising = state.Rise < 1f;
                state.Rise = Math.Min(1f, state.Rise + dt / ArenaFinaleTuning.ArchitectRiseSeconds);
                float ease = 1f - (1f - state.Rise) * (1f - state.Rise);
                bool handsAlive = false;
                foreach (var part in Parts(world, controller).ToList())
                {
                    var info = world.GetComponent<ArenaArchitectPartComponent>(part);
                    var stats = world.GetComponent<StatsComponent>(part);
                    if (stats.IsDead) continue;
                    var attach = world.GetComponent<AttachedPartComponent>(part);
                    if (rising || state.Rise < 1f) attach.Offset = RestOffset(info.Part) - new Vector2(0f, ArenaFinaleBosses.RiseDrop * (1f - ease));
                    else attach.Offset = RestOffset(info.Part);
                    bool shouldProtect = state.Rise < 1f || info.Part == ArchitectPart.Eye && state.Phase < 1 || info.Part == ArchitectPart.Core && state.Phase < 2;
                    if (stats.InvulnerableOverride != shouldProtect) { stats.InvulnerableOverride = shouldProtect; world.AddComponent(part, stats); }
                    if (info.IsHand)
                    {
                        handsAlive = true;
                        StepHand(world, part, ref info, ref attach, dt);
                        world.AddComponent(part, info);
                        Vector2 at = ArenaFinaleActions.Center(world, part);
                        if (info.Part == ArchitectPart.LeftHand) state.LastLeft = at; else if (info.Part == ArchitectPart.RightHand) state.LastRight = at; else state.LastMid = at;
                    }
                    world.AddComponent(part, attach);
                }
                // A hand that died (ArenaDeathSystem removes dead parts at once) leaves a crawling hand where it was last seen.
                state.LeftId = SeverIfGone(world, state.LeftId, state.LastLeft);
                state.RightId = SeverIfGone(world, state.RightId, state.LastRight);
                state.MidId = SeverIfGone(world, state.MidId, state.LastMid);
                bool eyeAlive = Parts(world, controller).Any(p => world.GetComponent<ArenaArchitectPartComponent>(p).Part == ArchitectPart.Eye && IsAlive(world, p));
                var runner = world.GetComponent<BossPatternRunnerComponent>(controller);
                if (state.Rise >= 1f && state.Phase == 0 && !handsAlive)
                {
                    state.Phase = 1;
                    runner.RequestedPhase = 2; runner.InterruptStep = true;
                    SpiralEmitterSystem.StopFor(world, controller.Id);
                    Console.WriteLine("[finale] ARCHITECT: hands down, the eye opens");
                }
                else if (state.Phase == 1 && !eyeAlive)
                {
                    state.Phase = 2;
                    runner.RequestedPhase = 3; runner.InterruptStep = true;
                    SpiralEmitterSystem.StopFor(world, controller.Id);
                    Console.WriteLine("[finale] ARCHITECT: the eye is out, core exposed");
                }
                world.AddComponent(controller, runner);
                world.AddComponent(controller, state);
            }
            StepSeveredHands(world, dt);
        }

        private static void StepHand(World world, Entity hand, ref ArenaArchitectPartComponent info, ref AttachedPartComponent attach, float dt)
        {
            var position = world.GetComponent<PositionComponent>(hand);
            var size = world.GetComponent<ArenaVisualComponent>(hand).BaseSize;
            Vector2 center = position.Value + size / 2f;
            Vector2 player = ArenaWorld.TryGetPlayer(world, out _, out var p) ? p + new Vector2(14f) : info.Target;
            switch (info.Mode)
            {
                case ArchitectHandMode.Hover:
                    info.Timer -= dt;
                    info.Target = Vector2.Lerp(info.Target, player, Math.Min(1f, dt * 3f));
                    center = Vector2.Lerp(center, info.Target - new Vector2(0f, 90f), Math.Min(1f, dt * 5f));
                    if (info.Timer <= ArenaFinaleTuning.SlamTell * .45f)
                    {
                        info.Mode = ArchitectHandMode.Lock;
                        ArenaBossFactory.SpawnTelegraph(world, info.Target, 62f, Math.Max(.1f, info.Timer));
                    }
                    break;
                case ArchitectHandMode.Lock:
                    info.Timer -= dt;
                    center = Vector2.Lerp(center, info.Target - new Vector2(0f, 100f), Math.Min(1f, dt * 6f));
                    if (info.Timer <= 0f) { info.Mode = ArchitectHandMode.Slam; info.From = center; info.Timer = ArenaFinaleTuning.SlamTravel; }
                    break;
                case ArchitectHandMode.Slam:
                    info.Timer -= dt;
                    center = Vector2.Lerp(info.From, info.Target, 1f - MathHelper.Clamp(info.Timer / ArenaFinaleTuning.SlamTravel, 0f, 1f));
                    if (info.Timer <= 0f)
                    {
                        center = info.Target;
                        var ring = world.CreateEntity();
                        world.AddComponent(ring, new PositionComponent(center.X, center.Y));
                        world.AddComponent(ring, new ShockwaveRingComponent(ArenaFinaleTuning.SlamRingSpeed, ArenaFinaleTuning.SlamRingReach, 12f, 1f, Faction.Player, 30f));
                        ArenaImpactFeedback.Shake(world, .45f);
                        VectorAudioService.PlayHit();
                        info.Mode = ArchitectHandMode.Return;
                        info.Timer = ArenaFinaleTuning.SlamReturn;
                    }
                    break;
                case ArchitectHandMode.Return:
                    info.Timer -= dt;
                    attach.Held = true;
                    if (info.Timer <= 0f) info.Mode = ArchitectHandMode.Idle;
                    return;
                default:
                    attach.Held = true;
                    return;
            }
            attach.Held = false;
            position.Value = center - size / 2f;
            world.AddComponent(hand, position);
            if (world.TryGetComponent<VelocityComponent>(hand, out var velocity)) { velocity.Value = Vector2.Zero; world.AddComponent(hand, velocity); }
        }

        /// <summary>A destroyed hand leaves a weak crawling hand for a few seconds: REWRITE it and it fights for you.</summary>
        private static int SeverIfGone(World world, int handId, Vector2 lastSeen)
        {
            if (handId == 0) return 0;
            var hand = EntityLookup.Find(world, handId);
            if (hand != null && world.TryGetComponent<StatsComponent>(hand, out var stats) && !stats.IsDead) return handId;
            if (lastSeen != Vector2.Zero) SeverHand(world, lastSeen);
            return 0;
        }

        internal static Entity SeverHand(World world, Vector2 at)
        {
            var crawler = ArenaRunSystem.SpawnEnemyAt(world, ArenaEnemyRole.Tank, at);
            float size = ArenaFinaleTuning.SeveredHandSize;
            world.AddComponent(crawler, new StatsComponent(ArenaFinaleTuning.SeveredHandHealth, 1f, 0f, 1f));
            world.AddComponent(crawler, new ArenaNoExperienceDropComponent());
            world.AddComponent(crawler, new ArenaSeveredHandComponent(ArenaFinaleTuning.SeveredHandSeconds));
            var visual = world.GetComponent<ArenaVisualComponent>(crawler);
            visual.BaseSize = new Vector2(size); visual.FillColor = new Color(150, 206, 255); visual.Glyph = ArenaGlyphType.Pentagon;
            world.AddComponent(crawler, visual);
            if (world.TryGetComponent<Collision.Components.ColliderComponent>(crawler, out var collider))
            { collider.Bounds = new Rectangle(0, 0, (int)size, (int)size); world.AddComponent(crawler, collider); }
            world.RemoveComponent<ECS_Base.Mechanics.Codex.Components.CodexSubjectComponent>(crawler);
            Console.WriteLine("[finale] ARCHITECT: a hand is severed (rewritable)");
            return crawler;
        }

        private static void StepSeveredHands(World world, float dt)
        {
            foreach (var e in world.Query<ArenaSeveredHandComponent>().ToList())
            {
                if (world.TryGetComponent<FactionComponent>(e, out var faction) && faction.Value == Faction.Player)
                {
                    world.RemoveComponent<ArenaSeveredHandComponent>(e); // rewritten: it is an ally now (allies wear out on their own)
                    Console.WriteLine("[finale] severed hand rewritten");
                    continue;
                }
                var hand = world.GetComponent<ArenaSeveredHandComponent>(e);
                hand.Remaining -= dt;
                if (hand.Remaining > 0f) { world.AddComponent(e, hand); continue; }
                ArenaBossFactory.SpawnTelegraph(world, ArenaFinaleActions.Center(world, e), 26f, .3f);
                world.RemoveEntity(e);
            }
        }
    }

    /// <summary>THE FIREWALL's walls: socket lookup, wall pose, BREACH and LOCKDOWN.</summary>
    public static class ArenaFirewall
    {
        public static List<Entity> Sockets(World world, FirewallSocket kind) =>
            world.Query<ArenaFirewallSocketComponent, StatsComponent>().ToList()
                .Where(e => world.GetComponent<ArenaFirewallSocketComponent>(e).Socket == kind && !world.GetComponent<StatsComponent>(e).IsDead).ToList();

        /// <summary>+1 when the socket's wall advances to the right (open side on the right).</summary>
        public static int SideOf(World world, Entity socket)
        {
            int wallId = world.GetComponent<ArenaFirewallSocketComponent>(socket).WallId;
            var wall = EntityLookup.Find(world, wallId);
            return wall != null && world.TryGetComponent<AdvancingWallComponent>(wall, out var w) ? w.Direction : 1;
        }

        public static void Breach(World world, Entity controller, Rectangle arena)
        {
            if (!world.TryGetComponent<ArenaFirewallComponent>(controller, out var state)) return;
            state.Phase = 1;
            SetSpeed(world, state.WallId, ArenaFinaleTuning.WallSpeed2);
            var wall = EntityLookup.Find(world, state.WallId);
            if (wall != null) ArenaFinaleBosses.AddTurrets(world, wall);
            if (state.Twist >= 2 && state.SecondWallId == 0) state.SecondWallId = OpenSecondWall(world, controller, arena);
            world.AddComponent(controller, state);
            VectorAudioService.PlayWarning();
            ArenaImpactFeedback.Shake(world, .4f);
            Console.WriteLine("[finale] FIREWALL: BREACH");
        }

        public static void Lockdown(World world, Entity controller, Rectangle arena)
        {
            if (!world.TryGetComponent<ArenaFirewallComponent>(controller, out var state)) return;
            state.Phase = 2;
            SetSpeed(world, state.WallId, ArenaFinaleTuning.WallSpeed3);
            if (state.SecondWallId == 0) state.SecondWallId = OpenSecondWall(world, controller, arena);
            if (state.WrapId == 0)
            {
                var wrap = world.CreateEntity();
                world.AddComponent(wrap, new WrapAroundAreaComponent(arena, false, true, 4f));
                state.WrapId = wrap.Id;
                if (ArenaWorld.TryGetPlayer(world, out var player, out _) && !world.HasComponent<WrapAroundComponent>(player))
                    world.AddComponent(player, new WrapAroundComponent());
            }
            world.AddComponent(controller, state);
            VectorAudioService.PlayWarning();
            ArenaImpactFeedback.Shake(world, .5f);
            Console.WriteLine("[finale] FIREWALL: LOCKDOWN (second wall, the arena wraps top to bottom)");
        }

        private static int OpenSecondWall(World world, Entity controller, Rectangle arena)
        {
            var second = ArenaFinaleBosses.SpawnWall(world, arena, controller, true);
            ArenaFinaleBosses.AddTurrets(world, second);
            return second.Id;
        }

        private static void SetSpeed(World world, int wallId, float speed)
        {
            var wall = EntityLookup.Find(world, wallId);
            if (wall == null || !world.TryGetComponent<AdvancingWallComponent>(wall, out var w)) return;
            w.Speed = speed;
            world.AddComponent(wall, w);
        }

        /// <summary>Each frame: walls carry their sockets (the wall entity sits on its face).</summary>
        public static void Step(World world)
        {
            foreach (var e in world.Query<ArenaFirewallWallComponent, AdvancingWallComponent, PositionComponent>().ToList())
            {
                var wall = world.GetComponent<AdvancingWallComponent>(e);
                var position = world.GetComponent<PositionComponent>(e);
                position.Value = new Vector2(wall.Face, (wall.SpanMin + wall.SpanMax) / 2f);
                world.AddComponent(e, position);
            }
        }

        /// <summary>The run ends or the boss falls: the wrap leaves the player.</summary>
        public static void Release(World world)
        {
            if (world.Query<WrapAroundAreaComponent>().Any()) return;
            foreach (var e in world.Query<WrapAroundComponent>().ToList()) world.RemoveComponent<WrapAroundComponent>(e);
        }
    }

    /// <summary>Per-frame bodies of the final bosses (after collision and the walls, before attached parts follow).</summary>
    public class ArenaFinaleBossSystem
    {
        public void Update(World world, float deltaTime)
        {
            ArenaFirewall.Step(world);
            if (GameplayPause.IsActive(world) || ArenaEnemyAi.IsSuspended(world)) return;
            ArenaArchitect.Step(world, deltaTime);
            ArenaFirewall.Release(world);
        }
    }
}
