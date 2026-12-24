using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.GardenCrew.Components;
using ECS_Base.Mechanics.GardenCrew.Data;
using ECS_Base.Mechanics.Rendering3D.Components;
using ECS_Base.Mechanics.Squad.Components;
using ECS_Base.Mechanics.Squad.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.GardenCrew.Systems
{
    /// <summary>One row of the nest panel: a helper type, or an action row.</summary>
    public enum GardenNestRowKind { Helper, SendSquadIn, Close }

    public readonly struct GardenNestRow
    {
        public readonly GardenNestRowKind Kind;
        public readonly int Helper;
        public GardenNestRow(GardenNestRowKind kind, int helper = -1) { Kind = kind; Helper = helper; }
    }

    /// <summary>
    /// The nest at camp: helpers you don't take along wait inside it (<see cref="GardenProgress.Stored"/>, kept from day to
    /// day). Calling helpers out puts them in the squad beside the nest; sending helpers in takes them out of the squad.
    /// The panel rows and both actions live here so the flow system, the HUD and the tests share them.
    /// </summary>
    public static class GardenNest
    {
        /// <summary>Helpers called out by one confirm press on a type row.</summary>
        public const int CallOutBatch = 10;

        public static List<GardenNestRow> Rows(GardenProgress progress)
        {
            var rows = new List<GardenNestRow>();
            for (int k = 0; k < GardenKinds.Count; k++)
                if (k == (int)HelperKind.Carrier || progress.IsUnlocked((HelperKind)k) || progress.Stored[k] > 0) rows.Add(new GardenNestRow(GardenNestRowKind.Helper, k));
            rows.Add(new GardenNestRow(GardenNestRowKind.SendSquadIn));
            rows.Add(new GardenNestRow(GardenNestRowKind.Close));
            return rows;
        }

        public static bool InReach(Vector3 keeper) => SquadRules.DistanceXZ(keeper, GardenRules.NestPosition) <= GardenRules.NestReach;

        public static int StoredTotal(GardenProgress p) => p.Stored.Sum();

        /// <summary>Calls up to <paramref name="count"/> helpers of a type out of the nest into the squad; returns how many came.</summary>
        public static int CallOut(World world, GardenProgress progress, int kind, int count)
        {
            var keeper = world.Query<KeeperComponent>().FirstOrDefault();
            if (keeper == null || kind < 0 || kind >= GardenKinds.Count) return 0;
            int came = 0;
            int followers = SquadRules.CountFollowers(world, keeper.Id);
            int field = world.GetComponentCount<SquadMemberComponent>();
            for (int i = 0; i < count; i++)
            {
                if (progress.Stored[kind] <= 0 || followers >= GardenRules.MaxFollowers || field >= GardenRules.FieldCap) break;
                progress.Stored[kind]--;
                Vector2 s = SquadRules.Sunflower(came, .35f);
                var at = GardenRules.NestPosition + new Vector3(s.X, 0f, 1.3f + s.Y);
                GardenLayout.SpawnHelper(world, keeper.Id, (HelperKind)kind, at, SquadState.Following);
                followers++; field++; came++;
            }
            return came;
        }

        /// <summary>Sends up to <paramref name="count"/> following helpers of a type (-1 = any) into the nest; returns how many went.</summary>
        public static int SendIn(World world, GardenProgress progress, int kind, int count)
        {
            var keeper = world.Query<KeeperComponent>().FirstOrDefault();
            if (keeper == null) return 0;
            int went = 0;
            foreach (var e in world.Query<SquadMemberComponent>().ToList())
            {
                if (went >= count) break;
                var m = world.GetComponent<SquadMemberComponent>(e);
                if (m.LeaderId != keeper.Id || m.State != SquadState.Following || (kind >= 0 && m.Kind != kind)) continue;
                if (m.Kind < 0 || m.Kind >= GardenKinds.Count) continue;
                world.RemoveEntity(e);
                progress.Stored[m.Kind]++;
                went++;
            }
            return went;
        }

        /// <summary>The first time the nest holds helpers: a banner says how to use it (once per save).</summary>
        public static void Teach(GardenSession session)
        {
            var p = session.Progress;
            if (p.Has(GardenFlag.NestTaught) || StoredTotal(p) <= 0) return;
            p.Set(GardenFlag.NestTaught);
            session.Banner("THE NEST", $"{StoredTotal(p)} helpers wait inside. Walk up to the nest and press {GardenControls.NestLabel} to call them out.", new Color(250, 214, 88), 8f);
        }

        /// <summary>Helpers of a type following the keeper right now.</summary>
        public static int InSquad(World world, int kind)
        {
            var keeper = world.Query<KeeperComponent>().FirstOrDefault();
            return keeper == null ? 0 : SquadRules.CountFollowers(world, keeper.Id, kind);
        }
    }
}
