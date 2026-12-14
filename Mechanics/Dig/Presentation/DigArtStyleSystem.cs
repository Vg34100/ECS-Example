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
        public string Text;
    }

    /// <summary>Art style chosen this session, kept by the config across world rebuilds. Null = the default.</summary>
    public sealed class DigArtStylePreference
    {
        public DigArtStyleKind? Kind;
        /// <summary>Hand-drawn miner chosen this session (F5 / scenario key miner:A|B|C). Null = the default.</summary>
        public Sprites.DigMinerVariant? Miner;
    }

    /// <summary>
    /// F6 cycles the art style (per world), F5 (dev) the hand-drawn miner variant. Keeps the actor ShapeComponents hidden while a styled renderer draws
    /// them, and shows the style name for a moment after a switch.
    /// </summary>
    public class DigArtStyleSystem
    {
        public const float LabelSeconds = 1.6f;
        private readonly DigArtStylePreference _preference;
        private bool _wasDown;
        private bool _wasMinerDown;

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

            if (_preference?.Miner is Sprites.DigMinerVariant miner && Sprites.DigMinerVariants.Get(world) != miner)
                Sprites.DigMinerVariants.Set(world, miner);
            bool minerDown = ECS_Base.Mechanics.Core.DevMode.Enabled && InputDevices.Keyboard().IsKeyDown(Keys.F5);
            if (minerDown && !_wasMinerDown)
            {
                var next = Sprites.DigMinerVariants.Next(Sprites.DigMinerVariants.Get(world));
                Sprites.DigMinerVariants.Set(world, next);
                if (_preference != null) _preference.Miner = next;
                System.Console.WriteLine($"[dig-art] miner -> {Sprites.DigMinerVariants.Name(next)}");
                foreach (var old in world.Query<DigArtStyleLabelComponent>().ToList()) world.RemoveEntity(old);
                world.AddComponent(world.CreateEntity(), new DigArtStyleLabelComponent { TimeLeft = LabelSeconds, Text = $"MINER: {Sprites.DigMinerVariants.Name(next)}   (F5)" });
            }
            _wasMinerDown = minerDown;

            bool styled = DigArtStyles.GetActive(world).UsesStyledRenderer;
            SyncShapeVisibility(world, styled);
            if (styled) HideAimRectangle(world);
            TickLabel(world, deltaTime);
        }

        /// <summary>Hides (or shows again) the rectangles of every actor the styled painter draws.</summary>
        public static void SyncShapeVisibility(World world, bool styled)
        {
            var actors = world.Query<DigPlayerComponent>()
                .Concat(world.Query<DigBatComponent>())
                .Concat(world.Query<DigEnemyComponent>())
                .Concat(world.Query<DigRelicComponent>())
                .Concat(world.Query<DigResourceBarComponent>())
                .Concat(world.Query<DigDepositPointComponent>())
                .Concat(world.Query<DigBombComponent>())
                .Concat(world.Query<DigShopItemComponent>())
                .Concat(world.Query<DigShopkeeperComponent>())
                .Concat(world.Query<DigDecorComponent>())
                .Concat(world.Query<DigLiftComponent>())
                .Concat(world.Query<DigPickupComponent>())
                .Concat(world.Query<DigRescueSpotComponent>())
                .Distinct()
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

            // Drawn by Dig's own HUD (Ui/DigHudRenderer) in the Dig UI style.
            var label = world.CreateEntity();
            world.AddComponent(label, new DigArtStyleLabelComponent { TimeLeft = LabelSeconds, Text = $"ART STYLE: {DigArtStyles.Get(kind).Name}   (F6)" });
        }

        /// <summary>The sprite miner holds its tool and draws its own dig bracket: the plain aim rectangle (written by
        /// DigPlayerSystem every frame, before this system) goes transparent while a styled renderer is active.</summary>
        public static void HideAimRectangle(World world)
        {
            foreach (var e in world.Query<DigAimVisualComponent, RotatedRectComponent>().ToList())
            {
                var rect = world.GetComponent<RotatedRectComponent>(e);
                if (rect.Color.A == 0) continue;
                rect.Color = Color.Transparent;
                world.AddComponent(e, rect);
            }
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
