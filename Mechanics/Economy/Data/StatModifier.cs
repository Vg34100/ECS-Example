using System;

namespace ECS_Base.Mechanics.Economy.Data
{
    public enum StatModifierOp { Add, Multiply, Set }

    /// <summary>One effect on one named stat. Stat ids are chosen by the prototype.</summary>
    public readonly struct StatModifier
    {
        public readonly string StatId;
        public readonly StatModifierOp Op;
        public readonly float Value;

        public StatModifier(string statId, StatModifierOp op, float value) { StatId = statId; Op = op; Value = value; }

        public static StatModifier Add(string statId, float value) => new(statId, StatModifierOp.Add, value);
        public static StatModifier Multiply(string statId, float value) => new(statId, StatModifierOp.Multiply, value);
        public static StatModifier Set(string statId, float value) => new(statId, StatModifierOp.Set, value);

        public float ApplyTo(float value) => Op switch
        {
            StatModifierOp.Add => value + Value,
            StatModifierOp.Multiply => value * Value,
            StatModifierOp.Set => Value,
            _ => throw new ArgumentOutOfRangeException(nameof(Op))
        };
    }

    /// <summary>An equippable modifier: an id plus the stat effects it has while active.</summary>
    public sealed class ModifierDefinition
    {
        public string Id { get; }
        public StatModifier[] Effects { get; }

        public ModifierDefinition(string id, params StatModifier[] effects) { Id = id; Effects = effects ?? Array.Empty<StatModifier>(); }
    }
}
