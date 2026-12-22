using System;
using ECS_Base.Mechanics.Squad.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.GardenCrew.Data
{
    /// <summary>Helper types (stored as ints in the shared squad mechanic and in saves: never reorder).</summary>
    public enum HelperKind { Carrier = 0, Golem = 1, Fairy = 2 }

    /// <summary>A helper type as data: what it can do (shared squad abilities) and how it looks / reads.</summary>
    public sealed class HelperRecipe
    {
        public HelperKind Kind;
        public string Name = string.Empty;
        public string Plural = string.Empty;
        /// <summary>One line for the discovery banner and the HUD.</summary>
        public string Job = string.Empty;
        public Color Color;
        public Color Accent;
        public SquadAbilitiesComponent Abilities;
    }

    /// <summary>The three helper types of GARDEN CREW. Numbers here, behavior in the shared Squad mechanic.</summary>
    public static class GardenKinds
    {
        public const int Count = 3;

        public static readonly HelperRecipe Carrier = new HelperRecipe
        {
            Kind = HelperKind.Carrier,
            Name = "CARRIER BUG",
            Plural = "CARRIER BUGS",
            Job = "Carry loot home. Quick, light, nip at creatures.",
            Color = new Color(72, 150, 232),
            Accent = new Color(245, 214, 86),
            Abilities = new SquadAbilitiesComponent
            {
                Abilities = SquadAbility.Carry | SquadAbility.Attack | SquadAbility.Press,
                MoveSpeed = 4.7f, CarryStrength = 1f, PressWeight = 1f, AttackDamagePerSecond = 2.2f, WorkRate = 0f,
                Radius = .24f, ThrowRangeScale = 1f, ThrowAirTime = 1f,
            },
        };

        public static readonly HelperRecipe Golem = new HelperRecipe
        {
            Kind = HelperKind.Golem,
            Name = "ROCK GOLEM",
            Plural = "ROCK GOLEMS",
            Job = "Break cracked walls, weigh down plates, crack shells.",
            Color = new Color(142, 148, 160),
            Accent = new Color(84, 88, 98),
            Abilities = new SquadAbilitiesComponent
            {
                Abilities = SquadAbility.Carry | SquadAbility.Attack | SquadAbility.Break | SquadAbility.Press | SquadAbility.Heavy,
                MoveSpeed = 3.3f, CarryStrength = 2f, PressWeight = 3f, AttackDamagePerSecond = 4.5f, WorkRate = 1f,
                Radius = .32f, ThrowRangeScale = .7f, ThrowAirTime = .9f,
            },
        };

        public static readonly HelperRecipe Fairy = new HelperRecipe
        {
            Kind = HelperKind.Fairy,
            Name = "LEAF FAIRY",
            Plural = "LEAF FAIRIES",
            Job = "Light lanterns and dark ground. Fly, reach flyers.",
            Color = new Color(132, 218, 98),
            Accent = new Color(232, 255, 170),
            Abilities = new SquadAbilitiesComponent
            {
                Abilities = SquadAbility.Attack | SquadAbility.Light | SquadAbility.Fly,
                MoveSpeed = 5.2f, CarryStrength = 0f, PressWeight = 0f, AttackDamagePerSecond = 1.4f, WorkRate = 1f,
                Radius = .2f, ThrowRangeScale = 1.25f, ThrowAirTime = 1.35f,
            },
        };

        public static HelperRecipe Of(HelperKind kind) => kind switch
        {
            HelperKind.Golem => Golem,
            HelperKind.Fairy => Fairy,
            _ => Carrier,
        };

        public static HelperRecipe Of(int kind) => Of((HelperKind)Math.Clamp(kind, 0, Count - 1));

        public static Color ColorOf(int kind) => Of(kind).Color;
    }
}
