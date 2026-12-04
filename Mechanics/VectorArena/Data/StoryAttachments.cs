using ECS_Base.Mechanics.UI.Components;
using ECS_Base.Mechanics.VectorArena.Story;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.VectorArena.Data
{
    /// <summary>Story Unit Printer attachments (one equipped at a time). Index = bit in UnlockedAttachmentsMask.</summary>
    public static class StoryAttachments
    {
        public const int KineticThruster = 0, ShieldBuffer = 1, MagnetLens = 2, ReflectiveCoil = 3;

        public const float ThrusterSpeed = 25f;
        /// <summary>Magnet Lens: capture rings (pylons, survivor pods) are this much wider and fill this much faster.</summary>
        public const float LensRadiusScale = 1.5f, LensChargeScale = 1.3f;
        /// <summary>Reflective Coil: while dashing, enemy shots within this radius fly back at their owners.</summary>
        public const float CoilRadius = 48f, CoilChance = 1f;

        public static readonly string[] Names = { "KINETIC THRUSTER", "SHIELD BUFFER", "MAGNET LENS", "REFLECTIVE COIL" };
        public static readonly string[] Details =
        {
            "Boost base thrust speed by +25.",
            "Shorten dash recharge cooldown by 30%.",
            "Capture rings (pylons, survivor pods) reach 50% further and sync 30% faster.",
            "Dashing turns enemy shots around: they fly back and hurt hostiles.",
        };
        public static readonly UIPreviewShape[] Shapes = { UIPreviewShape.Triangle, UIPreviewShape.Hexagon, UIPreviewShape.Circle, UIPreviewShape.Diamond };
        public static readonly Color[] Colors = { new Color(130, 220, 255), new Color(115, 170, 255), new Color(255, 215, 115), new Color(180, 120, 240) };

        public static int Count => Names.Length;

        public static bool IsEquipped(ArenaStoryComponent story, int attachment) => story.EquippedAttachment == attachment + 1;
    }
}
