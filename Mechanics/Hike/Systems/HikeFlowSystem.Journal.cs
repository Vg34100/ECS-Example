using Microsoft.Xna.Framework.Input;
using ECS_Base.Mechanics.Hike.Data;

namespace ECS_Base.Mechanics.Hike.Systems
{
    /// <summary>
    /// The journal screen (round 4): tabs with Q/E, LB/RB (or left/right), list with up/down, back closes to where it
    /// was opened from (play or the pause menu). The JOURNAL key also closes it.
    /// </summary>
    public sealed partial class HikeFlowSystem
    {
        public static void OpenJournal(HikeGame game, HikeMode from)
        {
            game.JournalReturn = from == HikeMode.Pause ? HikeMode.Pause : HikeMode.Play;
            game.SetMode(HikeMode.Journal);
            game.Sounds.Play(HikeSound.Ui);
            // Land on a selectable row of the open tab.
            HikeJournal.Navigate(game.Journal, 0, 0, HikeJournal.Rows(game.Journal.Tab, game.Progress, game.Terrain));
        }

        public static void CloseJournal(HikeGame game)
        {
            var back = game.JournalReturn;
            game.SetMode(back);
            if (back == HikeMode.Pause) game.MenuIndex = System.Array.IndexOf(PauseItems, "JOURNAL");
            game.Sounds.Play(HikeSound.Ui);
        }

        private void Journal(HikeGame game)
        {
            if (game.ModeTime < .1f) return; // the opening press
            if (game.MenuBack || game.Pressed(HikeControls.Journal) || game.Pressed(HikeControls.Pause)) { CloseJournal(game); return; }
            int tab = 0;
            if (game.KeyPressed(Keys.Q) || game.PadPressed(Buttons.LeftShoulder) || game.MenuLeft) tab = -1;
            if (game.KeyPressed(Keys.E) || game.PadPressed(Buttons.RightShoulder) || game.MenuRight) tab = 1;
            int row = game.MenuUp ? -1 : game.MenuDown ? 1 : 0;
            if (tab == 0 && row == 0) return;
            var before = (game.Journal.Tab, game.Journal.Selected);
            HikeJournal.Navigate(game.Journal, tab, row, HikeJournal.Rows(game.Journal.Tab, game.Progress, game.Terrain));
            if (tab != 0) HikeJournal.Navigate(game.Journal, 0, 0, HikeJournal.Rows(game.Journal.Tab, game.Progress, game.Terrain));
            if ((game.Journal.Tab, game.Journal.Selected) != before) game.Sounds.Play(HikeSound.Ui);
        }
    }
}
