using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Input;
using ECS_Base.Mechanics.Rendering.Components;
using ECS_Base.Mechanics.UI.Components;

namespace ECS_Base.Mechanics.Dig.Presentation
{
    /// <summary>Marks the short "ART STYLE" label entity.</summary>
    public struct DigArtStyleLabelComponent
    {
        public float TimeLeft;
    }

    /// <summary>Art style chosen this session, kept by the config across world rebuilds. Null = the default.</summary>
    public sealed class DigArtStylePreference
    {
        public DigArtStyleKind? Kind;
    }

    /// <summary>
    /// F6 cycles the art style (per world). Keeps the actor ShapeComponents hidden while a styled renderer draws
    /// them, and shows the style name for a moment after a switch.
    /// </summary>
    public class DigArtStyleSystem
    {
        public const float LabelSeconds = 1.6f;
        private readonly DigArtStylePreference _preference;
        private bool _wasDown;

        public DigArtStyleSystem() : this(null) { }

        /// <param name="preference">Optional holder that outlives the world (Dig rebuilds the world per screen):
        /// a new world adopts its style, and F6 writes back to it.</param>
        public DigArtStyleSystem(DigArtStylePreference preference)
        {
            _preference = preference;
        }

        public void Update(World world, float deltaTime)
        {
            if (_preference?.Kind is DigArtStyleKind wanted && DigArtStyles.GetKind(world) != wanted)
                DigArtStyles.Set(world, wanted);

            bool down = InputDevices.Keyboard().IsKeyDown(Keys.F6);
            if (down && !_wasDown)
            {
                var kind = DigArtStyles.Cycle(world);
                if (_preference != null) _preference.Kind = kind;
                System.Console.WriteLine($"[dig-art] style -> {DigArtStyles.Get(kind).Name}");
                ShowLabel(world, kind);
            }
            _wasDown = down;

            SyncShapeVisibility(world, DigArtStyles.GetActive(world).UsesStyledRenderer);
            TickLabel(world, deltaTime);
        }

        /// <summary>Hides (or shows again) the rectangles of every actor the styled painter draws.</summary>
        public static void SyncShapeVisibility(World world, bool styled)
        {
            var actors = world.Query<DigPlayerComponent>()
                .Concat(world.Query<DigBatComponent>())
                .Concat(world.Query<DigResourceBarComponent>())
                .Concat(world.Query<DigDepositPointComponent>())
                .Concat(world.Query<DigBombComponent>())
                .ToList();

            foreach (var e in actors)
            {
                bool hidden = world.HasComponent<ShapeHiddenComponent>(e);
                if (styled && !hidden)
                    world.AddComponent(e, new ShapeHiddenComponent());
                else if (!styled && hidden)
                    world.RemoveComponent<ShapeHiddenComponent>(e);
            }
        }

        public static void ShowLabel(World world, DigArtStyleKind kind)
        {
            foreach (var e in world.Query<DigArtStyleLabelComponent>().ToList())
                world.RemoveEntity(e);

            var label = world.CreateEntity();
            world.AddComponent(label, new UITextComponent(null, $"ART STYLE: {DigArtStyles.Get(kind).Name}   (F6)", new Vector2(520, 20))
            {
                Color = new Color(255, 236, 200),
                Scale = 1f
            });
            world.AddComponent(label, new DigArtStyleLabelComponent { TimeLeft = LabelSeconds });
        }

        private static void TickLabel(World world, float deltaTime)
        {
            foreach (var e in world.Query<DigArtStyleLabelComponent>().ToList())
            {
                var label = world.GetComponent<DigArtStyleLabelComponent>(e);
                label.TimeLeft -= deltaTime;
                if (label.TimeLeft <= 0f)
                    world.RemoveEntity(e);
                else
                    world.AddComponent(e, label);
            }
        }
    }
}
