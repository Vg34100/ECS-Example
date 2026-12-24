using System;
using System.Collections.Generic;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.PipMote.Data;
using ECS_Base.Mechanics.WorldMap.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.PipMote.Systems
{
    /// <summary>
    /// The walkable world map (round 4): Pip walks the MOSSY VALE freely (shared WorldMapField + walker). Bramble gates
    /// open as levels are cleared, secret paths appear with secret exits, the seed bridge is bought on the spot. Standing
    /// on a spot and confirming enters a level, Burr's shop, the Mossy Inn or Wren's house.
    /// </summary>
    public sealed class PipMapSystem
    {
        private readonly PipContext _ctx;
        public WorldMapField Field => PipOverworld.Field;
        public WorldMapWalker Walker;
        /// <summary>Index of the spot Pip stands on, or -1.</summary>
        public int Spot = -1;
        /// <summary>Gate cell Pip last walked into and when (for the "brambles" hint).</summary>
        public Point BumpedGate = new Point(-1, -1);
        public float BumpTime;
        private float _stepSound;
        private bool _shopShown;
        private readonly HashSet<string> _placesTalked = new HashSet<string>();

        public PipMapSystem(PipContext ctx)
        {
            _ctx = ctx;
            ctx.Map = this;
            string at = string.IsNullOrEmpty(ctx.Save.MapNode) ? PipMapData.Home : ctx.Save.MapNode;
            if (!string.IsNullOrEmpty(ctx.Scenario.MapAt)) at = ctx.Scenario.MapAt;
            Walker = new WorldMapWalker(PipOverworld.SpotCenter(at), 112f, 5f);
            Spot = Field.SpotAt(Walker.Position, PipOverworld.SpotRadius);
        }

        /// <summary>Requirement keys: see <see cref="PipMapData.Meets"/>.</summary>
        public bool IsCleared(string key) => PipMapData.Meets(key, _ctx.Save, _ctx.Scenario.AllOpen);

        public string CurrentId => Spot >= 0 ? Field.Spots[Spot].Id : null;

        public void Update(World world, float deltaTime)
        {
            if (_ctx.Screen != PipScreen.Map) return;
            BumpTime += deltaTime;
            if (_ctx.Overlay != PipOverlay.None || _ctx.DialogueOpen || _ctx.Rebinding || _ctx.ScreenTime < 0.25f) { Walker.Moving = false; return; }
            if (_ctx.ScreenTime < 0.6f) return;
            if (!_ctx.Save.SeenDialogue.Contains("map-intro"))
            {
                _ctx.SayOnce("map-intro", PipStory.MapIntro);
                return;
            }
            if (_ctx.Scenario.OpenShop && !_shopShown)
            {
                _shopShown = true;
                PipMenus.Open(_ctx, PipOverlay.Shop);
                _ctx.SayOnce("shop-intro", PipStory.ShopIntro);
                return;
            }
            var input = _ctx.Input;
            Walker.Step(Field, input.Move, deltaTime, IsCleared);
            if (Walker.Moving)
            {
                _stepSound -= deltaTime;
                if (_stepSound <= 0f) { _stepSound = 0.32f; _ctx.Audio.Play(PipSound.Land, 0.12f); }
            }
            NoteBump();
            var cellNow = Field.CellOf(Walker.Position);
            if (Field.At(cellNow.X + 1, cellNow.Y) == 'W' || Field.At(cellNow.X, cellNow.Y) == 'W')
                if (_placesTalked.Add("falls")) _ctx.Barks?.Say(PipBarks.MapPlace["falls"]);
            int spot = Field.SpotAt(Walker.Position, PipOverworld.SpotRadius);
            if (spot != Spot)
            {
                Spot = spot;
                if (spot >= 0)
                {
                    string id = Field.Spots[spot].Id;
                    _ctx.Audio.Play(PipSound.MenuMove, 0.5f);
                    if (id != PipMapData.Bridge) _ctx.Save.MapNode = id;
                    if (_placesTalked.Add(id) && PipBarks.MapPlace.TryGetValue(id, out var bark)) _ctx.Barks?.Say(bark);
                    Console.WriteLine($"[pip] map at {id}");
                }
            }
            if (!input.ConfirmPressed || Spot < 0) return;
            Enter(Field.Spots[Spot].Id);
        }

        /// <summary>Walking into closed brambles names what opens them (once per gate per little while).</summary>
        private void NoteBump()
        {
            var cell = Walker.Bumped;
            if (cell.X < 0) return;
            char c = Field.At(cell.X, cell.Y);
            string key = Field.GateKey(c);
            if (key == null || IsCleared(key)) return;
            if (cell == BumpedGate && BumpTime < 4f) return;
            BumpedGate = cell;
            BumpTime = 0f;
            if (key == PipMapData.Bridge) _ctx.ShowToast($"THE SEED BRIDGE: {PipOverworld.BridgePrice} SEEDS ON THE SIGN");
            else if (key.EndsWith("*")) { }
            else _ctx.ShowToast("BRAMBLES. CLEAR " + Describe(key) + " TO OPEN THEM");
        }

        private static string Describe(string key)
        {
            var parts = key.Split('|');
            for (int i = 0; i < parts.Length; i++) parts[i] = PipOverworld.SpotName(parts[i]);
            return string.Join(" OR ", parts);
        }

        public void Enter(string id)
        {
            _ctx.Audio.Play(PipSound.MenuConfirm);
            switch (id)
            {
                case PipMapData.Shop:
                    PipMenus.Open(_ctx, PipOverlay.Shop);
                    _ctx.SayOnce("shop-intro", PipStory.ShopIntro);
                    return;
                case PipMapData.Inn:
                    PipMenus.Open(_ctx, PipOverlay.Inn);
                    return;
                case PipMapData.Home:
                    _ctx.Say(PipStory.WrenHint(_ctx.Save));
                    return;
                case PipMapData.Bridge:
                    BuyBridge();
                    return;
            }
            if (PipLevels.Get(id) == null) return;
            _ctx.Persist();
            _ctx.Host.Go(new PipRequest(PipScreen.Level, id));
        }

        private void BuyBridge()
        {
            var save = _ctx.Save;
            if (save.SeedBridge) { _ctx.ShowToast("THE SEED BRIDGE IS UP"); return; }
            if (save.Seeds < PipOverworld.BridgePrice) { _ctx.Audio.Play(PipSound.MenuBack); _ctx.ShowToast($"THE BRIDGE NEEDS {PipOverworld.BridgePrice} SEEDS"); return; }
            save.Seeds -= PipOverworld.BridgePrice;
            save.SeedBridge = true;
            _ctx.Audio.Play(PipSound.Buy);
            _ctx.ShowToast("SEED BRIDGE BUILT: A SHORTCUT ACROSS THE RIVER");
            Console.WriteLine("[pip] bought the seed bridge");
            _ctx.Persist();
        }
    }
}
