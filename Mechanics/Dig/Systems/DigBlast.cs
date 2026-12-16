using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Dig.Data;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Stats.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Dig.Systems
{
    /// <summary>A valuable cell a blast knocked loose.</summary>
    public readonly struct DigLooseOre
    {
        public readonly int X, Y;
        public readonly DigCellType Cell;
        public DigLooseOre(int x, int y, DigCellType cell) { X = x; Y = y; Cell = cell; }
    }

    /// <summary>One nugget to spawn: where, how it flies, what it pays.</summary>
    public struct DigNuggetSpawn
    {
        public Vector2 Position;
        public DigOreNuggetComponent Nugget;
    }

    /// <summary>
    /// Bombs, terrain side (no entities in <see cref="Carve"/>/<see cref="PlanNuggets"/>/<see cref="Predict"/>, so tests
    /// and the aim preview can call them): the throw (one physics step shared by live bombs and the arc preview), the
    /// blast (every cell but bedrock in the disc is cleared; ore, crystal and gem cells are knocked loose instead of
    /// lost) and the nuggets that loose ore becomes (worth exactly what mining those cells pays, DigOres).
    /// Numbers in <see cref="DigToolTuning"/>.
    /// </summary>
    public static class DigBlast
    {
        public const int BombSize = 4;

        // ---------- throw ----------

        /// <summary>Launch velocity for a throw along <paramref name="aim"/> (unit): speed along the aim plus a lift.</summary>
        public static Vector2 ThrowVelocity(Vector2 aim) =>
            aim * DigToolTuning.BombThrowSpeed + new Vector2(0f, -DigToolTuning.BombThrowLift);

        /// <summary>Top-left of a new bomb thrown from <paramref name="playerCenter"/> along <paramref name="aim"/>.</summary>
        public static Vector2 ThrowStart(Vector2 playerCenter, Vector2 aim) => playerCenter + aim * 6f - new Vector2(BombSize / 2f, BombSize / 2f);

        /// <summary>One frame of bomb flight: gravity, then a pixel at a time sideways and down (bouncing off rock).</summary>
        public static void StepBomb(in DigWorldComponent map, ref Vector2 position, ref Vector2 velocity, ref Vector2 remainder, float dt)
        {
            velocity.Y = MathF.Min(velocity.Y + DigToolTuning.BombGravity * dt, DigToolTuning.BombMaxFall);

            remainder.X += velocity.X * dt;
            int moveX = (int)MathF.Round(remainder.X);
            if (moveX != 0)
            {
                remainder.X -= moveX;
                int step = Math.Sign(moveX);
                while (moveX != 0)
                {
                    position.X += step;
                    if (Collides(map, position))
                    {
                        position.X -= step;
                        velocity.X *= -DigToolTuning.BombWallBounce;
                        remainder.X = 0f;
                        break;
                    }
                    moveX -= step;
                }
            }

            remainder.Y += velocity.Y * dt;
            int moveY = (int)MathF.Round(remainder.Y);
            if (moveY != 0)
            {
                remainder.Y -= moveY;
                int step = Math.Sign(moveY);
                while (moveY != 0)
                {
                    position.Y += step;
                    if (Collides(map, position))
                    {
                        position.Y -= step;
                        if (step > 0) velocity.X *= DigToolTuning.BombRollFriction;
                        velocity.Y = step > 0 ? -MathF.Abs(velocity.Y) * DigToolTuning.BombFloorBounce : 0f;
                        remainder.Y = 0f;
                        break;
                    }
                    moveY -= step;
                }
            }
        }

        private static bool Collides(in DigWorldComponent map, Vector2 topLeft) =>
            DigWorldUtils.CollidesWithTerrain(map, new Rectangle((int)MathF.Floor(topLeft.X), (int)MathF.Floor(topLeft.Y), BombSize, BombSize));

        /// <summary>
        /// Where a bomb thrown now would blow (its centre at the end of the fuse), by running the same physics.
        /// <paramref name="path"/> (optional) gets the centre every frame.
        /// </summary>
        public static Vector2 Predict(in DigWorldComponent map, Vector2 start, Vector2 velocity, float fuse, List<Vector2> path = null)
        {
            const float dt = 1f / 60f;
            var position = start;
            var remainder = Vector2.Zero;
            var half = new Vector2(BombSize / 2f, BombSize / 2f);
            path?.Add(position + half);
            for (float t = 0f; t < fuse; t += dt)
            {
                StepBomb(map, ref position, ref velocity, ref remainder, dt);
                path?.Add(position + half);
            }
            return position + half;
        }

        // ---------- blast ----------

        /// <summary>
        /// Clears the disc (everything but bedrock, through SetCell). Valuable cells (DigOres.IsValuable: the table's
        /// ores, crystal, gem) go to <paramref name="loose"/> instead of being lost. Returns the cells cleared.
        /// </summary>
        public static int Carve(ref DigWorldComponent map, Vector2 center, int radius, List<DigLooseOre> loose)
        {
            int cx = (int)center.X, cy = (int)center.Y, r2 = radius * radius, removed = 0;
            for (int y = cy - radius; y <= cy + radius; y++)
                for (int x = cx - radius; x <= cx + radius; x++)
                {
                    int dx = x - cx, dy = y - cy;
                    if (dx * dx + dy * dy > r2) continue;
                    if (x < 0 || y < 0 || x >= map.Width || y >= map.Height) continue;
                    var cell = DigWorldUtils.GetCell(map, x, y);
                    if (cell == DigCellType.Empty || cell == DigCellType.Bedrock) continue;
                    if (DigOres.IsValuable(cell)) loose?.Add(new DigLooseOre(x, y, cell));
                    DigWorldUtils.SetCell(ref map, x, y, DigCellType.Empty);
                    removed++;
                }
            return removed;
        }

        /// <summary>
        /// Groups loose ore into nuggets (same ore, same <see cref="DigToolTuning.NuggetGrid"/> square), each worth what
        /// mining its cells pays in their biome, flying away from the blast. No random draws.
        /// </summary>
        public static List<DigNuggetSpawn> PlanNuggets(in DigWorldComponent map, Vector2 center, int radius, IReadOnlyList<DigLooseOre> loose)
        {
            int grid = Math.Max(1, DigToolTuning.NuggetGrid);
            var groups = new Dictionary<(DigCellType, int, int), (DigOreNuggetComponent Nugget, Vector2 Sum)>();
            foreach (var ore in loose)
            {
                var key = (ore.Cell, ore.X / grid, ore.Y / grid);
                groups.TryGetValue(key, out var g);
                var biome = DigBiomes.At(map, ore.Y);
                int gold = DigOres.GoldValue(ore.Cell, biome), iron = DigOres.IronValue(ore.Cell, biome);
                var n = g.Nugget;
                n.Cell = ore.Cell;
                n.Cells++;
                n.Gold += gold;
                n.Iron += iron;
                if (ore.Cell == DigCellType.Gem) { n.GemGold += gold; n.GemCells++; }
                groups[key] = (n, g.Sum + new Vector2(ore.X + 0.5f, ore.Y + 0.5f));
            }
            var result = new List<DigNuggetSpawn>(groups.Count);
            foreach (var g in groups.Values.OrderBy(v => v.Sum.Y / v.Nugget.Cells).ThenBy(v => v.Sum.X / v.Nugget.Cells))
            {
                var at = g.Sum / g.Nugget.Cells;
                var away = at - center;
                float d = away.Length();
                var dir = d > 0.01f ? away / d : -Vector2.UnitY;
                var n = g.Nugget;
                n.Velocity = dir * DigToolTuning.NuggetSpray * (0.4f + 0.6f * Math.Min(1f, d / Math.Max(1, radius))) + new Vector2(0f, -DigToolTuning.NuggetLift);
                result.Add(new DigNuggetSpawn { Position = at - Vector2.One, Nugget = n });
            }
            return result;
        }

        public static void SpawnNuggets(World world, IEnumerable<DigNuggetSpawn> nuggets)
        {
            foreach (var spawn in nuggets)
            {
                var e = world.CreateEntity();
                world.AddComponent(e, new PositionComponent(spawn.Position.X, spawn.Position.Y));
                world.AddComponent(e, spawn.Nugget);
            }
        }

        // ---------- nuggets ----------

        /// <summary>Nuggets fall and bounce; near a miner they are pulled in (through rock) and paid into the satchel.</summary>
        public static void StepNuggets(World world, in DigWorldComponent map, float dt)
        {
            var nuggets = world.Query<DigOreNuggetComponent, PositionComponent>().ToList();
            if (nuggets.Count == 0) return;
            Entity player = null;
            Vector2 playerCenter = Vector2.Zero;
            foreach (var e in world.Query<DigPlayerComponent, PositionComponent, ColliderComponent>())
            {
                if (world.TryGetComponent<StatsComponent>(e, out var st) && (st.IsDead || st.Health <= 0f)) break;
                var b = DigWorldUtils.GetBounds(world.GetComponent<PositionComponent>(e), world.GetComponent<ColliderComponent>(e));
                player = e;
                playerCenter = new Vector2(b.X + b.Width / 2f, b.Y + b.Height / 2f);
                break;
            }

            foreach (var e in nuggets)
            {
                var n = world.GetComponent<DigOreNuggetComponent>(e);
                var pos = world.GetComponent<PositionComponent>(e);
                n.Age += dt;
                var center = pos.Value + Vector2.One;
                float distance = player != null ? Vector2.Distance(center, playerCenter) : float.MaxValue;
                if (player != null && n.Age >= DigToolTuning.NuggetPickupDelay && distance <= DigToolTuning.NuggetMagnetRadius)
                {
                    if (distance <= DigToolTuning.NuggetTakeRadius)
                    {
                        if (Take(world, player, n, center)) { world.RemoveEntity(e); continue; }
                    }
                    else
                    {
                        float step = Math.Min(distance, DigToolTuning.NuggetMagnetSpeed * dt);
                        pos.Value += (playerCenter - center) / distance * step;
                        n.Velocity = Vector2.Zero;
                        n.Remainder = Vector2.Zero;
                    }
                }
                else if (!DigWorldUtils.IsSolid(map, (int)MathF.Floor(center.X), (int)MathF.Floor(center.Y)))
                    Fall(map, ref pos.Value, ref n, dt);
                world.AddComponent(e, n);
                world.AddComponent(e, pos);
            }
        }

        private static void Fall(in DigWorldComponent map, ref Vector2 position, ref DigOreNuggetComponent n, float dt)
        {
            n.Velocity.Y = MathF.Min(n.Velocity.Y + DigToolTuning.NuggetGravity * dt, DigToolTuning.NuggetMaxFall);
            n.Remainder.X += n.Velocity.X * dt;
            int mx = (int)MathF.Round(n.Remainder.X);
            n.Remainder.X -= mx;
            for (int s = Math.Sign(mx); mx != 0; mx -= s)
            {
                position.X += s;
                if (NuggetHits(map, position)) { position.X -= s; n.Velocity.X *= -0.3f; n.Remainder.X = 0f; break; }
            }
            n.Remainder.Y += n.Velocity.Y * dt;
            int my = (int)MathF.Round(n.Remainder.Y);
            n.Remainder.Y -= my;
            for (int s = Math.Sign(my); my != 0; my -= s)
            {
                position.Y += s;
                if (NuggetHits(map, position))
                {
                    position.Y -= s;
                    if (s > 0) n.Velocity.X *= 0.6f;
                    n.Velocity.Y = s > 0 ? -MathF.Abs(n.Velocity.Y) * 0.25f : 0f;
                    n.Remainder.Y = 0f;
                    break;
                }
            }
        }

        private static bool NuggetHits(in DigWorldComponent map, Vector2 p) =>
            DigWorldUtils.CollidesWithTerrain(map, new Rectangle((int)MathF.Floor(p.X), (int)MathF.Floor(p.Y), 2, 2));

        /// <summary>Pays a nugget into the satchel like mining (gem mode, satchel cap, popups). A nugget of only gold stays on the floor while the satchel is full.</summary>
        public static bool Take(World world, Entity playerEntity, DigOreNuggetComponent n, Vector2 at)
        {
            var player = world.GetComponent<DigPlayerComponent>(playerEntity);
            int goldDue = player.GemsAsResource ? Math.Max(0, n.Gold - n.GemGold) : n.Gold;
            bool gemsPaid = player.GemsAsResource && n.GemCells > 0;
            if (goldDue > 0 && n.Iron == 0 && !gemsPaid && player.Gold >= player.CarryCap) return false;
            int kept = DigEconomy.Collect(ref player, n.Gold, n.GemGold, n.GemCells, out int gems);
            DigRunRules.CollectIron(ref player, n.Iron);
            world.AddComponent(playerEntity, player);
            if (kept > 0) DigClaritySystem.Popup(world, at, kept, DigPopupKind.Gold);
            if (gems > 0) DigClaritySystem.Popup(world, at + new Vector2(0f, -8f), gems, DigPopupKind.Gem);
            if (n.Iron > 0) DigClaritySystem.Popup(world, at + new Vector2(0f, 8f), n.Iron, DigPopupKind.Iron);
            DigFeedbackUtils.TriggerOrePop(world, at, NuggetColor(n.Cell), Math.Max(1, n.Cells));
            return true;
        }

        /// <summary>The nugget's colour: the ore table's light shade, crystal and gem from the feedback palette.</summary>
        public static Color NuggetColor(DigCellType cell) => DigOres.Of(cell) is { } ore ? ore.Light
            : DigFeedbackUtils.MaterialColor(cell == DigCellType.Crystal ? DigImpactMaterial.Crystal : DigImpactMaterial.Gem);
    }
}
