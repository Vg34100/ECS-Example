using System;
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
    /// <summary>
    /// Deliveries: food at the nest hatches cocoons of the type that carried it (over the field cap they go straight
    /// into the nest), treasures and dial pieces are kept (the fourth dial piece wins), twigs build the bridge.
    /// </summary>
    public class GardenNestSystem
    {
        private readonly GardenSession _session;
        private float _winTimer = -1f;

        public GardenNestSystem(GardenSession session) { _session = session; }

        public void Update(World world, float deltaTime)
        {
            if (GardenFlow.IsSuspended(world)) return;
            foreach (var ev in SquadRules.Events(world).Where(x => x.Type == SquadEventType.Delivered).ToList())
            {
                if (!world.TryGetEntity(ev.SubjectId, out var item)) continue;
                bool toNest = world.TryGetEntity(ev.OtherId, out var dest) && world.HasComponent<NestComponent>(dest);
                if (world.TryGetComponent<TreasureComponent>(item, out var treasure) && toNest)
                {
                    BringHome(world, treasure.TreasureId, ev.Position);
                    world.RemoveEntity(item);
                }
                else if (world.TryGetComponent<LootComponent>(item, out var loot))
                {
                    if (toNest && loot.Value > 0) Hatch(world, ev.Kind < 0 ? HelperKind.Carrier : (HelperKind)ev.Kind, GardenRules.CocoonsFor(loot.Value));
                    if (toNest) { _session.Report.LootDelivered += loot.Value; GardenFeedback.Delivered(world, ev.Position, false); }
                    world.RemoveEntity(item);
                }
                if (toNest)
                    foreach (var n in world.Query<NestComponent>().ToList()) world.AddComponent(n, new NestComponent { Pulse = 1f });
            }

            foreach (var n in world.Query<NestComponent>().ToList())
            {
                var nest = world.GetComponent<NestComponent>(n);
                if (nest.Pulse > 0f) { nest.Pulse = MathF.Max(0f, nest.Pulse - deltaTime * 1.5f); world.AddComponent(n, nest); }
            }

            if (_winTimer >= 0f)
            {
                _winTimer -= deltaTime;
                if (_winTimer < 0f) GardenFlow.Set(world, GardenScreen.Win);
            }
        }

        private void BringHome(World world, int id, Vector3 at)
        {
            var def = GardenTreasures.Get(id);
            if (def == null || _session.Progress.HasTreasure(id)) return;
            _session.Progress.AddTreasure(id);
            _session.Report.Found.Add(def.Name);
            GardenFeedback.Delivered(world, at, true);
            if (def.IsDialPiece)
            {
                int pieces = _session.Progress.DialPieces;
                _session.Banner(def.Name, $"Dial pieces home: {pieces} of {GardenTreasures.DialPieces}", def.Color, 5f);
                if (pieces >= GardenTreasures.DialPieces && !_session.Progress.Complete)
                {
                    _session.Progress.Complete = true;
                    _session.Progress.DaysToComplete = _session.Progress.Day;
                    _session.Progress.TotalBorn += _session.Report.Born; // the day never ends: count today's helpers now
                    _session.Report.Born = 0;
                    _winTimer = 3f;
                }
            }
            else _session.Banner("TREASURE: " + def.Name, $"Treasures found: {_session.Progress.TreasuresFound} of {GardenTreasures.TreasureCount}", def.Color, 4.5f);
        }

        /// <summary>Plants <paramref name="count"/> cocoons round the nest (field cap permitting; the rest go into the nest).</summary>
        public void Hatch(World world, HelperKind kind, int count)
        {
            if (!_session.Progress.IsUnlocked(kind)) kind = HelperKind.Carrier;
            int field = world.GetComponentCount<SquadMemberComponent>() + world.GetComponentCount<CocoonComponent>();
            int existing = world.GetComponentCount<CocoonComponent>();
            for (int i = 0; i < count; i++)
            {
                if (field >= GardenRules.FieldCap) { _session.Progress.Stored[(int)kind]++; GardenNest.Teach(_session); continue; }
                int n = existing + i;
                float a = n * 2.39996f;
                float r = GardenRules.CocoonRingMin + (n % 7) / 7f * (GardenRules.CocoonRingMax - GardenRules.CocoonRingMin);
                var pos = GardenRules.NestPosition + new Vector3(MathF.Cos(a) * r, 0f, MathF.Sin(a) * r);
                GardenLayout.Cocoon(world, kind, pos, wild: false);
                field++;
            }
        }
    }
}
