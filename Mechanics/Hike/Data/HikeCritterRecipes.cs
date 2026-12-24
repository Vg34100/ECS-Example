using System;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Hike.Components;
using ECS_Base.Mechanics.PixelTerrain.Data;
using ECS_Base.Mechanics.SideScroller.Components;
using ECS_Base.Mechanics.SideScroller.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Hike.Data
{
    /// <summary>When a kind is out: any time, day only, or night only (fades in and out at the edges, <see cref="HikeTuning.IsNight"/>).</summary>
    public enum HikeActiveTime : byte { Any, Day, Night }

    /// <summary>What a stomp or a bonk does: knock it out, bounce off it harmlessly, deflect (bonk only), or nothing at all.</summary>
    public enum HikeHitRule : byte { KnockOut, Bounce, Deflect, Ignore }

    /// <summary>What touching it does: knock Moss back (and maybe drop coins), push a swimmer away, or nothing.</summary>
    public enum HikeTouchRule : byte { Knockback, PushSwimmer, None }

    /// <summary>Where the body starts relative to its marker tile.</summary>
    public enum HikeAnchor : byte { Ground, Ceiling, Wall, Water, Air, Perch }

    /// <summary>
    /// One creature kind as data: hitbox, where it starts, when it is out, stomp/bonk/touch rules, coins lost on a hit,
    /// and the shared AI pieces it is built from (<see cref="Build"/>). <see cref="Armored"/> (optional) says when it is
    /// temporarily hard: then stomps bounce off and bonks are deflected (a swift mid-dive, a pill bug rolled up).
    /// </summary>
    public sealed class HikeCritterRecipe
    {
        public HikeCritterKind Kind;
        public HikeMarker Marker;
        public char Char;
        public PixelHitbox Box;
        public HikeAnchor Anchor;
        public HikeActiveTime Active;
        public HikeHitRule Stomp = HikeHitRule.KnockOut, Bonk = HikeHitRule.KnockOut;
        public HikeTouchRule Touch = HikeTouchRule.Knockback;
        public int CoinLoss;
        public Action<World, Entity, HikeMarkerSpot> Build;
        public Func<World, Entity, bool> Armored;
        /// <summary>The round 4 contact rules apply (the four round 1 kinds keep their own code in HikeCritterSystem).</summary>
        public bool UsesRules => Kind >= HikeCritterKind.Swift;
    }

    /// <summary>
    /// The critter table (round 4): every <see cref="HikeCritterKind"/>, its marker and numbers. The world builder spawns
    /// from it; HikeCritterSystem applies its contact rules; the journal reads <see cref="HikeCritterBook"/>.
    /// </summary>
    public static class HikeCritterRecipes
    {
        // Frog (round 4 senses: looks before it hops).
        public const float FrogRange = 90f, FrogReach = 38f;
        public const int FrogClearHeight = 26, FrogMaxDrop = 40;
        // Diving swift.
        public const float SwiftTriggerRange = 70f, SwiftTriggerBelow = 200f, SwiftDiveSpeed = 230f, SwiftRecover = 1.4f, SwiftReturn = 80f, SwiftRest = 2f;
        // Pill bug.
        public const float PillWalk = 20f, PillRoll = 110f, PillSpook = 60f, PillRollTime = 2.2f;
        // Wall snail.
        public const float SnailSpeed = 11f, SnailLeash = 120f;
        // Cave bat.
        public const float BatTriggerRange = 90f, BatTriggerBelow = 150f, BatSwoopSpeed = 170f, BatRest = 2.5f;
        // Jelly: drift box (px) and the push it gives a swimmer.
        public const float JellyDrift = 28f, JellyDriftSpeed = .55f, JellyPush = 190f;
        // Wisp.
        public const float WispDriftX = 50f, WispDriftY = 18f, WispDriftSpeed = .35f, WispFadeSeconds = 1.5f;
        /// <summary>Coins Moss drops when a round 4 creature or obstacle knocks him back (he can pick them up again).</summary>
        public const int HitCoinLoss = 1;

        public static readonly HikeCritterRecipe[] All =
        {
            new HikeCritterRecipe
            {
                Kind = HikeCritterKind.Beetle, Marker = HikeMarker.Beetle, Char = 'k', Box = new PixelHitbox(14, 9, 2, 0), Anchor = HikeAnchor.Ground,
                Build = (w, e, s) => { w.AddComponent(e, new SideScrollerTuningComponent(SideScrollerTuning.Walker(30f))); w.AddComponent(e, new PatrolWalkerComponent(-1, true)); },
            },
            new HikeCritterRecipe
            {
                Kind = HikeCritterKind.Hopper, Marker = HikeMarker.Hopper, Char = 'h', Box = new PixelHitbox(12, 10, 1, 0), Anchor = HikeAnchor.Ground,
                Build = (w, e, s) =>
                {
                    var t = SideScrollerTuning.Walker(70f);
                    t.JumpSpeed = 230f;
                    t.Gravity = 900f;
                    t.JumpCutMultiplier = 1f;
                    w.AddComponent(e, new SideScrollerTuningComponent(t));
                    w.AddComponent(e, new HopperComponent(1.4f, FrogRange, .3f, (s.Tile.X % 5) * .1f));
                    w.AddComponent(e, new HopperSenseComponent(FrogReach, FrogClearHeight, FrogMaxDrop, FrogRange, (uint)(s.Tile.X * 7919 + s.Tile.Y * 104729 + 1)));
                },
            },
            new HikeCritterRecipe
            {
                Kind = HikeCritterKind.Moth, Marker = HikeMarker.Moth, Char = 'm', Box = new PixelHitbox(12, 10, 2, 2), Anchor = HikeAnchor.Air,
                Build = (w, e, s) =>
                {
                    var body = w.GetComponent<SideScrollerBodyComponent>(e);
                    body.GravityScale = 0f;
                    w.AddComponent(e, body);
                    w.AddComponent(e, new SideScrollerTuningComponent(SideScrollerTuning.Walker(0f)));
                    w.AddComponent(e, new SineFlyerComponent(new Vector2(body.Pixel.X, body.Pixel.Y), new Vector2(40f, 14f), .9f, s.Tile.Y));
                },
            },
            new HikeCritterRecipe
            {
                Kind = HikeCritterKind.Crab, Marker = HikeMarker.Crab, Char = 'r', Box = new PixelHitbox(16, 11, 2, 0), Anchor = HikeAnchor.Ground,
                Bonk = HikeHitRule.Deflect,
                Build = (w, e, s) => { w.AddComponent(e, new SideScrollerTuningComponent(SideScrollerTuning.Walker(22f))); w.AddComponent(e, new PatrolWalkerComponent(1, true)); },
            },

            // ---- Round 4.
            new HikeCritterRecipe
            {
                Kind = HikeCritterKind.Swift, Marker = HikeMarker.Swift, Char = 'd', Box = new PixelHitbox(14, 9, 2, 1), Anchor = HikeAnchor.Perch,
                CoinLoss = HitCoinLoss,
                Armored = (w, e) => w.TryGetComponent<SwooperComponent>(e, out var s) && s.Attacking,
                Build = (w, e, s) =>
                {
                    var body = w.GetComponent<SideScrollerBodyComponent>(e);
                    body.GravityScale = 0f;
                    w.AddComponent(e, body);
                    w.AddComponent(e, new SideScrollerTuningComponent(SideScrollerTuning.Walker(0f)));
                    w.AddComponent(e, new SwooperComponent(new Vector2(body.Pixel.X, body.Pixel.Y), SwoopPath.Line, SwiftTriggerRange, SwiftTriggerBelow, SwiftDiveSpeed)
                    { Recover = SwiftRecover, ReturnSpeed = SwiftReturn, Rest = SwiftRest, WindUp = .5f });
                },
            },
            new HikeCritterRecipe
            {
                Kind = HikeCritterKind.PillBug, Marker = HikeMarker.PillBug, Char = 'q', Box = new PixelHitbox(14, 9, 2, 0), Anchor = HikeAnchor.Ground,
                CoinLoss = HitCoinLoss,
                Armored = (w, e) => w.TryGetComponent<CurlRollerComponent>(e, out var c) && c.Balled,
                Build = (w, e, s) =>
                {
                    w.AddComponent(e, new SideScrollerTuningComponent(SideScrollerTuning.Walker(PillWalk)));
                    w.AddComponent(e, new PatrolWalkerComponent(s.Tile.X % 2 == 0 ? 1 : -1, true));
                    w.AddComponent(e, new CurlRollerComponent(PillWalk, PillRoll, PillSpook) { RollTime = PillRollTime });
                },
            },
            new HikeCritterRecipe
            {
                Kind = HikeCritterKind.WallSnail, Marker = HikeMarker.WallSnail, Char = 's', Box = new PixelHitbox(10, 10, 1, 1), Anchor = HikeAnchor.Wall,
                CoinLoss = HitCoinLoss,
                Build = (w, e, s) =>
                {
                    // Crawl toward the wall beside the marker so it climbs it (rock on the right = clockwise).
                    var t = s.Tile;
                    int spin = HikeLegend.IsSolidTile(HikeTerrainOf(w)?.TileAt(t.X + 1, t.Y) ?? HikeTile.Air) ? 1 : -1;
                    w.AddComponent(e, new SurfaceCrawlerComponent(SnailSpeed, spin) { Leash = SnailLeash });
                },
            },
            new HikeCritterRecipe
            {
                Kind = HikeCritterKind.Bat, Marker = HikeMarker.Bat, Char = 't', Box = new PixelHitbox(12, 9, 2, 1), Anchor = HikeAnchor.Ceiling,
                CoinLoss = HitCoinLoss,
                Armored = (w, e) => false,
                Build = (w, e, s) =>
                {
                    var body = w.GetComponent<SideScrollerBodyComponent>(e);
                    body.GravityScale = 0f;
                    w.AddComponent(e, body);
                    w.AddComponent(e, new SideScrollerTuningComponent(SideScrollerTuning.Walker(0f)));
                    w.AddComponent(e, new SwooperComponent(new Vector2(body.Pixel.X, body.Pixel.Y), SwoopPath.Arc, BatTriggerRange, BatTriggerBelow, BatSwoopSpeed)
                    { Rest = BatRest, ReturnSpeed = 60f, WindUp = .35f, TriggerMinBelow = 20f });
                },
            },
            new HikeCritterRecipe
            {
                Kind = HikeCritterKind.Jelly, Marker = HikeMarker.Jelly, Char = 'J', Box = new PixelHitbox(12, 12, 2, 2), Anchor = HikeAnchor.Water,
                Stomp = HikeHitRule.Bounce, Bonk = HikeHitRule.Ignore, Touch = HikeTouchRule.PushSwimmer,
                Build = (w, e, s) =>
                {
                    var body = w.GetComponent<SideScrollerBodyComponent>(e);
                    body.GravityScale = 0f;
                    w.AddComponent(e, body);
                    w.AddComponent(e, new SideScrollerTuningComponent(SideScrollerTuning.Walker(0f)));
                    var drift = WaterDrift(HikeTerrainOf(w), body);
                    w.AddComponent(e, new SineFlyerComponent(new Vector2(body.Pixel.X, body.Pixel.Y), drift, JellyDriftSpeed, s.Tile.X));
                },
            },
            new HikeCritterRecipe
            {
                Kind = HikeCritterKind.Wisp, Marker = HikeMarker.Wisp, Char = 'N', Box = new PixelHitbox(8, 8, 1, 1), Anchor = HikeAnchor.Air,
                Active = HikeActiveTime.Night, Stomp = HikeHitRule.Ignore, Bonk = HikeHitRule.Ignore, Touch = HikeTouchRule.None,
                Build = (w, e, s) =>
                {
                    var body = w.GetComponent<SideScrollerBodyComponent>(e);
                    body.GravityScale = 0f;
                    body.Pixel.Y -= 10;
                    w.AddComponent(e, body);
                    w.AddComponent(e, new SideScrollerTuningComponent(SideScrollerTuning.Walker(0f)));
                    w.AddComponent(e, new SineFlyerComponent(new Vector2(body.Pixel.X, body.Pixel.Y), new Vector2(WispDriftX, WispDriftY), WispDriftSpeed, s.Tile.X * .5f));
                },
            },
        };

        public static HikeCritterRecipe Of(HikeCritterKind kind)
        {
            foreach (var r in All) if (r.Kind == kind) return r;
            return All[0];
        }

        public static HikeCritterRecipe ForMarker(HikeMarker marker)
        {
            foreach (var r in All) if (r.Marker == marker) return r;
            return null;
        }

        public static bool IsCritterMarker(HikeMarker marker) => ForMarker(marker) != null;

        /// <summary>Is the kind out at this time of day (0..1)?</summary>
        public static bool IsOut(HikeActiveTime active, float time01) => active switch
        {
            HikeActiveTime.Night => HikeTuning.IsNight(time01),
            HikeActiveTime.Day => !HikeTuning.IsNight(time01),
            _ => true,
        };

        private static HikeTerrain HikeTerrainOf(World w)
        {
            foreach (var e in w.Query<HikeGameComponent>()) return w.GetComponent<HikeGameComponent>(e).Game.Terrain;
            return null;
        }

        /// <summary>How far a jelly can drift and stay under water: up to <see cref="JellyDrift"/> each way, less near the edges.</summary>
        public static Vector2 WaterDrift(HikeTerrain t, SideScrollerBodyComponent body)
        {
            if (t == null) return new Vector2(JellyDrift, JellyDrift * .5f);
            int cx = body.Pixel.X + body.Box.Width / 2, cy = body.Pixel.Y + body.Box.Height / 2;
            int Reach(int dx, int dy)
            {
                int k = 0;
                while (k < JellyDrift + 16 && t.IsWater(cx + dx * (k + body.Box.Width / 2 + 2), cy + dy * (k + body.Box.Height / 2 + 2)) &&
                       !t.IsSolid(cx + dx * (k + body.Box.Width / 2 + 2), cy + dy * (k + body.Box.Height / 2 + 2))) k++;
                return k;
            }
            float x = Math.Min(Reach(-1, 0), Reach(1, 0));
            float y = Math.Min(Reach(0, -1), Reach(0, 1));
            return new Vector2(Math.Min(JellyDrift, x), Math.Min(JellyDrift * .5f, y * .5f));
        }
    }
}

namespace ECS_Base.Mechanics.Hike.Data
{
    /// <summary>Round 4 obstacle numbers (icicles, crumbling ledges, log rollers, gust vents, puff mushrooms).</summary>
    public static class HikeObstacleTuning
    {
        // Icicle (shared DropHazard): hangs from the ceiling above its marker.
        public static readonly ECS_Base.Mechanics.PixelTerrain.Data.PixelHitbox IcicleBox = new ECS_Base.Mechanics.PixelTerrain.Data.PixelHitbox(8, 18, 1, 1);
        public const float IcicleTriggerHalfWidth = 22f, IcicleTriggerDepth = 240f, IcicleShake = .65f, IcicleRegrowDelay = 3f, IcicleRegrowTime = 1.6f;
        // Crumbling ledge: shakes this long after Moss stands on it, then is gone this long.
        public const float CrumbleDelay = .55f, CrumbleGone = 3.5f;
        // Log roller.
        public const float LogPeriod = 3.4f, LogTell = .9f, LogLife = 4.5f, LogSpeed = 115f, LogActiveRange = 900f;
        public const int LogMax = 2;
        public static readonly ECS_Base.Mechanics.PixelTerrain.Data.PixelHitbox LogBox = new ECS_Base.Mechanics.PixelTerrain.Data.PixelHitbox(14, 13, 3, 0);
        // Gust vent (shared ForceZone): reach along the gust, height, push, timing.
        public const int GustReach = 200, GustHeight = 72;
        public const float GustPush = 1800f, GustPeriod = 4.5f, GustOnFraction = .36f, GustWarning = .8f;
        // Puff mushroom: launch speed (px/s up; about 2.5x the height of a full jump) and the cap Moss lands on.
        public const float PuffLaunch = 535f, PuffSquash = .35f;
        public const int PuffCapWidth = 26, PuffCapHeight = 14;
    }
}
