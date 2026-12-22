using System;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.PipMote.Data;
using ECS_Base.Mechanics.WorldMap.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.PipMote.Systems
{
    /// <summary>
    /// The world map: walk the paths with the stick (shared WorldMap graph + cursor), confirm to enter a level, open
    /// Burr's shop or talk to Elder Wren. Locked nodes stay closed until the level before them is cleared.
    /// </summary>
    public sealed class PipMapSystem
    {
        private readonly PipContext _ctx;
        public WorldMapGraph Graph { get; }
        public WorldMapCursor Cursor;

        public PipMapSystem(PipContext ctx)
        {
            _ctx = ctx;
            Graph = PipMapData.Build();
            int start = Graph.IndexOf(string.IsNullOrEmpty(ctx.Save.MapNode) ? PipMapData.Home : ctx.Save.MapNode);
            Cursor = new WorldMapCursor(Graph, Math.Max(0, start), 260f);
        }

        /// <summary>Requirement keys: <c>id</c> cleared, <c>id*</c> secret exit used, <c>a|b</c> either (see <see cref="PipMapData.Meets"/>).</summary>
        public bool IsCleared(string id) => PipMapData.Meets(id, _ctx.Save, _ctx.Scenario.AllOpen);

        private bool _shopShown;

        public string CurrentId => Graph.Nodes[Cursor.Node].Id;

        public void Update(World world, float deltaTime)
        {
            if (_ctx.Screen != PipScreen.Map) return;
            if (Cursor.Step(Graph, deltaTime))
            {
                _ctx.Audio.Play(PipSound.MenuMove);
                _ctx.Save.MapNode = CurrentId;
            }
            if (_ctx.Overlay != PipOverlay.None || _ctx.DialogueOpen || _ctx.Rebinding || _ctx.ScreenTime < 0.25f) return;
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
            if (Cursor.Moving) return;
            var input = _ctx.Input;
            if (input.Move.LengthSquared() > 0.25f) Cursor.TryMove(Graph, input.Move, IsCleared);
            if (!input.ConfirmPressed) return;
            var id = CurrentId;
            _ctx.Audio.Play(PipSound.MenuConfirm);
            if (id == PipMapData.Shop)
            {
                PipMenus.Open(_ctx, PipOverlay.Shop);
                _ctx.SayOnce("shop-intro", PipStory.ShopIntro);
            }
            else if (id == PipMapData.Home) _ctx.Say(PipStory.WrenHint(_ctx.Save));
            else if (PipLevels.Get(id) != null)
            {
                _ctx.Persist();
                _ctx.Host.Go(new PipRequest(PipScreen.Level, id));
            }
        }
    }
}
