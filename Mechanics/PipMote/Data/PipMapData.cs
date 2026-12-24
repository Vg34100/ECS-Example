namespace ECS_Base.Mechanics.PipMote.Data
{
    /// <summary>
    /// Chapter 1's map rules (the walkable map itself is <see cref="PipOverworld"/>). Requirement keys: a level id = that
    /// level cleared, <c>id*</c> = its secret exit used, <c>a|b</c> = either one, <c>bridge</c> = the seed bridge bought.
    /// </summary>
    public static class PipMapData
    {
        public const string Home = "home", Shop = "shop", Boss = "1-B", Inn = "inn", Bridge = "bridge";

        /// <summary>Secret level id -> the level whose secret exit opens it.</summary>
        public static readonly (string Secret, string From)[] SecretExits = { ("S-1", "1-2"), ("S-2", "1-4"), ("S-3", "1-6") };

        /// <summary>The hidden level behind the waterfall (no secret exit: you find the way in on the map).</summary>
        public const string Hidden = "S-4";

        public static bool IsSecretLevel(string id) => id != null && id.StartsWith("S-");

        /// <summary>Resolves a requirement key (<c>id</c>, <c>id*</c>, <c>a|b</c>) against a save.</summary>
        public static bool Meets(string key, PipSaveData save, bool allOpen = false)
        {
            if (allOpen || key == Home || key == Shop || key == Inn) return true;
            if (key == Bridge) return save.SeedBridge;
            if (key.Contains('|'))
            {
                foreach (var part in key.Split('|')) if (Meets(part, save, allOpen)) return true;
                return false;
            }
            if (key.EndsWith("*"))
            {
                string id = key.Substring(0, key.Length - 1);
                return save.Levels.TryGetValue(id, out var r) && r.SecretExit;
            }
            return save.IsCleared(key);
        }
    }
}
