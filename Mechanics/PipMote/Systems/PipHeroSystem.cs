using System;
using System.Linq;
using ECS_Base.Mechanics.Checkpoints.Components;
using ECS_Base.Mechanics.Companion.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.PipMote.Components;
using ECS_Base.Mechanics.PipMote.Data;
using ECS_Base.Mechanics.SideScroller.Components;
using ECS_Base.Mechanics.SideScroller.Systems;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.Stats.Systems;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.PipMote.Systems
{
    /// <summary>Input to Pip's and Mote's intents (zero while the game is suspended or Pip is down).</summary>
    public sealed class PipHeroInputSystem
    {
        private readonly PipContext _ctx;
        public PipHeroInputSystem(PipContext ctx) { _ctx = ctx; }

        public void Update(World world, float deltaTime)
        {
            foreach (var hero in world.Query<PipHeroComponent, SideScrollerBodyComponent>().ToList())
                UpdateHero(world, hero, deltaTime);
        }

        private void UpdateHero(World world, Entity hero, float deltaTime)
        {
            var heroBody = world.GetComponent<SideScrollerBodyComponent>(hero);
            int slot = world.TryGetComponent<ECS_Base.Mechanics.Input.Components.PlayerSlotComponent>(hero, out var ps) ? ps.Index : 0;
            var h = world.GetComponent<PipHeroComponent>(hero);
            h.PreviousBottom = heroBody.Bottom; // before the move: stomps compare against it
            world.AddComponent(hero, h);
            bool live = !_ctx.Suspended(world) && !h.Dead && !h.Frozen;
            var input = _ctx.InputFor(slot);
            var intent = world.GetComponent<SideScrollerIntentComponent>(hero);
            // Aiming Mote on the ground plants Pip's feet, so the stick / arrows only aim (turning still works).
            bool aiming = PipWorld.TryMote(world, out _, out var moteNow) && moteNow.State == ECS_Base.Mechanics.Companion.Components.CompanionState.Aiming;
            intent.MoveX = live ? input.Move.X : 0f;
            if (aiming && heroBody.Grounded)
            {
                if (intent.MoveX != 0f)
                {
                    var b = heroBody;
                    b.Facing = System.Math.Sign(intent.MoveX);
                    world.AddComponent(hero, b);
                }
                intent.MoveX = 0f;
            }
            intent.JumpPressed = live && (intent.JumpPressed || input.JumpPressed);
            intent.JumpHeld = live && input.JumpHeld;
            intent.DownHeld = live && input.DownHeld;
            bool haveMoves = world.TryGetComponent<SideMoveIntentComponent>(hero, out var moves);
            if (haveMoves)
            {
                // Dive button: air dive / belly slide. Down pressed in the air: ground pound (not while aiming Mote down).
                moves.DashPressed = live && (moves.DashPressed || input.DivePressed);
                moves.SlamPressed = live && (moves.SlamPressed || (input.DownPressed && !aiming && !heroBody.Grounded));
                moves.MoveY = live ? input.Move.Y : 0f; // climbing with the BURR COAT
            }
            var moteIntent = new CompanionIntentComponent { ThrowHeld = live && input.ThrowHeld, Aim = live ? input.Move : Vector2.Zero };
            if (slot == 0 && live && deltaTime > 0f && _ctx.Drive != null && _ctx.Drive(world, hero, ref intent, ref moves, ref moteIntent)) { }
            world.AddComponent(hero, intent);
            if (haveMoves) world.AddComponent(hero, moves);
            if (slot == 0 && PipWorld.TryMote(world, out var mote, out _)) world.AddComponent(mote, moteIntent);
        }
    }

    /// <summary>
    /// Pip after moving: feel effects (dust, squash, sounds), head bumps on prize and switch blocks, spikes, thorns and
    /// pits, getting hurt (thorn coat first), fainting and respawning at the last flag, reaching the goal.
    /// </summary>
    public sealed class PipHeroSystem
    {
        private readonly PipContext _ctx;
        private int _jumpStartY = int.MinValue, _jumpPeakY;
        public PipHeroSystem(PipContext ctx) { _ctx = ctx; }

        public void Update(World world, float deltaTime)
        {
            var level = _ctx.Level;
            if (level == null || !PipWorld.TryHero(world, out var hero, out var body)) return;
            var h = world.GetComponent<PipHeroComponent>(hero);
            if (_ctx.Suspended(world) || deltaTime <= 0f) return;
            level.Time += deltaTime;
            // Bonus rooms: the clock runs out, the room ends (seeds kept).
            if (level.TimeLimit > 0f && level.Time >= level.TimeLimit && level.Phase == PipLevelPhase.Playing)
            {
                level.Phase = PipLevelPhase.Clearing;
                level.PhaseTime = 0f;
                _ctx.Audio.Play(PipSound.Clear);
                PipWorld.Popup(world, body.Center + new Vector2(0, -30), "TIME!", new Color(255, 214, 100));
            }
            h.HurtFlash = Math.Max(0f, h.HurtFlash - deltaTime);
            h.ThrowAnim = Math.Max(0f, h.ThrowAnim - deltaTime);
            h.Squash = MathHelper.Lerp(h.Squash, 0f, 1f - MathF.Exp(-PipJuice.SquashRecover * deltaTime));
            if (h.SeedChainTimer > 0f) { h.SeedChainTimer -= deltaTime; if (h.SeedChainTimer <= 0f) h.SeedChain = 0; }
            if (body.Grounded && Math.Abs(body.Velocity.X) > 10f) h.RunCycle += deltaTime * Math.Abs(body.Velocity.X) / 12f;

            if (h.Dead)
            {
                h.DeadTimer -= deltaTime;
                world.AddComponent(hero, h);
                if (h.DeadTimer <= 0f) Respawn(world, hero, full: true);
                return;
            }

            var feet = new Vector2(body.Center.X, body.Bottom);
            _ctx.StatDistance += Math.Abs(body.Velocity.X) * deltaTime;
            if (body.Has(SideScrollerEvents.Jumped) || body.Has(SideScrollerEvents.WallJumped)) { _ctx.StatJumps++; _jumpStartY = body.Pixel.Y; _jumpPeakY = body.Pixel.Y; }
            if (!body.Grounded) _jumpPeakY = Math.Min(_jumpPeakY, body.Pixel.Y);
            if (body.Has(SideScrollerEvents.Landed) || (body.Velocity.Y > 0f && _jumpStartY != int.MinValue))
            {
                if (_jumpStartY != int.MinValue && _jumpStartY - _jumpPeakY >= 40) _ctx.StatHighJumps++;
                _jumpStartY = int.MinValue;
            }
            if (body.Has(SideScrollerEvents.Jumped)) { _ctx.Audio.Play(PipSound.Jump); PipWorld.Dust(world, feet, 4, 30f); h.Squash = PipJuice.JumpStretch; }
            if (body.Has(SideScrollerEvents.AirJumped)) { _ctx.Audio.Play(PipSound.DoubleJump); PipWorld.Burst(world, feet, new Color(250, 240, 200), 6, 60f, 0.3f, 0f); h.Squash = -0.2f; }
            if (body.Has(SideScrollerEvents.WallJumped)) { _ctx.Audio.Play(PipSound.WallJump); PipWorld.Dust(world, new Vector2(body.Facing > 0 ? body.Pixel.X : body.Pixel.X + body.Box.Width, body.Center.Y), 4, 20f); h.Squash = -0.2f; }
            if (body.Has(SideScrollerEvents.Landed) && body.LandingSpeed > 120f)
            {
                h.Squash = Math.Min(PipJuice.LandSquashMax, body.LandingSpeed * PipJuice.LandSquashPerSpeed);
                PipWorld.Dust(world, feet, body.LandingSpeed > 260f ? 7 : 4);
                _ctx.Audio.Play(PipSound.Land, 0.6f);
            }
            if (body.WallSliding && (int)(level.Time * 12) % 3 == 0)
                PipWorld.Dust(world, new Vector2(body.WallSide > 0 ? body.Pixel.X + body.Box.Width : body.Pixel.X, body.Pixel.Y + 4), 1, 10f);

            if (body.Has(SideScrollerEvents.HitHead)) HeadBump(world, level, body, h.Power == PipPower.Helm);
            if (world.TryGetComponent<SideMoveStateComponent>(hero, out var mv)) MoveEffects(world, level, hero, ref h, body, mv);

            world.AddComponent(hero, h);

            // Hazards: spikes (lower half of a spike tile), thorns (touching a thorn tile from any side).
            if (TouchesHazard(level, body)) Hurt(world, _ctx, hero, body.Center.X - body.Facing * 4f);

            // Pits
            if (body.Pixel.Y > level.Map.PixelHeight + PipTuning.PitMargin)
            {
                _ctx.Audio.Play(PipSound.Hurt);
                var stats = world.GetComponent<StatsComponent>(hero);
                if (!stats.InvulnerableOverride) stats.Health -= 1;
                if (stats.Health <= 0) { stats.Health = 0; world.AddComponent(hero, stats); Faint(world, _ctx, hero); }
                else { world.AddComponent(hero, stats); Respawn(world, hero, full: false); InvulnerabilitySystem.Grant(world, hero, 1f); }
            }

            // Goal
            foreach (var g in world.Query<PipGoalComponent>().ToList())
            {
                var goal = world.GetComponent<PipGoalComponent>(g);
                var area = new Rectangle(goal.Tile.X * 16 + 2, (goal.Tile.Y - 2) * 16, 12, 48);
                if (body.Bounds.Intersects(area) && level.Phase == PipLevelPhase.Playing && !level.Def.Boss)
                {
                    level.SecretExit = goal.Secret;
                    if (goal.Secret) PipWorld.Popup(world, new Vector2(goal.Tile.X * 16 + 8, goal.Tile.Y * 16 - 30), "SECRET EXIT!", new Color(220, 160, 255));
                    level.Phase = PipLevelPhase.Clearing;
                    level.PhaseTime = 0f;
                    _ctx.Audio.Play(PipSound.Clear);
                    PipWorld.Burst(world, new Vector2(goal.Tile.X * 16 + 8, goal.Tile.Y * 16 - 8), new Color(255, 230, 120), 24, 140f, 0.8f, 120f);
                    PipWorld.Confetti(world, new Vector2(goal.Tile.X * 16 + 8, goal.Tile.Y * 16 - 40), PipJuice.ClearConfetti);
                    HitStop.SlowMotion(world, PipJuice.ClearSlowMo, PipJuice.ClearSlowScale);
                }
            }
        }

        /// <summary>Feel and world effects of the extra moves (dust, sounds, squash; pound breaks soil, hits blocks below, dazes enemies).</summary>
        private void MoveEffects(World world, PipLevelState level, Entity hero, ref PipHeroComponent h, SideScrollerBodyComponent body, SideMoveStateComponent mv)
        {
            var feet = new Vector2(body.Center.X, body.Bottom);
            if (mv.Happened(SideMoveEvents.DashStart)) { _ctx.StatDives++; _ctx.Audio.Play(PipSound.Dive); PipWorld.Burst(world, body.Center, new Color(250, 245, 220), 5, 50f, 0.25f, 0f); h.Squash = 0.3f; }
            if (mv.Happened(SideMoveEvents.SlideStart)) { _ctx.Audio.Play(PipSound.Land, 0.5f); PipWorld.Dust(world, feet, 5, 40f); }
            if (mv.Move == SideMove.Slide && (int)(level.Time * 30) % 3 == 0) PipWorld.Dust(world, feet - new Vector2(body.Facing * 6, 0), 1, 25f);
            if (mv.Happened(SideMoveEvents.SlideHop)) { _ctx.StatSlideHops++; _ctx.StatJumps++; _ctx.Audio.Play(PipSound.Jump); PipWorld.Dust(world, feet, 6, 50f); h.Squash = -0.3f; }
            if (mv.Happened(SideMoveEvents.SlamStart)) { _ctx.Audio.Play(PipSound.PoundStart, 0.7f); h.Squash = -0.15f; }
            if (mv.Happened(SideMoveEvents.SlamJump)) { _ctx.StatJumps++; _ctx.StatHighJumps++; _ctx.Audio.Play(PipSound.DoubleJump); PipWorld.Burst(world, feet, new Color(250, 240, 200), 8, 70f, 0.35f, 0f); h.Squash = -0.35f; }
            if (mv.Happened(SideMoveEvents.DashRefreshed)) { _ctx.Audio.Play(PipSound.Catch); }
            if (mv.Happened(SideMoveEvents.GlideStart)) { _ctx.Audio.Play(PipSound.DoubleJump, 0.4f, 0.4f); PipWorld.Burst(world, body.Center - new Vector2(0, 6), PipPowers.Info(PipPower.Cape).Main, 6, 40f, 0.4f, -20f); }
            if (mv.Happened(SideMoveEvents.ClimbStart)) { _ctx.Audio.Play(PipSound.Land, 0.5f, 0.3f); PipWorld.Dust(world, new Vector2(body.Facing > 0 ? body.Pixel.X + body.Box.Width : body.Pixel.X, body.Center.Y), 3, 20f); }
            if (mv.Happened(SideMoveEvents.ClimbJump)) { _ctx.Audio.Play(PipSound.WallJump); h.Squash = PipJuice.JumpStretch; }
            if (mv.Move == SideMove.Climb && Math.Abs(body.Velocity.Y) > 1f && (int)(level.Time * 10) % 3 == 0)
                PipWorld.Dust(world, new Vector2(body.Facing > 0 ? body.Pixel.X + body.Box.Width : body.Pixel.X, body.Center.Y), 1, 8f);
            if (mv.Happened(SideMoveEvents.SlamLand))
            {
                _ctx.StatPounds++;
                h.Squash = PipJuice.PoundSquash;
                _ctx.Audio.Play(PipSound.Pound);
                PipWorld.Dust(world, feet, 12, 100f);
                PipWorld.Ring(world, feet, new Color(250, 240, 210), 10, 120f);
                PipWorld.Shake(world, PipJuice.PoundShake);
                HitStop.Trigger(world, PipJuice.PoundHitStop, 0.2f);
                PoundGround(world, _ctx, body);
            }
        }

        /// <summary>A pound landing: hits the blocks under Pip's feet (soil breaks, switches flip, prize blocks pay out) and dazes nearby ground enemies.</summary>
        public static void PoundGround(World world, PipContext ctx, SideScrollerBodyComponent body)
        {
            int row = body.Bottom / 16;
            int x0 = (body.Pixel.X + 1) / 16, x1 = (body.Pixel.X + body.Box.Width - 2) / 16;
            bool hitSwitch = false;
            bool helm = PipWorld.TryHero(world, out var ph, out _) && world.GetComponent<PipHeroComponent>(ph).Power == PipPower.Helm;
            for (int tx = x0; tx <= x1; tx++)
            {
                var t = ctx.Level.Layout.At(tx, row);
                if (t == PipTile.Switch) { if (!hitSwitch) PipBlocks.Bump(world, ctx, new Point(tx, row), false); hitSwitch = true; }
                else PipBlocks.Bump(world, ctx, new Point(tx, row), fromMote: false, fromPound: true, helm: helm);
            }
            foreach (var e in world.Query<PipEnemyComponent, SideScrollerBodyComponent>().ToList())
            {
                var enemy = world.GetComponent<PipEnemyComponent>(e);
                if (enemy.Kind == PipEnemyKind.Boss) continue;
                var b = world.GetComponent<SideScrollerBodyComponent>(e);
                if (Math.Abs(b.Center.X - body.Center.X) > PipTuning.PoundShockX || Math.Abs(b.Bottom - body.Bottom) > PipTuning.PoundShockY) continue;
                PipEnemySystem.Daze(world, ctx, e);
            }
            ctx.OnPound?.Invoke(world, body);
        }

        private void HeadBump(World world, PipLevelState level, SideScrollerBodyComponent body, bool helm)
        {
            int y = (body.Pixel.Y - 1) / 16;
            int cx = (int)(body.Center.X / 16);
            // The tile right above the middle wins; then the corners.
            foreach (int tx in new[] { cx, body.Pixel.X / 16, (body.Pixel.X + body.Box.Width - 1) / 16 })
                if (PipBlocks.Bump(world, _ctx, new Point(tx, y), fromMote: false, helm: helm)) return;
        }

        public static bool TouchesHazard(PipLevelState level, in SideScrollerBodyComponent body)
        {
            var b = body.Bounds;
            int x0 = (b.Left - 1) / 16, x1 = (b.Right) / 16, y0 = (b.Top - 1) / 16, y1 = b.Bottom / 16;
            for (int ty = y0; ty <= y1; ty++)
                for (int tx = x0; tx <= x1; tx++)
                {
                    var t = level.Layout.At(tx, ty);
                    if (t == PipTile.Spikes)
                    {
                        var spike = new Rectangle(tx * 16 + 2, ty * 16 + 9, 12, 7);
                        if (b.Intersects(spike)) return true;
                    }
                    else if (t == PipTile.Thorns)
                    {
                        var thorn = new Rectangle(tx * 16 - 1, ty * 16 - 1, 18, 18);
                        if (b.Intersects(thorn)) return true;
                    }
                }
            return false;
        }

        /// <summary>One hit on Pip from <paramref name="sourceX"/>: the thorn coat breaks first, then a heart goes.</summary>
        public static bool Hurt(World world, PipContext ctx, Entity hero, float sourceX)
        {
            var stats = world.GetComponent<StatsComponent>(hero);
            var h = world.GetComponent<PipHeroComponent>(hero);
            if (stats.IsProtected || stats.IsDead || h.Dead) return false;
            var body = world.GetComponent<SideScrollerBodyComponent>(hero);
            int away = body.Center.X >= sourceX ? 1 : -1;
            body.Velocity = new Vector2(away * PipTuning.HurtKnockbackX, -PipTuning.HurtKnockbackY);
            body.Grounded = false;
            if (world.TryGetComponent<SideMoveStateComponent>(hero, out var mv)) { SideMoves.Cancel(ref mv); world.AddComponent(hero, mv); }
            body.Rising = false;
            world.AddComponent(hero, body);
            HitStop.Trigger(world, PipTuning.HitStopHurt);
            PipWorld.Shake(world, 0.35f);
            ctx.Audio.Play(PipSound.Hurt);
            h.HurtFlash = 0.3f;
            world.AddComponent(hero, h);
            if (PipPowerRules.TakeHit(world, ctx, hero))
            {
                InvulnerabilitySystem.Grant(world, hero, PipTuning.HurtInvulnerability);
                return true;
            }
            stats.TakeDamage(1f);
            world.AddComponent(hero, stats);
            PipWorld.Burst(world, body.Center, new Color(255, 120, 110), 10, 110f);
            if (stats.IsDead) Faint(world, ctx, hero);
            else InvulnerabilitySystem.Grant(world, hero, PipTuning.HurtInvulnerability);
            return true;
        }

        /// <summary>Out of hearts: a short faint, then back at the last flag with full hearts (no game over).</summary>
        public static void Faint(World world, PipContext ctx, Entity hero)
        {
            var h = world.GetComponent<PipHeroComponent>(hero);
            if (h.Dead) return;
            h.Dead = true;
            h.DeadTimer = PipTuning.RespawnDelay;
            world.AddComponent(hero, h);
            PipPowerRules.Give(world, ctx, hero, PipPower.None, quiet: true);
            ctx.Barks?.Faint();
            if (ctx.Level != null) ctx.Level.Deaths++;
            var body = world.GetComponent<SideScrollerBodyComponent>(hero);
            body.Velocity = new Vector2(0f, -220f);
            world.AddComponent(hero, body);
            PipWorld.Shake(world, 0.5f);
            Console.WriteLine($"[pip] faint in {ctx.Level?.Def.Id} at {body.Pixel} (deaths {ctx.Level?.Deaths})");
        }

        public void Respawn(World world, Entity hero, bool full)
        {
            var respawn = world.GetComponent<RespawnPointComponent>(hero);
            var body = world.GetComponent<SideScrollerBodyComponent>(hero);
            body.Pixel = respawn.Position.ToPoint();
            body.Velocity = Vector2.Zero;
            body.Remainder = Vector2.Zero;
            body.Grounded = false;
            world.AddComponent(hero, body);
            SideScrollerWorld.SyncPosition(world, hero, body);
            if (world.TryGetComponent<SideMoveStateComponent>(hero, out var mv)) { SideMoves.Cancel(ref mv); world.AddComponent(hero, mv); }
            var h = world.GetComponent<PipHeroComponent>(hero);
            h.Dead = false;
            h.PreviousBottom = body.Bottom;
            world.AddComponent(hero, h);
            if (full)
            {
                var stats = world.GetComponent<StatsComponent>(hero);
                stats.IsDead = false;
                stats.Health = stats.MaxHealth;
                world.AddComponent(hero, stats);
                InvulnerabilitySystem.Grant(world, hero, 1.2f);
            }
            if (PipWorld.TryMote(world, out var mote, out var c))
            {
                c.State = CompanionState.Following;
                c.Position = body.Center;
                world.AddComponent(mote, c);
            }
            PipCamera.Snap(world, _ctx.Level, body.Center);
            PipWorld.Burst(world, body.Center, new Color(255, 240, 180), 12, 80f, 0.5f, 0f);
        }
    }
}
