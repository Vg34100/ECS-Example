using System.Linq;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Dig.Data;
using ECS_Base.Mechanics.Dig.Presentation;
using ECS_Base.Mechanics.Input;
using Microsoft.Xna.Framework.Input;

namespace ECS_Base.Mechanics.Dig.Systems
{
    /// <summary>
    /// Keeps the world's <see cref="DigFrontStyleComponent"/> in step with the session <see cref="DigFrontPreference"/>,
    /// and (dev builds) F9 cycles the look of the screen being shown (title, hub, shift report) with a short label.
    /// Real time, so it works on every screen.
    /// </summary>
    public sealed class DigFrontStyleSystem : IRealtimeSystem
    {
        private readonly DigFrontPreference _preference;
        private KeyboardState _previous;

        public DigFrontStyleSystem(DigFrontPreference preference)
        {
            _preference = preference ?? new DigFrontPreference();
        }

        public void Update(World world, float deltaTime)
        {
            var want = _preference.ToComponent();
            var have = DigFrontStyles.Get(world);
            if (!world.Query<DigFrontStyleComponent>().Any() || have.Title != want.Title || have.Hub != want.Hub || have.Report != want.Report)
                DigFrontStyles.Set(world, want);

            var keyboard = InputDevices.Keyboard();
            if (DevMode.Enabled && keyboard.IsKeyDown(Keys.F9) && _previous.IsKeyUp(Keys.F9)) Cycle(world, _preference);
            _previous = keyboard;
        }

        /// <summary>Advances the look of the screen being shown (public for tests).</summary>
        public static void Cycle(World world, DigFrontPreference preference)
        {
            DigScreen screen = DigScreen.Title;
            foreach (var e in world.Query<DigScreenComponent>()) { screen = world.GetComponent<DigScreenComponent>(e).Screen; break; }
            string label;
            switch (screen)
            {
                case DigScreen.Title: preference.Title = DigFrontStyles.Next(preference.Title); label = "TITLE " + DigFrontStyles.Name(preference.Title); break;
                case DigScreen.Hub: preference.Hub = DigFrontStyles.Next(preference.Hub); label = "HUB " + DigFrontStyles.Name(preference.Hub); break;
                case DigScreen.Summary: preference.Report = DigFrontStyles.Next(preference.Report); label = "REPORT " + DigFrontStyles.Name(preference.Report); break;
                default: return;
            }
            DigFrontStyles.Set(world, preference.ToComponent());
            DigPresentationSystem.Label(world, label + "   (F9)");
        }
    }
}
