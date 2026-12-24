using System;
using ECS_Base.Mechanics.Hike.Data;
using ECS_Base.Mechanics.Hike.Systems;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Hike.Presentation
{
    /// <summary>Round 4 screens: the campfire menu and the snack counter.</summary>
    public sealed partial class HikeUiRenderSystem
    {
        private void CampfireMenu(HikeGame game)
        {
            var items = HikeFlowSystem.CampfireItems(game);
            _s.Rect(0, 0, 1280, 720, new Color(0, 0, 0, 110));
            float h = 130 + items.Count * 48;
            Box(440, 200, 400, h);
            Write(HikeContent.CampfireName(game.CampfireAt), 640, 216, 1.6f, Accent, .5f);
            string when = game.IsNight ? "NIGHT" : game.TimeOfDay < .3f ? "DAWN" : game.TimeOfDay > .7f ? "DUSK" : "DAY";
            Write($"SAVED.  {when}", 640, 254, 1f, Dim, .5f);
            for (int i = 0; i < items.Count; i++)
            {
                float y = 300 + i * 48;
                bool sel = i == game.MenuIndex;
                if (sel) _s.Rect(460, y - 6, 360, 40, new Color(255, 196, 90, 45));
                Write(items[i], 640, y, 1.3f, sel ? Accent : Text, .5f);
            }
            Footer(game, Hint(game, "W S  CHOOSE    ENTER  OK    ESC  BACK", "D-PAD  CHOOSE    A  OK    B  BACK"));
        }

        /// <summary>Snacks in the satchel, to the right of the stamina panel (only once you've had one).</summary>
        private void SnackHud(HikeGame game, float x)
        {
            var p = game.Progress;
            if (p.Snacks <= 0 && !p.Has("hint:snack") && !p.Has(HikeFlags.Met(2))) return;
            Box(x, 16, 104, 44);
            for (int i = 0; i < 3; i++) _s.Circ(new Vector2(x + 18 + (i % 2) * 6, 34 + (i / 2) * 6), 4f, new Color(200, 150, 90));
            _s.Circ(new Vector2(x + 24, 32), 3f, new Color(240, 210, 150));
            Write($"{p.Snacks}/{HikeShops.SnackCap(p)}", x + 40, 25, 1.1f, p.Snacks > 0 ? Text : Dim);
            Write(game.Controls.Prompt(HikeControls.Snack), x + 98, 64, .8f, Dim, 1f);
        }
    }
}
