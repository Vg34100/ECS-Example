using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.PipMote.Components;
using ECS_Base.Mechanics.PixelTerrain.Data;
using ECS_Base.Mechanics.SideScroller.Components;
using ECS_Base.Mechanics.SideScroller.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.PipMote.Data
{
    /// <summary>How an enemy kind looks and reacts.</summary>
    public readonly struct PipEnemyInfo
    {
        public readonly string Name;
        public readonly Point Size;
        /// <summary>Stomping it while it is not dazed hurts Pip (spikes on top).</summary>
        public readonly bool Spiked;
        public readonly Color Body;
        public readonly Color Accent;
        public PipEnemyInfo(string name, Point size, bool spiked, Color body, Color accent)
        {
            Name = name; Size = size; Spiked = spiked; Body = body; Accent = accent;
        }
    }

    /// <summary>
    /// Enemy recipes: each kind is a list of shared side-scroller components (walker, hopper, flyer, charger) plus its
    /// look. New enemy = new case here; new behaviour = a new generic component + system in Mechanics/SideScroller.
    /// </summary>
    public static class PipEnemies
    {
        public static PipEnemyInfo Info(PipEnemyKind kind) => kind switch
        {
            PipEnemyKind.Beetle => new PipEnemyInfo("BEETLE", new Point(14, 10), false, new Color(70, 110, 190), new Color(170, 210, 255)),
            PipEnemyKind.Spikeshell => new PipEnemyInfo("SPIKESHELL", new Point(14, 12), true, new Color(150, 80, 160), new Color(240, 230, 240)),
            PipEnemyKind.Hopper => new PipEnemyInfo("HOPPER", new Point(12, 10), false, new Color(60, 160, 90), new Color(240, 220, 90)),
            PipEnemyKind.Flitter => new PipEnemyInfo("FLITTER", new Point(12, 8), false, new Color(90, 70, 120), new Color(250, 120, 120)),
            PipEnemyKind.Spitter => new PipEnemyInfo("SPITTER", new Point(14, 16), false, new Color(200, 70, 80), new Color(110, 190, 80)),
            PipEnemyKind.Roller => new PipEnemyInfo("ROLLER", new Point(14, 12), false, new Color(120, 120, 130), new Color(230, 160, 60)),
            _ => new PipEnemyInfo("THORNBACK", new Point(44, 30), true, new Color(120, 60, 40), new Color(230, 200, 80)),
        };

        /// <summary>Creates an enemy standing on the tile below <paramref name="tile"/> (feet at the tile's bottom).</summary>
        public static Entity Spawn(World world, PipEnemyKind kind, Point tile, int index = 0)
        {
            var info = Info(kind);
            int ts = PipLegend.TileSize;
            var pixel = new Point(tile.X * ts + (ts - info.Size.X) / 2, (tile.Y + 1) * ts - info.Size.Y);
            var e = world.CreateEntity();
            var body = new SideScrollerBodyComponent(pixel, new PixelHitbox(info.Size.X, info.Size.Y, 1, 1)) { Facing = -1 };
            world.AddComponent(e, new PositionComponent { Value = new Vector2(pixel.X, pixel.Y) });
            world.AddComponent(e, new SideScrollerIntentComponent());
            world.AddComponent(e, new PipEnemyComponent { Kind = kind, Health = kind == PipEnemyKind.Boss ? PipTuning.BossHealth : 1, ShotTimer = 1.5f + index * 0.4f });
            switch (kind)
            {
                case PipEnemyKind.Beetle:
                    world.AddComponent(e, new SideScrollerTuningComponent(SideScrollerTuning.Walker(32f)));
                    world.AddComponent(e, new PatrolWalkerComponent(-1, turnAtLedges: true));
                    break;
                case PipEnemyKind.Spikeshell:
                    world.AddComponent(e, new SideScrollerTuningComponent(SideScrollerTuning.Walker(22f)));
                    world.AddComponent(e, new PatrolWalkerComponent(-1, turnAtLedges: true));
                    break;
                case PipEnemyKind.Hopper:
                    {
                        var t = SideScrollerTuning.Walker(70f);
                        t.JumpSpeed = 290f;
                        t.JumpBufferTime = 0.05f;
                        world.AddComponent(e, new SideScrollerTuningComponent(t));
                        world.AddComponent(e, new HopperComponent(1.7f, 140f, 0.35f, (index % 3) * 0.3f));
                        break;
                    }
                case PipEnemyKind.Flitter:
                    world.AddComponent(e, new SideScrollerTuningComponent(SideScrollerTuning.Walker(0f)));
                    body.GravityScale = 0f;
                    world.AddComponent(e, new SineFlyerComponent(new Vector2(pixel.X, pixel.Y - 8), new Vector2(36f, 14f), 1.6f, index * 1.3f));
                    break;
                case PipEnemyKind.Spitter:
                    world.AddComponent(e, new SideScrollerTuningComponent(SideScrollerTuning.Walker(0f)));
                    break;
                case PipEnemyKind.Roller:
                    world.AddComponent(e, new SideScrollerTuningComponent(SideScrollerTuning.Walker(28f)));
                    world.AddComponent(e, new PatrolWalkerComponent(-1, turnAtLedges: true));
                    world.AddComponent(e, new ChargerComponent(28f, 175f, sightRange: 150f, sightHeight: 20f, windUp: 0.5f, chargeTime: 1.3f, recover: 0.9f));
                    break;
                case PipEnemyKind.Boss:
                    world.AddComponent(e, new SideScrollerTuningComponent(SideScrollerTuning.Walker(0f)));
                    break;
            }
            world.AddComponent(e, body);
            return e;
        }
    }
}
