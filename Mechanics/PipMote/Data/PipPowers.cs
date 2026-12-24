using ECS_Base.Mechanics.SideScroller.Components;
using ECS_Base.Mechanics.SideScroller.Systems;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.PipMote.Data
{
    /// <summary>Pip's power-ups (one at a time). Value = save / level-text index: only append.</summary>
    public enum PipPower : byte { None, Cape, Burr, Helm, Firefly }

    /// <summary>One power-up as data: name, one-line text, colors and what it changes.</summary>
    public sealed class PipPowerInfo
    {
        public PipPower Power;
        public string Name = "";
        public string Text = "";
        public Color Main, Accent;
        /// <summary>Hits it takes before it pops off (the helm takes two).</summary>
        public int Hits = 1;
    }

    /// <summary>
    /// The four power-ups and their numbers. CAPE = the shared glide add-on, BURR = the shared climb add-on (no stamina
    /// limit), HELM = head-butt nut blocks, FIREFLY = big light, lanterns by touch, glowcaps solid. Every power-up takes a
    /// hit instead of a heart; the dropped power-up can be grabbed back for <see cref="DropGrabTime"/> seconds.
    /// </summary>
    public static class PipPowers
    {
        public static readonly PipPowerInfo[] All =
        {
            new PipPowerInfo { Power = PipPower.None, Name = "", Text = "" },
            new PipPowerInfo { Power = PipPower.Cape, Name = "THISTLE CAPE", Text = "Hold jump in the air to float.", Main = new Color(236, 226, 250), Accent = new Color(190, 130, 220) },
            new PipPowerInfo { Power = PipPower.Burr, Name = "BURR COAT", Text = "Hold toward a wall to grab it. Climb with up.", Main = new Color(150, 110, 60), Accent = new Color(214, 180, 90) },
            new PipPowerInfo { Power = PipPower.Helm, Name = "ACORN HELM", Text = "Head-butt nut blocks to break them.", Main = new Color(176, 116, 56), Accent = new Color(110, 160, 70), Hits = 2 },
            new PipPowerInfo { Power = PipPower.Firefly, Name = "FIREFLY", Text = "You glow. Glowcaps light up and hold you.", Main = new Color(250, 240, 120), Accent = new Color(150, 230, 120) },
        };

        public static PipPowerInfo Info(PipPower p) => All[(int)p];

        /// <summary>A dropped power-up can be grabbed again for this long, then it fades.</summary>
        public const float DropGrabTime = 2.5f;
        /// <summary>A pedestal grows its power-up back this long after it was taken.</summary>
        public const float PedestalRegrow = 3f;
        /// <summary>A hit seed pod grows back this long after (only if Pip is not inside it).</summary>
        public const float PodRegrow = 10f;
        public const float FireflyLight = 150f;

        /// <summary>THISTLE CAPE: the shared glide, a little slower and floatier than HIGHPINE's.</summary>
        public static SideGlideComponent Cape => new SideGlideComponent { FallSpeed = 46f, Speed = 125f, UpdraftAcceleration = 1000f, UpdraftMaxRise = 170f };

        /// <summary>BURR COAT: the shared climb with no stamina use (hang and climb as long as you like).</summary>
        public static SideClimbComponent Burr
        {
            get
            {
                var c = SideClimbComponent.Default;
                c.StaminaPerSecond = 0f;
                c.ClimbSpeed = 80f;
                c.JumpX = 150f;
                c.JumpY = 300f;
                return c;
            }
        }

        /// <summary>Pip's move add-ons with <paramref name="power"/> (the solver and the hero use the same set).</summary>
        public static SideMoveSet MoveSet(PipPower power)
        {
            var set = PipTuning.MoveSet;
            if (power == PipPower.Cape) set.Glide = Cape;
            if (power == PipPower.Burr) set.Climb = Burr;
            return set;
        }

        /// <summary>Level text: pedestal characters and seed-pod characters per power-up.</summary>
        public static PipPower PedestalOf(char ch) => ch switch { 'C' => PipPower.Cape, 'U' => PipPower.Burr, 'A' => PipPower.Helm, 'Y' => PipPower.Firefly, _ => PipPower.None };
        public static PipPower PodOf(char ch) => ch switch { '5' => PipPower.Cape, '6' => PipPower.Burr, '7' => PipPower.Helm, '8' => PipPower.Firefly, _ => PipPower.None };
    }
}
