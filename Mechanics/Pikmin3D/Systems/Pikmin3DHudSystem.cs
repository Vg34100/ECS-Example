using System.Linq;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Pikmin3D.Components;
using ECS_Base.Mechanics.UI.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Pikmin3D.Systems
{
    public class Pikmin3DHudSystem
    {
        public void Update(World world)
        {
            int following = 0, thrown = 0, attacking = 0, carrying = 0, idle = 0;
            foreach (var entity in world.Query<MinionComponent>())
            {
                var minion = world.GetComponent<MinionComponent>(entity);
                switch (minion.State)
                {
                    case MinionState.Following: following++; break;
                    case MinionState.Thrown: thrown++; break;
                    case MinionState.Attacking: attacking++; break;
                    case MinionState.Carrying: carrying++; break;
                    case MinionState.Idle: idle++; break;
                }
            }

            int incubating = 0;
            foreach (var nestEntity in world.Query<MinionNestComponent>())
            {
                var nest = world.GetComponent<MinionNestComponent>(nestEntity);
                incubating = nest.IncubatingMinions;
            }

            int totalActive = following + thrown + attacking + carrying + idle;

            foreach (var entity in world.Query<UITextComponent, Pikmin3DHudMarkerComponent>())
            {
                var uiText = world.GetComponent<UITextComponent>(entity);

                uiText.Text = $"=== 3D SQUAD ADVENTURE ===\n" +
                              $"SQUAD IN FORMATION: {following} / TOTAL FIELD: {totalActive}\n" +
                              $"STATE COUNTS: {idle} Idle  |  {attacking} Attacking  |  {carrying} Carrying  |  {thrown} Flying\n" +
                              $"NEST INCUBATION: {incubating} Seed(s) Processing...\n\n" +
                              $"CONTROLS:\n" +
                              $"• WASD: Move Leader  |  Arrows: Camera Angle\n" +
                              $"• Left Click / J: Throw Minion\n" +
                              $"• Right Click / K / E: Blow Whistle (Recall Squad)\n" +
                              $"• O / P: Adjust Aim Reticle Distance";

                world.AddComponent(entity, uiText);
            }
        }
    }

    public struct Pikmin3DHudMarkerComponent { }
}
