using System.Linq;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.TopDown.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.TopDown.Systems
{
    /// <summary>Ages short-lived effects and seed fuses (drawing is in the render system).</summary>
    public class TdFxSystem
    {
        public void Update(World world, float deltaTime)
        {
            if (TdQuery.Frozen(world)) return;
            foreach (var e in world.Query<TdFxComponent>().ToList())
            {
                var fx = world.GetComponent<TdFxComponent>(e);
                fx.Age += deltaTime;
                if (fx.Age >= fx.Life) { world.RemoveEntity(e); continue; }
                fx.Position += fx.Velocity * deltaTime;
                float drag = fx.Kind == TdFxKind.Text ? 0.5f : 0.03f;
                fx.Velocity *= System.MathF.Pow(drag, deltaTime);
                if (fx.Kind == TdFxKind.Leaf) fx.Velocity.Y += 40f * deltaTime;
                world.AddComponent(e, fx);
            }
            foreach (var e in world.Query<TdSeedComponent>().ToList())
            {
                var seed = world.GetComponent<TdSeedComponent>(e);
                seed.Fuse -= deltaTime;
                world.AddComponent(e, seed);
            }
        }
    }

    /// <summary>Runs a shared system only while THORNVALE gameplay is live (not in menus, dialogue, transitions).</summary>
    public sealed class TdGated
    {
        private readonly System.Action<World, float> _inner;
        public string Name { get; }

        public TdGated(string name, System.Action<World, float> inner) { Name = name; _inner = inner; }

        public void Update(World world, float deltaTime)
        {
            if (TdQuery.Frozen(world)) return;
            _inner(world, deltaTime);
        }

        public override string ToString() => "TdGated(" + Name + ")";
    }
}
