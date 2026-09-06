using System;
using Microsoft.Xna.Framework.Input;

namespace ECS_Base.Mechanics.VectorArena.Data
{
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
        public float MusicVolume { get; set; } = 0.70f;
        public bool Muted { get; set; } = false;

        // Display / CRT
        public bool FiltersEnabled { get; set; } = true;
        public bool ReducedFlashing { get; set; } = false;
        public float UiScale { get; set; } = 1.0f;
        public float CrtCurvature { get; set; } = 0.012f;
        public float ChromaticOffset { get; set; } = 0.75f;
        public float VignetteStrength { get; set; } = 0.18f;

        // Controls
        public VectorControlBindings KeyBindings { get; set; } = new VectorControlBindings();
    }
}
