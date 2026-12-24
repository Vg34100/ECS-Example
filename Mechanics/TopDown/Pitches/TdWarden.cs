using System;
using System.Linq;
using ECS_Base.Mechanics.Camera.Systems;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.TopDown.Components;
using ECS_Base.Mechanics.TopDown.Data;
using ECS_Base.Mechanics.TopDown.Systems;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.TopDown.Pitches
{
    public enum TdWardenState : byte { Intro, Drift, Tell, Sweep, Rest, Orbit, Dark, Drink, Dead }

    /// <summary>THE HUSH WARDEN (and its two false images in phase 2).</summary>
    public struct TdWardenComponent
    {
        public TdWardenState State;
        public float Timer;
        public int Phase;
        public bool Decoy;
        public bool Punished;
        public float BoltTimer;
        public float Angle;
        public float LastHealth;
        public Vector2 Aim;
        // phase 3: a wall of fog sweeping across the room
        public bool WaveOn;
        public bool WaveVertical;
        public float WavePos;
        public float WaveGap;
        public int Waves;
    }

    /// <summary>
    /// THE HUSH WARDEN, the region's guardian in THE LAMP HOUSE (round 4, LAMPLIGHTER pitch). Three phases:
    /// 1 (full to 2/3): a drifting hood of fog the sword passes through; it sends a fan of fog bolts, then takes shape
    ///   (tell), sweeps at you, and slumps for a moment: that is when it can be hit.
    /// 2 (to 1/3): it splits into three images circling you; only the real one casts a shadow. Hitting a false one bursts it
    ///   into a ring of bolts; hitting the real one scatters the images.
    /// 3 (last third): it drinks the room's light. In the dark it rolls walls of fog across the room with one gap in each;
    ///   after two walls it has to stop at the middle to drink, solid, and the lantern finds it.
    /// Beaten, it leaves the first flame. Numbers in <see cref="TdWardenTuning"/>.
    /// </summary>
    public static class TdWarden
    {
        public static void Setup(World world, Entity e)
        {
            world.AddComponent(e, new TdWardenComponent { State = TdWardenState.Intro, Timer = TdWardenTuning.Intro, Phase = 1, LastHealth = TdWardenTuning.Health });
            var body = world.GetComponent<TdBodyComponent>(e);
            body.Kind = TdBodyKind.Flyer;
            world.AddComponent(e, body);
        }

        /// <summary>Sword passes through the fog (any state but a slump or a drink; images are always solid).</summary>
        public static bool SwordProof(World world, Entity e, out string reason)
        {
            reason = null;
            if (!world.TryGetComponent<TdWardenComponent>(e, out var w) || w.Decoy) return false;
            if (w.State is TdWardenState.Rest or TdWardenState.Drink or TdWardenState.Orbit) return false;
            reason = "!ONLY FOG. WAIT FOR IT TO TAKE SHAPE.";
            return true;
        }

        public static bool Tangible(TdWardenComponent w) => w.Decoy || w.State is TdWardenState.Rest or TdWardenState.Drink or TdWardenState.Orbit;

        public static void Update(World world, TdSession s, float dt)
        {
            var player = TdQuery.Player(world);
            if (player == null) return;
            bool frozen = TdQuery.Frozen(world, s);
            foreach (var e in world.Query<TdWardenComponent>().ToList())
            {
                if (!world.HasComponent<StatsComponent>(e)) continue;
                var w = world.GetComponent<TdWardenComponent>(e);
                var enemy = world.GetComponent<TdEnemyComponent>(e);
                var stats = world.GetComponent<StatsComponent>(e);
                if (w.Decoy) { if (!frozen) UpdateDecoy(world, s, e, ref w, ref enemy, stats, player, dt); world.AddComponent(e, w); world.AddComponent(e, enemy); continue; }
                s.BossAlive = w.State != TdWardenState.Dead;
                s.BossName = "THE HUSH WARDEN";
                s.BossHealthFraction = Math.Max(0f, stats.Health / stats.MaxHealth);
                if (frozen) continue;
                var velocity = world.GetComponent<VelocityComponent>(e);
                var body = world.GetComponent<TdBodyComponent>(e);
                Vector2 me = TdQuery.Center(world, e), hero = TdQuery.Center(world, player);
                Vector2 toHero = hero - me;
                float dist = toHero.Length();
                if (dist > 0.01f) toHero /= dist; else toHero = Vector2.UnitY;
                w.Timer -= dt;
                var room = TdSession.RoomRect(s.Room);

                if (stats.IsDead && w.State != TdWardenState.Dead)
                {
                    w.State = TdWardenState.Dead;
                    w.Timer = TdWardenTuning.DeathSeconds;
                    w.WaveOn = false;
                    RemoveImages(world);
                    foreach (var shot in world.Query<TdShotComponent>().ToList()) world.RemoveEntity(shot);
                    TdSounds.Play(TdSounds.Roar, 1f, -0.5f);
                    CameraShakeSystem.TriggerShake(world, 0.7f);
                    HitStop.Trigger(world, 0.2f, 0.5f);
                }
                // A hit that landed (health dropped): phase 2 scatters the images.
                bool hurt = stats.Health < w.LastHealth - 0.01f;
                w.LastHealth = stats.Health;
                int phase = stats.Health > stats.MaxHealth * 2f / 3f ? 1 : stats.Health > stats.MaxHealth / 3f ? 2 : 3;
                if (w.State != TdWardenState.Dead && phase != w.Phase)
                {
                    w.Phase = phase;
                    RemoveImages(world);
                    w.WaveOn = false;
                    w.State = phase == 2 ? TdWardenState.Drift : TdWardenState.Dark;
                    w.Timer = phase == 2 ? 0.9f : 1.2f;
                    w.Waves = 0;
                    s.ShowToast(phase == 2 ? "IT SPLITS INTO THREE. ONLY ONE CASTS A SHADOW." : "IT DRINKS THE LIGHT. FIND THE GAP IN THE FOG.", 2.4f);
                    TdSounds.Play(TdSounds.Roar, 0.8f, phase == 2 ? 0.1f : -0.3f);
                    CameraShakeSystem.TriggerShake(world, 0.4f);
                    TdActions.Ring(world, me, new Color(210, 216, 230), 46f, 0.6f);
                }

                body.NoClip = false;
                enemy.ContactDamage = 0;
                switch (w.State)
                {
                    case TdWardenState.Intro:
                        velocity.Value = Vector2.Zero;
                        if (w.Timer <= 0f) { w.State = TdWardenState.Drift; w.Timer = TdWardenTuning.Drift; w.BoltTimer = 1.1f; }
                        break;
                    case TdWardenState.Drift:
                    {
                        // Hover toward a spot a little off the hero, fan of bolts halfway.
                        var spot = hero - toHero * 44f;
                        var to = spot - me;
                        velocity.Value = to.LengthSquared() > 4f ? Vector2.Normalize(to) * TdWardenTuning.DriftSpeed : Vector2.Zero;
                        w.BoltTimer -= dt;
                        if (w.BoltTimer <= 0f && w.Phase == 1) { w.BoltTimer = 99f; Fan(world, s, me, toHero, 3, 0.35f); }
                        if (w.Timer <= 0f)
                        {
                            if (w.Phase == 2) { StartOrbit(world, s, e, ref w, hero); break; }
                            w.State = TdWardenState.Tell; w.Timer = TdWardenTuning.Tell; w.Aim = toHero;
                            TdSounds.Play(TdSounds.Text, 0.8f, -0.6f);
                        }
                        break;
                    }
                    case TdWardenState.Tell:
                        velocity.Value = Vector2.Zero;
                        w.Aim = toHero;
                        if (w.Timer <= 0f) { w.State = TdWardenState.Sweep; w.Timer = TdWardenTuning.Sweep; TdSounds.Play(TdSounds.Dash, 0.8f, -0.4f); }
                        break;
                    case TdWardenState.Sweep:
                        velocity.Value = w.Aim * TdWardenTuning.SweepSpeed;
                        enemy.ContactDamage = 2;
                        if (w.Timer <= 0f || (body.HitWallThisFrame && w.Timer < TdWardenTuning.Sweep - 0.05f))
                        {
                            w.State = TdWardenState.Rest; w.Timer = TdWardenTuning.Rest;
                            TdActions.Burst(world, me, TdFxKind.Puff, new Color(210, 214, 226), 8, 40f, 0.5f, 3f);
                        }
                        break;
                    case TdWardenState.Rest:
                        velocity.Value = Vector2.Zero;
                        if (w.Timer <= 0f) { w.State = TdWardenState.Drift; w.Timer = w.Phase == 2 ? 1.4f : TdWardenTuning.Drift; w.BoltTimer = 1.1f; }
                        break;
                    case TdWardenState.Orbit:
                    {
                        body.NoClip = true;
                        w.Angle += dt * TdWardenTuning.OrbitTurn;
                        PlaceOnOrbit(world, e, hero, w.Angle, room);
                        velocity.Value = Vector2.Zero;
                        w.BoltTimer -= dt;
                        if (w.BoltTimer <= 0f) { w.BoltTimer = TdWardenTuning.OrbitBolt * 3f; Fan(world, s, me, toHero, 1, 0f); }
                        int images = world.Query<TdWardenComponent>().Count(x => world.GetComponent<TdWardenComponent>(x).Decoy && !world.GetComponent<TdEnemyComponent>(x).Dying);
                        if (hurt || images == 0)
                        {
                            RemoveImages(world);
                            w.State = TdWardenState.Rest;
                            w.Timer = hurt ? 0.8f : TdWardenTuning.Rest + 0.4f;
                            if (!hurt) s.ShowToast("NO MORE IMAGES. STRIKE IT!", 1.4f);
                        }
                        break;
                    }
                    case TdWardenState.Dark:
                    {
                        // Drift to the middle of the room, then roll walls of fog across it.
                        var to = room.Center.ToVector2() - me;
                        velocity.Value = to.LengthSquared() > 9f ? Vector2.Normalize(to) * TdWardenTuning.DriftSpeed * 1.5f : Vector2.Zero;
                        if (!w.WaveOn && w.Timer <= 0f)
                        {
                            if (w.Waves >= TdWardenTuning.WavesPerDrink) { w.State = TdWardenState.Drink; w.Timer = TdWardenTuning.Drink; w.Waves = 0; s.ShowToast("IT STOPS TO DRINK.", 1.2f); break; }
                            var r = WorldRandom.Get(world);
                            w.WaveOn = true;
                            w.WaveVertical = r.Next(2) == 0;
                            w.WavePos = 0f;
                            float span = w.WaveVertical ? room.Height : room.Width;
                            w.WaveGap = 24f + (float)r.NextDouble() * (span - 48f);
                            TdSounds.Play(TdSounds.Roar, 0.5f, 0.4f);
                        }
                        if (w.WaveOn)
                        {
                            w.WavePos += TdWardenTuning.WaveSpeed * dt;
                            float span = w.WaveVertical ? room.Width : room.Height;
                            // the hero is caught when the fog line passes over them away from the gap
                            float heroAlong = w.WaveVertical ? hero.X - room.Left : hero.Y - room.Top;
                            float heroAcross = w.WaveVertical ? hero.Y - room.Top : hero.X - room.Left;
                            if (MathF.Abs(heroAlong - w.WavePos) < TdWardenTuning.WaveThickness && MathF.Abs(heroAcross - w.WaveGap) > TdWardenTuning.WaveGapHalf)
                                TdActions.HurtPlayer(world, s, 1, hero - (w.WaveVertical ? Vector2.UnitX : Vector2.UnitY) * 8f);
                            if (w.WavePos > span) { w.WaveOn = false; w.Waves++; w.Timer = 0.6f; }
                        }
                        break;
                    }
                    case TdWardenState.Drink:
                        velocity.Value = Vector2.Zero;
                        if (w.Timer <= 0f) { w.State = TdWardenState.Dark; w.Timer = 0.8f; }
                        break;
                    case TdWardenState.Dead:
                        velocity.Value = Vector2.Zero;
                        if ((int)(w.Timer * 10) != (int)((w.Timer + dt) * 10))
                        {
                            var r = WorldRandom.Get(world);
                            TdActions.Burst(world, me + new Vector2((float)r.NextDouble() * 24f - 12f, (float)r.NextDouble() * 20f - 10f), TdFxKind.Puff, new Color(230, 232, 240), 6, 60f, 0.5f, 3f);
                        }
                        if (w.Timer <= 0f) { Defeat(world, s, e, me); continue; }
                        break;
                }
                world.AddComponent(e, w);
                world.AddComponent(e, enemy);
                world.AddComponent(e, velocity);
                world.AddComponent(e, body);
            }
        }

        private static void StartOrbit(World world, TdSession s, Entity real, ref TdWardenComponent w, Vector2 hero)
        {
            w.State = TdWardenState.Orbit;
            w.Angle = (float)(WorldRandom.Get(world).NextDouble() * MathHelper.TwoPi);
            w.BoltTimer = TdWardenTuning.OrbitBolt;
            var recipe = TdEnemyRecipes.Get(TdEnemyKind.HushWarden);
            for (int i = 1; i <= 2; i++)
            {
                var img = world.CreateEntity();
                world.AddComponent(img, new PositionComponent(hero.X, hero.Y));
                world.AddComponent(img, new VelocityComponent(0f, 0f));
                world.AddComponent(img, new Collision.Components.ColliderComponent(new Rectangle(0, 0, recipe.Width, recipe.Height), Collision.Components.ColliderComponent.ColliderType.Dynamic));
                world.AddComponent(img, new StatsComponent(1));
                world.AddComponent(img, new AI.Components.FactionComponent(AI.Components.Faction.Enemy));
                world.AddComponent(img, new TdBodyComponent { Kind = TdBodyKind.Flyer, NoClip = true });
                world.AddComponent(img, new TdEnemyComponent { Kind = TdEnemyKind.HushWarden, Facing = Vector2.UnitY });
                world.AddComponent(img, new TdRoomEntityComponent { Room = s.Room });
                world.AddComponent(img, new TdWardenComponent { Decoy = true, Angle = w.Angle + i * MathHelper.TwoPi / 3f, BoltTimer = TdWardenTuning.OrbitBolt * (i + 1), State = TdWardenState.Orbit });
            }
            TdSounds.Play(TdSounds.Secret, 0.6f, -0.5f);
        }

        private static void UpdateDecoy(World world, TdSession s, Entity e, ref TdWardenComponent w, ref TdEnemyComponent enemy, StatsComponent stats, Entity player, float dt)
        {
            var me = TdQuery.Center(world, e);
            if (stats.IsDead || enemy.Dying)
            {
                if (!w.Punished)
                {
                    // A false image bursts into a ring of fog bolts.
                    w.Punished = true;
                    for (int i = 0; i < TdWardenTuning.DecoyRing; i++)
                    {
                        float a = i * MathHelper.TwoPi / TdWardenTuning.DecoyRing;
                        TdEnemySystem.SpawnShot(world, s, me, new Vector2(MathF.Cos(a), MathF.Sin(a)) * TdWardenTuning.BoltSpeed, 1, new Color(214, 220, 236), 3f);
                    }
                    TdActions.FloatText(world, me + new Vector2(0, -12), "FALSE", new Color(214, 220, 236));
                }
                return;
            }
            var hero = TdQuery.Center(world, player);
            w.Angle += dt * TdWardenTuning.OrbitTurn;
            PlaceOnOrbit(world, e, hero, w.Angle, TdSession.RoomRect(s.Room));
            w.BoltTimer -= dt;
            if (w.BoltTimer <= 0f)
            {
                w.BoltTimer = TdWardenTuning.OrbitBolt * 3f;
                var d = hero - me;
                if (d.LengthSquared() > 1f) Fan(world, s, me, Vector2.Normalize(d), 1, 0f);
            }
        }

        private static void PlaceOnOrbit(World world, Entity e, Vector2 hero, float angle, Rectangle room)
        {
            var at = hero + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * TdWardenTuning.OrbitRadius;
            at.X = Math.Clamp(at.X, room.Left + 18, room.Right - 18);
            at.Y = Math.Clamp(at.Y, room.Top + 18, room.Bottom - 18);
            var box = world.GetComponent<Collision.Components.ColliderComponent>(e).Bounds;
            var pos = world.GetComponent<PositionComponent>(e);
            pos.Value = Vector2.Lerp(pos.Value, at - new Vector2(box.Width / 2f, box.Height / 2f), 0.2f);
            world.AddComponent(e, pos);
        }

        private static void Fan(World world, TdSession s, Vector2 from, Vector2 dir, int count, float spread)
        {
            float baseAngle = MathF.Atan2(dir.Y, dir.X);
            for (int i = 0; i < count; i++)
            {
                float a = baseAngle + (count == 1 ? 0f : (i - (count - 1) / 2f) * spread);
                TdEnemySystem.SpawnShot(world, s, from, new Vector2(MathF.Cos(a), MathF.Sin(a)) * TdWardenTuning.BoltSpeed, 1, new Color(214, 220, 236), 3.2f);
            }
            TdSounds.Play(TdSounds.Spit, 0.6f, -0.5f);
        }

        private static void RemoveImages(World world)
        {
            foreach (var e in world.Query<TdWardenComponent>().ToList())
            {
                if (!world.GetComponent<TdWardenComponent>(e).Decoy) continue;
                TdActions.Burst(world, TdQuery.Center(world, e), TdFxKind.Puff, new Color(214, 220, 236), 6, 40f, 0.4f, 3f);
                world.RemoveEntity(e);
            }
        }

        private static void Defeat(World world, TdSession s, Entity e, Vector2 center)
        {
            world.RemoveEntity(e);
            s.BossAlive = false;
            s.SetFlag(s.RoomKey("boss", s.Room));
            TdActions.Burst(world, center, TdFxKind.Sparkle, new Color(255, 236, 170), 28, 90f, 0.9f, 2f);
            TdActions.Ring(world, center, new Color(255, 230, 160), 60f, 0.6f);
            var def = s.RoomDef;
            if (def?.BossExitTile != null)
            {
                var p = new Point(s.Room.X * TdTiles.RoomW + def.BossExitTile.Value.X, s.Room.Y * TdTiles.RoomH + def.BossExitTile.Value.Y);
                s.SetTile(p, TdTiles.Stairs);
                s.Warps[p] = def.BossExit;
            }
            if (TdRules.RoomHasEdgeShutters(s, s.Room)) TdRules.SetEdgeShutters(s, s.Room, closed: false);
            s.ShuttersClosed = false;
            s.RoomHadEnemies = false;
            s.Cleared.Add(s.Room);
            TdRoomSystem.RefreshNavigation(world, s);
            s.Converse(TdPitchText.WardenFalls(), () =>
            {
                s.SetFlag(TdPitchRules.Flame);
                TdPitchSystem.Pose(world, s, "flame", "THE FIRST FLAME", "Carry it down to the lamp in the village square.");
            });
            Console.WriteLine("[thornvale-pitch] warden defeated");
        }
    }

    public static class TdWardenTuning
    {
        public const int Health = 18;
        public const float Intro = 1.4f, Drift = 2.4f, DriftSpeed = 30f, Tell = 0.7f, Sweep = 0.5f, SweepSpeed = 215f, Rest = 1.7f;
        public const float BoltSpeed = 72f, OrbitRadius = 58f, OrbitTurn = 0.9f, OrbitBolt = 0.7f;
        public const int DecoyRing = 6;
        public const float WaveSpeed = 64f, WaveThickness = 6f, WaveGapHalf = 18f, Drink = 2.4f;
        public const int WavesPerDrink = 2;
        public const float DeathSeconds = 1.6f;
    }
}
