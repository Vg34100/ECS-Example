namespace ECS_Base.Mechanics.Dialogue.Components
{
    public struct DialogueComponent
    {
        public string SpeakerName;
        public string[] Lines;
        public int CurrentLine;
        public bool IsActive;
        public bool IsCompleted;
        public float TriggerRadius;
        public bool RequireInteractKey;

        public DialogueComponent(string speakerName, string[] lines, float triggerRadius = 70f, bool requireInteractKey = true)
        {
            SpeakerName = speakerName;
            Lines = lines ?? System.Array.Empty<string>();
            CurrentLine = 0;
            IsActive = false;
            IsCompleted = false;
            TriggerRadius = triggerRadius;
            RequireInteractKey = requireInteractKey;
        }

        public string CurrentText => (Lines != null && CurrentLine >= 0 && CurrentLine < Lines.Length) ? Lines[CurrentLine] : string.Empty;
        public bool HasNextPage => Lines != null && CurrentLine + 1 < Lines.Length;
    }
}
