using System;
using System.Linq;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dialogue.Data;
using ECS_Base.Mechanics.PipMote.Components;
using ECS_Base.Mechanics.PipMote.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.PipMote.Systems
{
    /// <summary>
    /// Mote's speech bubble: a <see cref="BarkQueue"/> (once-per-save keys stored in the save's seen-dialogue list) plus the
    /// game's triggers (level start, midpoint, power-up, faint, flag, boss, things nearby). Never pauses play.
    /// </summary>
    public sealed class PipBarker
    {
        private readonly PipContext _ctx;
        public readonly BarkQueue Queue;
        private int _faints;

        public PipBarker(PipContext ctx)
        {
            _ctx = ctx;
            Queue = new BarkQueue(key => ctx.Save.SeenDialogue.Contains("bark:" + key), key => ctx.Save.SeenDialogue.Add("bark:" + key));
        }

        public Bark Current => Queue.Current;

        public bool Say(Bark bark)
        {
            if (bark == null) return false;
            bool said = Queue.Say(bark);
            if (said) Console.WriteLine($"[pip-talk] {bark.Speaker}: {bark.Text}");
            return said;
        }

        public void LevelStart(string id) { if (PipBarks.LevelStart.TryGetValue(id, out var b)) Say(b); }
        public void Power(PipPower p) => Say(PipBarks.Power(p));
        public void Faint() => Say(PipBarks.Faint[Math.Min(_faints++, PipBarks.Faint.Length - 1)]);
        public void Flag(string levelId, int order, int flagCount)
        {
            // The middle flag of a long level starts its second half: the twist line.
            if (flagCount >= 2 && order == (flagCount + 1) / 2 && PipBarks.Midpoint.TryGetValue(levelId, out var mid)) { Say(mid); return; }
            Say(PipBarks.FlagFirst);
        }
    }

    /// <summary>Ticks the bark queue and looks for things near Pip worth a word (once per level each).</summary>
    public sealed class PipBarkSystem : IRealtimeSystem
    {
        private readonly PipContext _ctx;
        private float _scan;
        public PipBarkSystem(PipContext ctx) { _ctx = ctx; }

        public void Update(World world, float deltaTime)
        {
            var barks = _ctx.Barks;
            if (barks == null) return;
            if (_ctx.Overlay == PipOverlay.None && !_ctx.DialogueOpen) barks.Queue.Update(deltaTime);
            if (_ctx.Suspended(world) || deltaTime <= 0f || _ctx.Autoplay && _ctx.Scenario.Quiet) return;
            _scan -= deltaTime;
            if (_scan > 0f) return;
            _scan = 0.25f;
            var level = _ctx.Level;
            if (level == null || !PipWorld.TryHero(world, out var hero, out var body)) return;
            var h = world.GetComponent<PipHeroComponent>(hero);
            var c = body.Center;
            // Sunstones not found yet within ~6 tiles.
            foreach (var e in world.Query<PipPickupComponent>())
            {
                var p = world.GetComponent<PipPickupComponent>(e);
                if (p.Kind == PipPickupKind.Sunstone && !p.Found && Vector2.Distance(p.Position, c) < PipBadges.Resolve(_ctx.Save.BadgesEquipped, PipBadges.Sense, 96f)) { barks.Say(PipBarks.NearSunstone); return; }
            }
            // Tiles near Pip (5 tiles across, 3 up and down).
            int cx = (int)(c.X / 16), cy = (int)(c.Y / 16);
            for (int y = cy - 3; y <= cy + 3; y++)
                for (int x = cx - 5; x <= cx + 5; x++)
                {
                    switch (level.Layout.At(x, y))
                    {
                        case PipTile.Cracked: barks.Say(PipBarks.NearCracked); return;
                        case PipTile.Pod: barks.Say(PipBarks.NearPod); return;
                        case PipTile.Nut when h.Power != PipPower.Helm: barks.Say(PipBarks.NearNut); return;
                        case PipTile.Glowcap when h.Power != PipPower.Firefly: barks.Say(PipBarks.NearGlowcap); return;
                        case PipTile.Soil: barks.Say(PipBarks.NearSoil); return;
                    }
                }
            foreach (var e in world.Query<PipGoalComponent>())
            {
                var g = world.GetComponent<PipGoalComponent>(e);
                if (g.Secret && Vector2.Distance(new Vector2(g.Tile.X * 16 + 8, g.Tile.Y * 16), c) < 120f) { barks.Say(PipBarks.NearSecretGate); return; }
            }
        }
    }
}
