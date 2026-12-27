using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace ECS_Base.Mechanics.Achievements.Data
{
    /// <summary>
    /// One achievement: a stable <see cref="Id"/> (also the platform API name later, so it uses only A-Z, 0-9 and _), a
    /// title and a line of text, a group for lists, and a <see cref="Target"/> (1 = a plain yes/no; more = a counted goal
    /// whose progress shows as pips). <see cref="Secret"/> ones show "???" until earned. The game decides what counts:
    /// progress comes from a function it passes to <see cref="AchievementTracker.Evaluate"/>.
    /// </summary>
    public sealed class AchievementDefinition
    {
        /// <summary>Save key and platform API name: never rename one that shipped.</summary>
        public string Id { get; init; } = "";
        public string Title { get; init; } = "";
        public string Text { get; init; } = "";
        /// <summary>List grouping (e.g. "STORY", "ARCADE").</summary>
        public string Group { get; init; } = "";
        public bool Secret { get; init; }
        public int Target { get; init; } = 1;
    }

    /// <summary>A validated set of achievements (unique, platform-safe ids).</summary>
    public sealed class AchievementBook
    {
        private static readonly Regex IdPattern = new("^[A-Z][A-Z0-9_]{0,63}$", RegexOptions.Compiled);
        private readonly AchievementDefinition[] _all;
        private readonly Dictionary<string, AchievementDefinition> _byId = new();

        public AchievementBook(IEnumerable<AchievementDefinition> achievements)
        {
            _all = achievements.ToArray();
            foreach (var a in _all)
            {
                if (!IsValidId(a.Id)) throw new ArgumentException($"achievement id '{a.Id}' must be A-Z, 0-9 or _ (platform API name)");
                if (!_byId.TryAdd(a.Id, a)) throw new ArgumentException($"achievement id '{a.Id}' is repeated");
                if (a.Target < 1) throw new ArgumentException($"achievement '{a.Id}' needs a target of 1 or more");
            }
        }

        public static bool IsValidId(string id) => !string.IsNullOrEmpty(id) && IdPattern.IsMatch(id);

        public IReadOnlyList<AchievementDefinition> All => _all;
        public int Count => _all.Length;
        public AchievementDefinition Get(string id) => id != null && _byId.TryGetValue(id, out var a) ? a : null;
    }
}
