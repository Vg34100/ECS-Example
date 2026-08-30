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

    public enum CampaignObjectiveType { Eliminate, Survive, Defend, ReachExit, Boss }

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
        public string Speaker;
        public string[] Lines;
        public float[] Durations;
        public int LineIndex;
        public float Remaining;
        public bool Active;
        public CampaignDialogueSequenceComponent(string speaker, string[] lines, float[] durations)
        { Speaker = speaker; Lines = lines; Durations = durations; LineIndex = 0; Remaining = durations != null && durations.Length > 0 ? durations[0] : 0f; Active = lines != null && lines.Length > 0; }
    }

    /// <summary>Presentation marker for a currently active campaign dialogue sequence.</summary>
    public struct CampaignDialogueDisplayComponent { }
}
