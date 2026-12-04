using System.Collections.Generic;
using ECS_Base.Mechanics.Economy.Data;

namespace ECS_Base.Mechanics.Economy.Systems
{
    /// <summary>
    /// Turns equipped modifiers into stat values: the prototype supplies the base value of a stat and its catalog,
    /// this applies every active entry's effects on that stat, in catalog order (Add/Multiply/Set).
    /// </summary>
    public static class ModifierApplier
    {
        public static float Resolve(IReadOnlyList<ModifierDefinition> catalog, int activeMask, string statId, float baseValue)
        {
            float value = baseValue;
            for (int i = 0; i < catalog.Count; i++)
            {
                if (!ModifierFlags.Has(activeMask, i)) continue;
                var effects = catalog[i].Effects;
                for (int e = 0; e < effects.Length; e++)
                    if (effects[e].StatId == statId) value = effects[e].ApplyTo(value);
            }
            return value;
        }
    }
}
