using System;
using Microsoft.Xna.Framework.Input;

namespace ECS_Base.Mechanics.VectorArena.Data
{
    /// <summary>Legacy single-key bindings (never editable in game). Kept so old files load; superseded by <see cref="VectorSettingsData.Bindings"/>.</summary>
    public class VectorControlBindings
    {
        public Keys MoveUp { get; set; } = Keys.W;
        public Keys MoveDown { get; set; } = Keys.S;
        public Keys MoveLeft { get; set; } = Keys.A;
        public Keys MoveRight { get; set; } = Keys.D;
        public Keys FirePrimary { get; set; } = Keys.Space;
        public Keys FireSecondary { get; set; } = Keys.E;
        public Keys Dash { get; set; } = Keys.LeftShift;
        public Keys Ability { get; set; } = Keys.Q;
        public Keys Pause { get; set; } = Keys.Escape;
    }

    public class VectorSettingsData
    {
        // Audio
        public float MasterVolume { get; set; } = 0.85f;
        public float SfxVolume { get; set; } = 0.90f;
        /// <summary>Settings > Audio > Music Volume (procedural soundtrack, see VectorMusicTracks).</summary>
        public float MusicVolume { get; set; } = 0.70f;
        public bool Muted { get; set; } = false;
        /// <summary>Settings > Audio > Reactive Music (enemy-driven layers and kill notes). Missing in older files = on.</summary>
        public bool ReactiveMusic { get; set; } = true;

        // Display / CRT
        public bool FiltersEnabled { get; set; } = true;
        public bool ReducedFlashing { get; set; } = false;
        /// <summary>Settings > Accessibility > Screen Shake (<see cref="ArenaShakeLevel"/> as a number). Missing in older files:
        /// LOW if Reduced Flashing was on (it used to cut shake to 35%), else NORMAL (<see cref="ArenaFeelSettings.Shake"/>).</summary>
        public int? ScreenShake { get; set; }
        /// <summary>Settings > Accessibility > Rumble (<see cref="ArenaRumbleLevel"/> as a number). Missing in older files = HIGH.</summary>
        public int? Rumble { get; set; }
        public float UiScale { get; set; } = 1.0f;
        public float CrtCurvature { get; set; } = 0.012f;
        public float ChromaticOffset { get; set; } = 0.75f;
        public float VignetteStrength { get; set; } = 0.18f;
        public bool Fullscreen { get; set; } = false;
        /// <summary>Settings > Input > Confine Mouse: keep the cursor in the window during play when windowed (fullscreen always does). Missing in older files = on.</summary>
        public bool ConfineMouse { get; set; } = true;

        // Controls
        /// <summary>Legacy, unused: see <see cref="Bindings"/>.</summary>
        public VectorControlBindings KeyBindings { get; set; } = new VectorControlBindings();
        /// <summary>Rebindable actions (<see cref="VectorControls"/>): action name to two slots ("Key:W", "Mouse:Left", "" = none). Null = defaults.</summary>
        public System.Collections.Generic.Dictionary<string, string[]> Bindings { get; set; }

        // Tutorial
        /// <summary>The Arcade controls tutorial was finished or skipped. Missing in older files = false
        /// (then <c>ArenaTutorial.ShouldAutoStart</c> still only shows it to players who never scored).</summary>
        public bool ArcadeTutorialDone { get; set; } = false;
    }
}
