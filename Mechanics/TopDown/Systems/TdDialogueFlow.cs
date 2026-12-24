using ECS_Base.Mechanics.TopDown.Data;

namespace ECS_Base.Mechanics.TopDown.Systems
{
    /// <summary>
    /// Dialogue paging (round 4): the page types itself out with the speaker's voice blips; a press while it is still
    /// typing shows the whole page, a press on a finished page turns it (or closes the conversation).
    /// </summary>
    public static class TdDialogueFlow
    {
        public static void Update(TdSession session, TdInput input, float deltaTime)
        {
            var d = session.Dialogue;
            if (d == null) return;
            d.EnsureTyping();
            if (d.Typer.Advance(deltaTime)) TdVoices.Blip(d.PortraitOf(d.Page));
            if (!(input.Confirm || input.Back)) return;
            // The press is spent either way: the player system must not read it as a new interact / swing (that re-opened
            // the dialogue at once).
            input.InteractPressed = input.SwordPressed = false;
            if (!d.Typer.Done) { d.Typer.Skip(); return; }
            d.Page++;
            TdSounds.Play(TdSounds.Text, 0.6f);
            if (d.Page >= d.Pages.Length)
            {
                session.Dialogue = null;
                d.OnClose?.Invoke();
            }
            else d.EnsureTyping();
        }
    }
}
