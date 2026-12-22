using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Binding.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.PositionSwap.Components;
using ECS_Base.Mechanics.TopDown.Data;
using ECS_Base.Mechanics.TopDown.Systems;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.TopDown.Gimmicks
{
    public enum TdPropKind : byte { Totem, Crate, Boulder }

    /// <summary>
    /// A prop (totem, crate, boulder): an entity drawn at its position that also writes its letter into the grid at its
    /// tile (so movers, enemies and the hook treat it as solid). The tile under it is kept in
    /// <see cref="TdGimmickState.PropUnder"/>. Moves are logical at once; <see cref="SlideFrom"/> eases the drawing.
    /// </summary>
    public struct TdPropComponent
    {
        public TdPropKind Kind;
        public Point Tile;
        public Vector2 SlideFrom;
        public float SlideTime, SlideSeconds;
        /// <summary>Falls into the pit at <see cref="Tile"/> when the slide ends.</summary>
        public bool FallAtEnd;
        public float FallTime;

        public readonly bool Sliding => SlideTime < SlideSeconds;
    }

    /// <summary>Props of the loaded area: spawn, find, move (instant or sliding), fall into pits (crates and boulders fill them).</summary>
    public static class TdProps
    {
        public static char Letter(TdPropKind kind) => kind switch { TdPropKind.Totem => TdTiles.Totem, TdPropKind.Crate => TdTiles.Crate, _ => TdTiles.Boulder };

        public static TdPropKind KindOf(char c) => c == TdTiles.Totem ? TdPropKind.Totem : c == TdTiles.Crate ? TdPropKind.Crate : TdPropKind.Boulder;

        public static BindMass Mass(TdPropKind kind) => kind == TdPropKind.Boulder ? BindMass.Heavy : BindMass.Light;

        /// <summary>Removes the old area's props and makes one entity per prop letter in the new grid.</summary>
        public static void SpawnAll(World world, TdSession session)
        {
            foreach (var e in world.Query<TdPropComponent>().ToList()) world.RemoveEntity(e);
            session.Gim.ResetArea();
            for (int y = 0; y < session.Height; y++)
                for (int x = 0; x < session.Width; x++)
                {
                    char c = session.Tile(x, y);
                    if (!TdTiles.IsProp(c)) continue;
                    var tile = new Point(x, y);
                    var e = Spawn(world, KindOf(c), tile);
                    session.Gim.PropUnder[tile] = TdTiles.Floor;
                    session.Gim.PropHome[e.Id] = tile;
                }
        }

        private static Entity Spawn(World world, TdPropKind kind, Point tile)
        {
            var e = world.CreateEntity();
            var at = new Vector2(tile.X * TdTiles.Size, tile.Y * TdTiles.Size);
            world.AddComponent(e, new PositionComponent(at.X, at.Y));
            world.AddComponent(e, new TdPropComponent { Kind = kind, Tile = tile, SlideFrom = at, SlideTime = 1f, SlideSeconds = 1f });
            world.AddComponent(e, new BindableComponent(Mass(kind)));
            world.AddComponent(e, new SwappableComponent());
            return e;
        }

        public static Entity At(World world, Point tile)
        {
            foreach (var e in world.Query<TdPropComponent>())
                if (world.GetComponent<TdPropComponent>(e).Tile == tile) return e;
            return null;
        }

        /// <summary>The tile under a prop (or the tile itself when no prop is there).</summary>
        public static char Under(TdSession session, Point tile) => session.Gim.PropUnder.TryGetValue(tile, out var c) ? c : session.Tile(tile);

        /// <summary>Can a prop stand on this tile? (Pits accept it too: it falls in.)</summary>
        public static bool CanHold(char c) => !TdTiles.BlocksPlayer(c) && c != TdTiles.Water;

        /// <summary>Moves a prop to <paramref name="to"/> now (logic) and eases the drawing over <paramref name="seconds"/>.</summary>
        public static void MoveTo(World world, TdSession session, Entity e, Point to, float seconds)
        {
            var prop = world.GetComponent<TdPropComponent>(e);
            var from = prop.Tile;
            var pos = world.GetComponent<PositionComponent>(e);
            session.SetTile(from, Under(session, from));
            session.Gim.PropUnder.Remove(from);
            char under = session.Tile(to);
            prop.SlideFrom = pos.Value;
            prop.SlideTime = 0f;
            prop.SlideSeconds = System.Math.Max(0.0001f, seconds);
            prop.Tile = to;
            prop.FallAtEnd = under == TdTiles.Pit || under == TdTiles.Crumble && prop.Kind == TdPropKind.Boulder;
            if (!prop.FallAtEnd)
            {
                session.Gim.PropUnder[to] = under;
                session.SetTile(to, Letter(prop.Kind));
            }
            pos.Value = new Vector2(to.X * TdTiles.Size, to.Y * TdTiles.Size);
            world.AddComponent(e, pos);
            world.AddComponent(e, prop);
            TdRoomSystem.RefreshNavigation(world, session);
        }

        /// <summary>
        /// Slides a prop along <paramref name="dir"/> (a 4-way step) up to <paramref name="maxTiles"/>, stopping before
        /// anything solid or at the first pit (it drops in). Returns the tiles moved.
        /// </summary>
        public static int Slide(World world, TdSession session, Entity e, Point dir, int maxTiles, Point? stopAt = null)
        {
            var prop = world.GetComponent<TdPropComponent>(e);
            var tile = prop.Tile;
            int moved = 0;
            for (int i = 0; i < maxTiles; i++)
            {
                if (stopAt.HasValue && tile == stopAt.Value) break;
                var next = new Point(tile.X + dir.X, tile.Y + dir.Y);
                char c = session.Tile(next);
                if (!CanHold(c) || OccupiedByBody(world, next)) break;
                tile = next;
                moved++;
                if (c == TdTiles.Pit) break;
            }
            if (moved > 0) MoveTo(world, session, e, tile, moved * TdTiles.Size / TdGimmickInfo.PropSlideSpeed);
            return moved;
        }

        /// <summary>Is an enemy (or the hero) standing on this tile?</summary>
        public static bool OccupiedByBody(World world, Point tile)
        {
            var rect = new Rectangle(tile.X * TdTiles.Size + 2, tile.Y * TdTiles.Size + 2, TdTiles.Size - 4, TdTiles.Size - 4);
            foreach (var e in world.Query<Components.TdBodyComponent, PositionComponent>())
                if (TdQuery.Bounds(world, e).Intersects(rect)) return true;
            return false;
        }

        /// <summary>Eases slides; props that ended on a pit drop in (crates and boulders fill it, a totem goes home).</summary>
        public static void Update(World world, TdSession session, float deltaTime)
        {
            foreach (var e in world.Query<TdPropComponent>().ToList())
            {
                var prop = world.GetComponent<TdPropComponent>(e);
                if (prop.SlideTime < prop.SlideSeconds) prop.SlideTime += deltaTime;
                if (prop.FallAtEnd && !prop.Sliding)
                {
                    prop.FallTime += deltaTime;
                    if (prop.FallTime >= 0.35f)
                    {
                        var center = TdSession.TileCenter(prop.Tile);
                        TdActions.Burst(world, center, Components.TdFxKind.Dust, new Color(150, 140, 120), 8, 40f, 0.4f, 3f);
                        if (prop.Kind == TdPropKind.Totem && session.Gim.PropHome.TryGetValue(e.Id, out var home) && !TdTiles.IsProp(session.Tile(home)) && CanHold(session.Tile(home)) && session.Tile(home) != TdTiles.Pit)
                        {
                            // A lost totem grows back where it started.
                            prop.FallAtEnd = false;
                            prop.FallTime = 0f;
                            world.AddComponent(e, prop);
                            MoveTo(world, session, e, home, 0f);
                            TdActions.Burst(world, TdSession.TileCenter(home), Components.TdFxKind.Sparkle, new Color(200, 255, 180), 8, 40f, 0.5f);
                            continue;
                        }
                        session.SetTile(prop.Tile, TdTiles.Floor); // filled
                        session.Gim.PropUnder.Remove(prop.Tile);
                        TdSounds.Play(TdSounds.Smash, 0.6f);
                        session.ShowToast(prop.Kind == TdPropKind.Boulder ? "THE BOULDER FILLS THE HOLE." : "THE CRATE FILLS THE HOLE.", 1.6f);
                        world.RemoveEntity(e);
                        TdRoomSystem.RefreshNavigation(world, session);
                        continue;
                    }
                }
                world.AddComponent(e, prop);
            }
        }

        /// <summary>Drawing position (top-left) of a prop, mid-slide eased.</summary>
        public static Vector2 DrawPosition(World world, Entity e)
        {
            var prop = world.GetComponent<TdPropComponent>(e);
            var at = world.GetComponent<PositionComponent>(e).Value;
            if (!prop.Sliding) return at;
            float t = MathHelper.Clamp(prop.SlideTime / prop.SlideSeconds, 0f, 1f);
            t = 1f - (1f - t) * (1f - t);
            return Vector2.Lerp(prop.SlideFrom, at, t);
        }

        public static IEnumerable<Entity> All(World world) => world.Query<TdPropComponent>();
    }
}
