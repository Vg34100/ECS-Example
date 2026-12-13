using System;
using System.Linq;
using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Dig.Data;
using ECS_Base.Mechanics.Dig.Presentation.Sprites;
using ECS_Base.Mechanics.Dig.Systems;
using ECS_Base.Mechanics.Lighting.Components;
using ECS_Base.Mechanics.Movement.Components;

namespace ECS_Base.Mechanics.Dig.Presentation
{
    /// <summary>
    /// Presentation upkeep each frame (after the gameplay systems): miner animation state (through the one adapter),
    /// burrower dirt spray in the material's style colour, and the darkness tint per biome in styled looks
    /// (TOPSOIL warm brown-black, CAVERNS blue-black, MAGMA DEEP red-black). No gameplay effect.
    /// </summary>
    public class DigLookSystem
    {
        private static readonly Random Cosmetic = new Random(1234);
        private float _sprayTimer;

        public void Update(World world, float deltaTime)
        {
            foreach (var e in world.Query<DigPlayerComponent>().ToList())
            {
                world.TryGetComponent<DigMinerAnimStateComponent>(e, out var state);
                DigMinerStateAdapter.Update(world, e, ref state, deltaTime);
                world.AddComponent(e, state);
            }

            var style = DigArtStyles.GetActive(world);
            if (!style.UsesStyledRenderer || !DigWorldUtils.TryGetWorld(world, out _, out var map))
                return;

            // Burrowers throw dirt behind them while they tunnel.
            _sprayTimer += deltaTime;
            if (_sprayTimer >= 0.09f)
            {
                _sprayTimer = 0f;
                foreach (var e in world.Query<DigBurrowerComponent, PositionComponent>().ToList())
                {
                    var burrower = world.GetComponent<DigBurrowerComponent>(e);
                    var pos = world.GetComponent<PositionComponent>(e).Value + new Vector2(3f, 3f);
                    var ahead = pos + burrower.Heading * 4f;
                    var cell = DigWorldUtils.GetCell(map, (int)ahead.X, (int)ahead.Y);
                    if (cell == DigCellType.Empty) continue;
                    Color color = style.Fx.Material(DigFeedbackUtils.MaterialOf(cell));
                    var back = -burrower.Heading;
                    float spread = ((float)Cosmetic.NextDouble() - 0.5f) * 1.6f;
                    var dir = new Vector2(back.X * MathF.Cos(spread) - back.Y * MathF.Sin(spread), back.X * MathF.Sin(spread) + back.Y * MathF.Cos(spread));
                    DigFeedbackUtils.EmitChunk(world, pos, dir * (30f + (float)Cosmetic.NextDouble() * 30f) + new Vector2(0f, -20f), color, 1.4f, 0.45f);
                }
            }

            // Biome tint of the darkness.
            Color tint = new Color(6, 4, 10);
            foreach (var e in world.Query<DigPlayerComponent, PositionComponent>())
            {
                float y = world.GetComponent<PositionComponent>(e).Value.Y;
                var biome = DigBiomes.At(y, map.SurfaceY, map.Height);
                tint = biome == DigBiomes.Deep ? new Color(16, 3, 3) : biome == DigBiomes.Caverns ? new Color(3, 7, 14) : new Color(10, 6, 5);
                break;
            }
            foreach (var e in world.Query<DarknessComponent>())
            {
                var dark = world.GetComponent<DarknessComponent>(e);
                if (dark.Tint == tint) break;
                dark.Tint = new Color(
                    (int)MathHelper.Lerp(dark.Tint.R, tint.R, 0.6f),
                    (int)MathHelper.Lerp(dark.Tint.G, tint.G, 0.6f),
                    (int)MathHelper.Lerp(dark.Tint.B, tint.B, 0.6f));
                if (Math.Abs(dark.Tint.R - tint.R) + Math.Abs(dark.Tint.G - tint.G) + Math.Abs(dark.Tint.B - tint.B) < 3) dark.Tint = tint;
                world.AddComponent(e, dark);
                break;
            }
        }
    }
}
