using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.Json;
using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;
using ECS_Base.Mechanics.VectorArena.Systems;

namespace ECS_Base.Mechanics.VectorArena.Balance
{
    /// <summary>
    /// Dumps VECTOR's real balance data to JSON for tools/vector-balance.py, so the math model reads the game's own tables
    /// (nothing copied by hand): weapons with their per-trigger damage and cadence at every upgrade rank, abilities, upgrade
    /// steps, enemies as the spawner builds them (every component's numbers), bosses, VOLTAGE tiers, ships, modes,
    /// evolutions, challenges, meta modules, and the wave director (spawn counts, cadence, role mix by difficulty clock).
    /// </summary>
    public static class ArenaBalanceExport
    {
        public static int Write(string path)
        {
            string full = Path.GetFullPath(path);
            Directory.CreateDirectory(Path.GetDirectoryName(full) ?? ".");
            File.WriteAllText(full, Build());
            Console.WriteLine($"[balance-export] {full}");
            return 0;
        }

        public static string Build()
        {
            using var stream = new MemoryStream();
            using (var w = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
            {
                w.WriteStartObject();
                w.WriteString("game", "VECTOR");
                w.WriteNumber("version", 1);
                Player(w);
                Weapons(w);
                Abilities(w);
                Upgrades(w);
                Enemies(w);
                Bosses(w);
                Voltage(w);
                Table(w, "ships", ArenaShips.All.Cast<object>(), extra: (o, wr) => wr.WriteNumber("healthDelta", ShipHealthDelta(((ArenaShipDefinition)o).Ship)));
                Table(w, "modes", ArenaModes.All.Cast<object>());
                Table(w, "evolutions", ArenaEvolutions.All.Cast<object>());
                Table(w, "challenges", ArenaChallenges.Book.All.Cast<object>());
                w.WriteStartArray("metaModules");
                for (int i = 0; i < ArenaMetaModules.Count; i++)
                {
                    var m = ArenaMetaModules.All[i];
                    w.WriteStartObject();
                    w.WriteNumber("index", i); w.WriteString("kind", m.Kind.ToString()); w.WriteString("name", m.Name);
                    w.WriteString("text", m.Description); w.WriteNumber("price", m.Price); w.WriteNumber("maxRank", m.MaxRank);
                    w.WriteStartArray("effects");
                    foreach (var rank in m.Ranks) WriteValue(w, rank, 0);
                    w.WriteEndArray();
                    w.WriteEndObject();
                }
                w.WriteEndArray();
                Waves(w);
                w.WriteStartObject("tuning");
                foreach (var type in new[] { typeof(ArenaAbilityTuning), typeof(ArenaShotUpgrades), typeof(ArenaShipTuning), typeof(ArenaEvolutionTuning),
                    typeof(ArenaRewriteTuning), typeof(ArenaGrazeTuning), typeof(ArenaWreckageTuning), typeof(ArenaHealthDropTuning), typeof(ArenaHookTuning),
                    typeof(ArenaWeaponSystem), typeof(ArenaProgressionSystem), typeof(ArenaVoltage), typeof(ArenaEnemyRecipes), typeof(ArenaLoadouts) })
                {
                    w.WritePropertyName(type.Name);
                    Constants(w, type);
                }
                w.WriteEndObject();
                w.WriteEndObject();
            }
            return Encoding.UTF8.GetString(stream.ToArray());
        }

        private static float ShipHealthDelta(ArenaShip ship)
        {
            var world = new World();
            var player = world.CreateEntity();
            world.AddComponent(player, new StatsComponent(10f));
            ArenaShips.Apply(world, player, ship);
            return world.GetComponent<StatsComponent>(player).MaxHealth - 10f;
        }

        private static void Player(Utf8JsonWriter w)
        {
            var dash = new ArenaDashComponent();
            var weapon = new ArenaWeaponComponent();
            w.WriteStartObject("player");
            w.WriteNumber("maxHealth", 10f); w.WriteNumber("moveSpeed", 155f); w.WriteNumber("hitInvulnerable", .65f);
            w.WriteNumber("dashCooldown", .65f); w.WriteNumber("size", 28f);
            w.WritePropertyName("dash"); WriteValue(w, dash, 0);
            w.WritePropertyName("weapon"); WriteValue(w, weapon, 0);
            w.WriteNumber("xpFirstLevel", 6); w.WriteNumber("xpPerLevel", 3);
            w.WriteNumber("contactDamage", ArenaCombatSystem.ContactDamage(ArenaEnemyRole.Chaser, false));
            w.WriteNumber("contactDamageTankOrBoss", ArenaCombatSystem.ContactDamage(ArenaEnemyRole.Tank, false));
            w.WriteEndObject();
        }

        private static void Weapons(Utf8JsonWriter w)
        {
            w.WriteStartArray("weapons");
            foreach (ArenaLoadoutWeapon id in Enum.GetValues(typeof(ArenaLoadoutWeapon)))
            {
                var d = ArenaLoadouts.Weapon(id);
                string kind = id == ArenaLoadoutWeapon.Pulse ? "pulse" : id == ArenaLoadoutWeapon.MineLayer ? "mine" : d.IsRay ? "ray" : "projectile";
                w.WriteStartObject();
                w.WriteString("id", id.ToString()); w.WriteString("name", d.Name); w.WriteString("kind", kind); w.WriteString("text", d.Description);
                w.WriteNumber("cooldown", d.Cooldown); w.WriteNumber("damage", d.Damage); w.WriteNumber("speed", d.Speed); w.WriteNumber("lifetime", d.Lifetime);
                w.WriteNumber("projectiles", d.Projectiles); w.WriteNumber("spread", d.Spread); w.WriteNumber("pierces", d.Pierces);
                w.WriteNumber("range", kind == "ray" ? (id == ArenaLoadoutWeapon.Lance ? ArenaWeaponSystem.LanceRange : ArenaWeaponSystem.RayRange)
                    : kind == "pulse" ? ArenaWeaponSystem.PulseRadius : kind == "mine" ? ArenaWeaponSystem.MineRadius : d.Speed * d.Lifetime);
                w.WriteNumber("burst", id == ArenaLoadoutWeapon.BurstShot ? ArenaLoadouts.BurstCount : 1);
                w.WriteBoolean("starter", ArenaChallenges.IsStarter(id));
                // Per-round damage at PowerShot ranks 0..4 and trigger cooldown at RapidFire ranks 0..4 (the weapon system's own formulas).
                w.WriteStartArray("damageByPowerRank");
                for (int rank = 0; rank <= 4; rank++)
                {
                    float projectileDamage = ArenaWeaponSystem.BaseProjectileDamage + rank * ArenaProgressionSystem.PowerShotStep;
                    float share = kind == "ray" ? ArenaWeaponSystem.RayDamageShare : kind == "projectile" ? ArenaWeaponSystem.ProjectileDamageShare : ArenaWeaponSystem.AreaDamageShare;
                    w.WriteNumberValue(kind == "projectile" ? ArenaWeaponSystem.ShotDamage(d, projectileDamage) : d.Damage + projectileDamage * share);
                }
                w.WriteEndArray();
                w.WriteStartArray("cooldownByFireRank");
                for (int rank = 0; rank <= 4; rank++) w.WriteNumberValue(ArenaWeaponSystem.FireCooldown(d, rank));
                w.WriteEndArray();
                w.WriteEndObject();
            }
            w.WriteEndArray();
        }

        private static void Abilities(Utf8JsonWriter w)
        {
            w.WriteStartArray("abilities");
            foreach (ArenaLoadoutAbility id in Enum.GetValues(typeof(ArenaLoadoutAbility)))
            {
                var d = ArenaLoadouts.Ability(id);
                w.WriteStartObject();
                w.WriteString("id", id.ToString()); w.WriteString("name", d.Name); w.WriteString("text", d.Description); w.WriteNumber("cooldown", d.Cooldown);
                w.WriteBoolean("starter", ArenaChallenges.IsStarter(id));
                w.WriteEndObject();
            }
            w.WriteEndArray();
        }

        private static void Upgrades(Utf8JsonWriter w)
        {
            w.WriteStartArray("upgrades");
            foreach (ArenaUpgradeKind id in Enum.GetValues(typeof(ArenaUpgradeKind)))
            {
                w.WriteStartObject();
                w.WriteString("id", id.ToString()); w.WriteString("name", ArenaProgressionSystem.UpgradeName(id)); w.WriteString("text", ArenaProgressionSystem.UpgradeDescription(id));
                w.WriteNumber("maxRank", ArenaProgressionSystem.UpgradeMaxRank(id)); w.WriteBoolean("rare", ArenaProgressionSystem.IsRareUpgrade(id));
                w.WriteNumber("weight", ArenaProgressionSystem.UpgradeWeight(id));
                // Offer filter (ArenaUpgradeRelevance): which weapons/abilities a card needs to be offered at all.
                w.WriteString("needs", Array.IndexOf(ArenaUpgradeRelevance.ProjectileOnly, id) >= 0 ? "projectile weapon"
                    : id == ArenaUpgradeKind.BlastRadius ? "PULSE, MINE LAYER or BOMB" : id == ArenaUpgradeKind.RayCapacitor ? "RAY GUN" : "");
                w.WriteEndObject();
            }
            w.WriteEndArray();
        }

        private static void Enemies(Utf8JsonWriter w)
        {
            w.WriteStartArray("enemies");
            foreach (ArenaEnemyRole role in Enum.GetValues(typeof(ArenaEnemyRole)))
            {
                var d = ArenaArchetypes.Enemy(role);
                var world = new World();
                var enemy = ArenaRunSystem.SpawnEnemyAt(world, role, new Vector2(480, 270));
                w.WriteStartObject();
                w.WriteString("role", role.ToString()); w.WriteNumber("health", d.Health); w.WriteNumber("speed", d.Speed);
                w.WriteNumber("range", d.PreferredRange); w.WriteNumber("size", d.Size.X);
                w.WriteNumber("contactDamage", ArenaCombatSystem.ContactDamage(role, false));
                w.WriteStartObject("components");
                foreach (var (type, value) in Components(world, enemy))
                {
                    if (IsVisual(type)) continue;
                    w.WritePropertyName(type.Name);
                    WriteValue(w, value, 0);
                }
                w.WriteEndObject();
                w.WriteEndObject();
            }
            w.WriteEndArray();
        }

        private static bool IsVisual(Type type) => type.Name.Contains("Visual") || type.Name.Contains("Codex") || type.Name.Contains("Flash") || type.Name.Contains("Trail");

        /// <summary>Every component on <paramref name="entity"/> (the World stores them by type).</summary>
        private static IEnumerable<(Type, object)> Components(World world, Entity entity)
        {
            var field = typeof(World).GetFields(BindingFlags.NonPublic | BindingFlags.Instance)
                .FirstOrDefault(f => typeof(IDictionary).IsAssignableFrom(f.FieldType) && f.FieldType.IsGenericType && f.FieldType.GetGenericArguments()[0] == typeof(Type));
            if (field?.GetValue(world) is not IDictionary byType) yield break;
            foreach (DictionaryEntry entry in byType)
                if (entry.Value is IDictionary byEntity && byEntity.Contains(entity.Id))
                    yield return ((Type)entry.Key, byEntity[entity.Id]);
        }

        private static void Bosses(Utf8JsonWriter w)
        {
            w.WriteStartArray("bosses");
            foreach (ArenaBossKind kind in Enum.GetValues(typeof(ArenaBossKind)))
            {
                var d = ArenaBossArchetypes.Boss(kind);
                w.WriteStartObject();
                w.WriteString("kind", kind.ToString()); w.WriteString("name", d.Name); w.WriteNumber("health", d.Health);
                w.WriteNumber("speed", d.Speed); w.WriteNumber("size", d.Size.X);
                w.WriteEndObject();
            }
            w.WriteEndArray();
        }

        private static void Voltage(Utf8JsonWriter w)
        {
            w.WriteStartArray("voltage");
            for (int tier = 1; tier <= ArenaVoltage.MaxTier; tier++)
            {
                var t = ArenaVoltage.Ladder.Tier(tier);
                w.WriteStartObject();
                w.WriteNumber("tier", tier); w.WriteString("name", t.Name); w.WriteString("text", t.Text);
                w.WriteNumber("reward", ArenaVoltage.Ladder.RewardMultiplier(tier));
                w.WriteStartArray("effects");
                foreach (var e in t.Effects)
                {
                    w.WriteStartObject(); w.WriteString("stat", e.StatId); w.WriteString("op", e.Op.ToString()); w.WriteNumber("value", e.Value); w.WriteEndObject();
                }
                w.WriteEndArray();
                w.WriteEndObject();
            }
            w.WriteEndArray();
        }

        /// <summary>Wave sizes and cadence (ArenaRunSystem's formulas) and the role mix by difficulty clock (ArenaRules.PickEnemyRole).</summary>
        private static void Waves(Utf8JsonWriter w)
        {
            w.WriteStartObject("waves");
            w.WriteString("spawnCount", "4 + 2 * wave (x VOLTAGE wave-size, x mode wave size)");
            w.WriteString("spawnInterval", "clamp(0.52 - 0.012 * wave, 0.18, 0.52) s");
            w.WriteString("difficultyClock", "run seconds + 8 * wave");
            w.WriteNumber("intermission", 1.25f);
            w.WriteStartArray("byWave");
            for (int wave = 1; wave <= 60; wave++)
            {
                w.WriteStartObject();
                w.WriteNumber("wave", wave); w.WriteNumber("spawns", 4 + wave * 2);
                w.WriteNumber("interval", MathHelper.Clamp(0.52f - wave * 0.012f, 0.18f, 0.52f));
                w.WriteNumber("boss", wave % 5 == 0 ? 1 : 0);
                w.WriteEndObject();
            }
            w.WriteEndArray();
            w.WriteStartArray("roleMix");
            for (int clock = 0; clock <= 600; clock += 10)
            {
                var counts = new Dictionary<ArenaEnemyRole, int>();
                const int samples = 2000;
                for (int i = 0; i < samples; i++)
                {
                    var role = ArenaRules.PickEnemyRole(clock, (i + .5f) / samples);
                    counts[role] = counts.TryGetValue(role, out int c) ? c + 1 : 1;
                }
                w.WriteStartObject();
                w.WriteNumber("clock", clock);
                w.WriteStartObject("mix");
                foreach (var pair in counts.OrderBy(p => p.Key)) w.WriteNumber(pair.Key.ToString(), pair.Value / (float)samples);
                w.WriteEndObject();
                w.WriteEndObject();
            }
            w.WriteEndArray();
            w.WriteEndObject();
        }

        private static void Table(Utf8JsonWriter w, string name, IEnumerable<object> rows, Action<object, Utf8JsonWriter> extra = null)
        {
            w.WriteStartArray(name);
            foreach (var row in rows)
            {
                if (extra == null) { WriteValue(w, row, 0); continue; }
                w.WriteStartObject();
                WriteMembers(w, row, 1);
                extra(row, w);
                w.WriteEndObject();
            }
            w.WriteEndArray();
        }

        /// <summary>Public and internal constants / static readonly numbers and arrays of a tuning class.</summary>
        private static void Constants(Utf8JsonWriter w, Type type)
        {
            w.WriteStartObject();
            foreach (var f in type.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static))
            {
                if (f.Name.Contains("<") || !(f.IsLiteral || f.IsInitOnly)) continue;
                object value = f.IsLiteral ? f.GetRawConstantValue() : f.GetValue(null);
                if (value == null || !IsSimple(value.GetType()) && !(value is Array arr && IsSimple(arr.GetType().GetElementType()))) continue;
                w.WritePropertyName(f.Name);
                WriteValue(w, value, 0);
            }
            w.WriteEndObject();
        }

        private static bool IsSimple(Type t) => t.IsPrimitive || t == typeof(string) || t.IsEnum || t == typeof(decimal);

        /// <summary>Plain reflection serializer: numbers, strings, enums, arrays, vectors, and objects' public fields/properties (colors and delegates skipped).</summary>
        private static void WriteValue(Utf8JsonWriter w, object value, int depth)
        {
            switch (value)
            {
                case null: w.WriteNullValue(); return;
                case string s: w.WriteStringValue(s); return;
                case bool b: w.WriteBooleanValue(b); return;
                case float f: w.WriteNumberValue(float.IsFinite(f) ? f : 0f); return;
                case double d: w.WriteNumberValue(double.IsFinite(d) ? d : 0d); return;
                case int i: w.WriteNumberValue(i); return;
                case long l: w.WriteNumberValue(l); return;
                case Enum e: w.WriteStringValue(e.ToString()); return;
                case Vector2 v: w.WriteStartArray(); w.WriteNumberValue(v.X); w.WriteNumberValue(v.Y); w.WriteEndArray(); return;
                case Color: w.WriteNullValue(); return;
                case Delegate: w.WriteStringValue("(code)"); return;
            }
            var type = value.GetType();
            if (type.IsPrimitive) { w.WriteStringValue(Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture)); return; }
            if (value is IEnumerable list && depth < 4)
            {
                w.WriteStartArray();
                foreach (var item in list) WriteValue(w, item, depth + 1);
                w.WriteEndArray();
                return;
            }
            if (depth >= 4) { w.WriteStringValue(type.Name); return; }
            w.WriteStartObject();
            WriteMembers(w, value, depth + 1);
            w.WriteEndObject();
        }

        private static void WriteMembers(Utf8JsonWriter w, object value, int depth)
        {
            var type = value.GetType();
            var seen = new HashSet<string>();
            foreach (var f in type.GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                if (!seen.Add(f.Name)) continue;
                w.WritePropertyName(f.Name);
                WriteValue(w, f.GetValue(value), depth);
            }
            foreach (var p in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                if (!p.CanRead || p.GetIndexParameters().Length > 0 || !seen.Add(p.Name) || p.Name == "EqualityContract") continue;
                object v;
                try { v = p.GetValue(value); } catch { continue; }
                w.WritePropertyName(p.Name);
                WriteValue(w, v, depth);
            }
        }
    }
}
