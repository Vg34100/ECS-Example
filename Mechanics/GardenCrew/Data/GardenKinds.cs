using System;
using ECS_Base.Mechanics.Squad.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.GardenCrew.Data
{
    /// <summary>Helper types (stored as ints in the shared squad mechanic and in saves: never reorder).</summary>
    public enum HelperKind { Carrier = 0, Golem = 1, Fairy = 2, Ranger = 3, Cotton = 4, Scout = 5 }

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
        /// <summary>Strikes from range instead of latching on (null = latches).</summary>
        public SquadRangedComponent? Ranged;
        /// <summary>
        /// Placed in the garden today (cocoons, banners, HUD). The round-4 helpers are built (model, recipe, job) but wait for
        /// the larger areas: they only appear in the lab scenario until this is true.
        /// </summary>
        public bool InGarden = true;
    }

    /// <summary>The helper types of GARDEN CREW. Numbers here, behavior in the shared Squad mechanic.</summary>
    public static class GardenKinds
    {
        public const int Count = 6;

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
            Job = "Light dark ground. Carry pollen and spores home: they hatch more fairies.",
            Color = new Color(132, 218, 98),
            Accent = new Color(232, 255, 170),
            Abilities = new SquadAbilitiesComponent
            {
                Abilities = SquadAbility.Attack | SquadAbility.Light | SquadAbility.Fly | SquadAbility.Carry,
                MoveSpeed = 5.2f, CarryStrength = 1f, PressWeight = 0f, AttackDamagePerSecond = 1.4f, WorkRate = 1f,
                Radius = .2f, ThrowRangeScale = 1.25f, ThrowAirTime = 1.35f,
                CarryOnlyMatching = true, // only airy loot (pollen, spores): nobody else can lift it
            },
        };

        /// <summary>RED HELPER: a ranger. Thrown far, it stops short and pelts its target with pebbles; hits fliers too.</summary>
        public static readonly HelperRecipe Ranger = new HelperRecipe
        {
            Kind = HelperKind.Ranger,
            Name = "RED HELPER",
            Plural = "RED HELPERS",
            Job = "Thrown far. Strikes from range, even things in the air.",
            Color = new Color(226, 74, 58),
            Accent = new Color(255, 196, 92),
            Abilities = new SquadAbilitiesComponent
            {
                Abilities = SquadAbility.Carry | SquadAbility.Attack | SquadAbility.Press | SquadAbility.Reach,
                MoveSpeed = 4.8f, CarryStrength = 1f, PressWeight = 1f, AttackDamagePerSecond = 0f, WorkRate = 0f,
                Radius = .24f, ThrowRangeScale = 1.6f, ThrowAirTime = 1.1f,
            },
            Ranged = new SquadRangedComponent(range: 5f, interval: .7f, damage: 1.6f),
            InGarden = false,
        };

        /// <summary>COTTON HELPER: floats (crosses ditches and water), soaks up puddles, glides far when thrown. Can't fight.</summary>
        public static readonly HelperRecipe Cotton = new HelperRecipe
        {
            Kind = HelperKind.Cotton,
            Name = "COTTON HELPER",
            Plural = "COTTON HELPERS",
            Job = "Floats over gaps and water. Soaks up puddles.",
            Color = new Color(246, 240, 226),
            Accent = new Color(250, 214, 88),
            Abilities = new SquadAbilitiesComponent
            {
                Abilities = SquadAbility.Carry | SquadAbility.Press | SquadAbility.Fly | SquadAbility.Soak,
                MoveSpeed = 3.9f, CarryStrength = 1f, PressWeight = .5f, AttackDamagePerSecond = 0f, WorkRate = 1f,
                Radius = .26f, ThrowRangeScale = 1.35f, ThrowAirTime = 1.7f,
            },
            InGarden = false,
        };

        /// <summary>LEAF SCOUT: quick, digs up buried things, marks what it passes on the map.</summary>
        public static readonly HelperRecipe Scout = new HelperRecipe
        {
            Kind = HelperKind.Scout,
            Name = "LEAF SCOUT",
            Plural = "LEAF SCOUTS",
            Job = "Quick. Digs up buried things and marks finds on the map.",
            Color = new Color(110, 176, 64),
            Accent = new Color(186, 140, 90),
            Abilities = new SquadAbilitiesComponent
            {
                Abilities = SquadAbility.Carry | SquadAbility.Attack | SquadAbility.Press | SquadAbility.Dig,
                MoveSpeed = 6.4f, CarryStrength = 1f, PressWeight = 1f, AttackDamagePerSecond = 1.6f, WorkRate = 1.2f,
                Radius = .24f, ThrowRangeScale = 1.1f, ThrowAirTime = 1f,
            },
            InGarden = false,
        };

        public static readonly HelperRecipe[] All = { Carrier, Golem, Fairy, Ranger, Cotton, Scout };

        public static HelperRecipe Of(HelperKind kind) => kind switch
        {
            HelperKind.Golem => Golem,
            HelperKind.Fairy => Fairy,
            HelperKind.Ranger => Ranger,
            HelperKind.Cotton => Cotton,
            HelperKind.Scout => Scout,
            _ => Carrier,
        };

        public static HelperRecipe Of(int kind) => Of((HelperKind)Math.Clamp(kind, 0, Count - 1));

        public static Color ColorOf(int kind) => Of(kind).Color;
    }
}
