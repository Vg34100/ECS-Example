using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Campaign.Components
{
    /// <summary>Reusable state for an authored sequence of missions, independent of any one game mode.</summary>
    public struct CampaignRunComponent
    {
        public string CampaignId;
        public int MissionIndex;
        public bool Active;
        public bool BriefingOpen;
        public bool RouteChoiceOpen;
        public int RouteChoice;
        public CampaignRunComponent(string campaignId) { CampaignId = campaignId; MissionIndex = 0; Active = false; BriefingOpen = false; RouteChoiceOpen = false; RouteChoice = 0; }
    }

    /// <summary>Capture = stand in zones until they are taken (pylons, uplinks).</summary>
    public enum CampaignObjectiveType { Eliminate, Survive, Defend, ReachExit, Boss, Capture }

    /// <summary>Generic mission objective progress. Game-specific systems only report progress into it.</summary>
    public struct CampaignObjectiveComponent
    {
        public CampaignObjectiveType Type;
        public int Current;
        public int Required;
        public float RemainingSeconds;
        public bool Complete;
        public CampaignObjectiveComponent(CampaignObjectiveType type, int required, float seconds = 0f)
        { Type = type; Current = 0; Required = required; RemainingSeconds = seconds; Complete = false; }
    }

    /// <summary>Reusable timed in-level dialogue sequence with speaker and line metadata.</summary>
    public struct CampaignDialogueSequenceComponent
    {
        /// <summary>Default speaker label; <see cref="Speakers"/> overrides it per line when set.</summary>
        public string Speaker;
        public string[] Speakers;
        public string[] Lines;
        public float[] Durations;
        public int LineIndex;
        public float Remaining;
        public bool Active;
        public CampaignDialogueSequenceComponent(string speaker, string[] lines, float[] durations)
        { Speaker = speaker; Speakers = null; Lines = lines; Durations = durations; LineIndex = 0; Remaining = durations != null && durations.Length > 0 ? durations[0] : 0f; Active = lines != null && lines.Length > 0; }

        /// <summary>One speaker label per line (e.g. a radio exchange between two voices).</summary>
        public CampaignDialogueSequenceComponent(string[] speakers, string[] lines, float[] durations) : this(speakers != null && speakers.Length > 0 ? speakers[0] : string.Empty, lines, durations)
        { Speakers = speakers; }

        /// <summary>Speaker of the current line.</summary>
        public string CurrentSpeaker => Speakers != null && LineIndex < Speakers.Length && Speakers[LineIndex] != null ? Speakers[LineIndex] : Speaker;

        /// <summary>Queues more lines after the ones still to play (keeps the current line where it is).</summary>
        public void Append(string[] speakers, string[] lines, float[] durations)
        {
            int existing = Lines?.Length ?? 0;
            var allSpeakers = new string[existing + lines.Length];
            var allLines = new string[existing + lines.Length];
            var allDurations = new float[existing + lines.Length];
            for (int i = 0; i < existing; i++)
            {
                allSpeakers[i] = Speakers != null && i < Speakers.Length && Speakers[i] != null ? Speakers[i] : Speaker;
                allLines[i] = Lines[i];
                allDurations[i] = Durations != null && i < Durations.Length ? Durations[i] : 3f;
            }
            for (int i = 0; i < lines.Length; i++)
            {
                allSpeakers[existing + i] = speakers != null && i < speakers.Length ? speakers[i] : Speaker;
                allLines[existing + i] = lines[i];
                allDurations[existing + i] = durations != null && i < durations.Length ? durations[i] : 3f;
            }
            Speakers = allSpeakers; Lines = allLines; Durations = allDurations;
            if (!Active) { LineIndex = existing; Remaining = allDurations[existing]; Active = true; }
        }
    }
}
