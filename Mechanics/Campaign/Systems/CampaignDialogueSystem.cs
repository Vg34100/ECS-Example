using ECS_Base.Mechanics.Campaign.Components;
using ECS_Base.Mechanics.Core;

namespace ECS_Base.Mechanics.Campaign.Systems
{
    /// <summary>Advances authored dialogue sequences; rendering remains presentation-owned.</summary>
    public class CampaignDialogueSystem
    {
        public void Update(World world, float deltaTime)
        {
            foreach (var entity in world.Query<CampaignDialogueSequenceComponent>())
            {
                var sequence = world.GetComponent<CampaignDialogueSequenceComponent>(entity);
                if (!sequence.Active || sequence.Lines == null || sequence.Lines.Length == 0) continue;
                sequence.Remaining -= deltaTime;
                if (sequence.Remaining <= 0f)
                {
                    sequence.LineIndex++;
                    if (sequence.LineIndex >= sequence.Lines.Length) sequence.Active = false;
                    else sequence.Remaining = sequence.Durations != null && sequence.LineIndex < sequence.Durations.Length ? sequence.Durations[sequence.LineIndex] : 3f;
                }
                world.AddComponent(entity, sequence);
            }
        }
    }
}
