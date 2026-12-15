using System;
using System.Linq;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Components;

namespace ECS_Base.Mechanics.Dig.Data
{
    /// <summary>
    /// The three looks being tried for Dig's front screens (title, start-shift hub, shift report, inmate record),
    /// one direction each, so a whole look can be picked (2026-12-15, pick pending):
    /// A = PAINTED: a hand-drawn cutaway of the prison mine (Content/Dig/Art/title.png) under riveted steel plates;
    /// the inmate record is a stamped steel ID plate with the mugshot.
    /// B = TERMINAL: the prison's amber computer terminal (a machine bezel, phosphor text, no paper anywhere).
    /// C = CUTAWAY: a big bold logo on black and a framed, slowly scrolling cutaway of the real shaft (fixed zoom,
    /// never wheel-zoomable); the inmate record is one row of big numbers.
    /// </summary>
    public enum DigFrontStyle { A = 0, B = 1, C = 2 }

    /// <summary>The front-screen looks of a world (one entity; missing = all A). Kept in step with the session
    /// <see cref="DigFrontPreference"/> by <c>DigFrontStyleSystem</c>.</summary>
    public struct DigFrontStyleComponent
    {
        public DigFrontStyle Title;
        public DigFrontStyle Hub;
        public DigFrontStyle Report;
    }

    /// <summary>Session choices (scenario keys title:/hubstyle:/report:, dev key F9 on the screen being shown), kept
    /// by the config across Dig's per-screen world rebuilds.</summary>
    public sealed class DigFrontPreference
    {
        public DigFrontStyle Title = DigFrontStyles.Default;
        public DigFrontStyle Hub = DigFrontStyles.Default;
        public DigFrontStyle Report = DigFrontStyles.Default;

        /// <summary>Reads title:A|B|C, hubstyle:A|B|C (alias shop:) and report:A|B|C from a '/'-separated scenario string.</summary>
        public void ApplyScenario(string scenario)
        {
            if (string.IsNullOrWhiteSpace(scenario)) return;
            foreach (var raw in scenario.Split('/', StringSplitOptions.RemoveEmptyEntries))
            {
                var kv = raw.Split(':', 2);
                if (kv.Length < 2 || !DigFrontStyles.TryParse(kv[1], out var style)) continue;
                switch (kv[0].Trim().ToLowerInvariant())
                {
                    case "title": Title = style; break;
                    case "hubstyle":
                    case "shop": Hub = style; break; // the workshop shop is the hub's main panel: one look for both
                    case "report": Report = style; break;
                }
            }
        }

        public DigFrontStyleComponent ToComponent() => new DigFrontStyleComponent { Title = Title, Hub = Hub, Report = Report };
    }

    public static class DigFrontStyles
    {
        public const DigFrontStyle Default = DigFrontStyle.A;

        public static DigFrontStyleComponent Get(World world)
        {
            if (world != null)
                foreach (var e in world.Query<DigFrontStyleComponent>())
                    return world.GetComponent<DigFrontStyleComponent>(e);
            return new DigFrontStyleComponent { Title = Default, Hub = Default, Report = Default };
        }

        public static void Set(World world, DigFrontStyleComponent value)
        {
            foreach (var e in world.Query<DigFrontStyleComponent>())
            {
                world.AddComponent(e, value);
                return;
            }
            world.AddComponent(world.CreateEntity(), value);
        }

        /// <summary>The look of <paramref name="screen"/> (Summary = the shift report; other screens use A).</summary>
        public static DigFrontStyle For(World world, DigScreen screen)
        {
            var s = Get(world);
            return screen switch
            {
                DigScreen.Title => s.Title,
                DigScreen.Hub => s.Hub,
                DigScreen.Summary => s.Report,
                _ => Default,
            };
        }

        public static bool TryParse(string value, out DigFrontStyle style)
        {
            style = Default;
            if (string.IsNullOrWhiteSpace(value)) return false;
            return Enum.TryParse(value.Trim(), true, out style) && Enum.IsDefined(typeof(DigFrontStyle), style);
        }

        public static DigFrontStyle Next(DigFrontStyle style) => (DigFrontStyle)(((int)style + 1) % 3);

        public static string Name(DigFrontStyle style) => style switch
        {
            DigFrontStyle.B => "B: TERMINAL",
            DigFrontStyle.C => "C: CUTAWAY",
            _ => "A: PAINTED",
        };

        /// <summary>The title's framed cutaway window (style C): the live shaft shows only inside it.</summary>
        public static readonly Microsoft.Xna.Framework.Rectangle CutawayWindow = new Microsoft.Xna.Framework.Rectangle(724, 40, 500, 640);

        /// <summary>Zoom of the title cutaway (whole step: crisp pixels).</summary>
        public const float CutawayZoom = 3f;

        /// <summary>Title cutaway scroll speed (map pixels per second); it eases down the shaft and back up.</summary>
        public const float CutawaySpeed = 14f;
    }

    /// <summary>
    /// Whether the start-shift hub has anything for the player to do. When it doesn't (a fresh save: no iron, nothing
    /// licensed to buy, no tunneller, no shortcuts, no warden cards), PLAY and the shift report go straight into the
    /// next shift instead of showing an empty hub. Defined from the save's data (upgrades, licenses, shortcuts,
    /// milestone cards), never from a run count.
    /// </summary>
    public static class DigHubAgenda
    {
        public static bool HasSomethingToDo(DigMetaState meta)
        {
            if (meta == null) return false;
            if (meta.SentenceServed) return true;
            if (meta.PendingCards != null && meta.PendingCards.Count > 0) return true; // warden cards to read
            if (DigShortcuts.Open(meta) || meta.Shortcuts > 0) return true;            // tunneller / start-at choice
            return DigUpgrades.All.Any(u => CanBuy(meta, u));
        }

        /// <summary>A licensed, not maxed upgrade the bank can pay for now.</summary>
        public static bool CanBuy(DigMetaState meta, DigUpgrade upgrade)
        {
            if (!DigLicenses.Has(meta, upgrade.License)) return false;
            int cost = DigRunRules.NextCost(meta, upgrade);
            if (cost < 0) return false;
            return upgrade.Currency == DigCurrency.Iron ? meta.Iron >= cost : meta.Relics >= cost;
        }

        /// <summary>First ever shift (nothing banked or worked yet): PLAY shows the short intake card first.</summary>
        public static bool IsFirstShift(DigMetaState meta) => meta != null && meta.Runs == 0 && meta.LastRun == null;
    }
}
