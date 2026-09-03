using System;
using System.Linq;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Pikmin3D.Components;
using ECS_Base.Mechanics.PlayerController.Components;
using ECS_Base.Mechanics.UI.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Pikmin3D.Systems
{
    public class Pikmin3DHudSystem
    {
        public void Update(World world)
        {
            int following = 0, thrown = 0, attacking = 0, carrying = 0, idle = 0;
            int redCount = 0, blueCount = 0, yellowCount = 0, wingedCount = 0;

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
                switch (minion.Type)
                {
                    case MinionType.Red: redCount++; break;
                    case MinionType.Blue: blueCount++; break;
                    case MinionType.Yellow: yellowCount++; break;
                    case MinionType.Winged: wingedCount++; break;
                }
            }

            MinionType selectedType = MinionType.Red;
            float playerHp = 5f, maxHp = 5f;
            int lockedTargetId = -1;

            foreach (var leaderEntity in world.Query<SquadLeaderComponent, PlayerHealthComponent>())
            {
                var leaderComp = world.GetComponent<SquadLeaderComponent>(leaderEntity);
                selectedType = leaderComp.SelectedType;
                lockedTargetId = leaderComp.LockedTargetEntityId;

                var hpComp = world.GetComponent<PlayerHealthComponent>(leaderEntity);
                playerHp = hpComp.CurrentHealth;
                maxHp = hpComp.MaxHealth;
                break;
            }

            int totalField = following + thrown + attacking + carrying + idle;
            string lockTag = lockedTargetId != -1 ? " [LOCK-ON ACTIVE: R/Tab/Scroll/RS/Y to Cycle Target]" : "";

            foreach (var entity in world.Query<UITextComponent, Pikmin3DHudMarkerComponent>())
            {
                var uiText = world.GetComponent<UITextComponent>(entity);

                uiText.Text = $"=== 3D PIKMIN ADVENTURE PLAYGROUND ==={lockTag}\n" +
                              $"HEALTH: [{playerHp:0}/{maxHp:0}]  |  SELECTED TYPE: {selectedType.ToString().ToUpper()} (Q/E or LB/RB)\n" +
                              $"SQUAD FORMATION: {following}  |  TOTAL FIELD: {totalField}  (Red:{redCount} Blue:{blueCount} Yellow:{yellowCount} Winged:{wingedCount})\n" +
                              $"CONTROLS:\n" +
                              $"• Move: WASD / Left Stick  |  Camera Orbit: Mouse Motion / Arrows / Right Stick\n" +
                              $"• Throw: Left Click / J / RT / A  |  Whistle: Right Click / K / LT / B\n" +
                              $"• Cycle Minion Type: Q/E / LB/RB  |  Lock-On Toggle: M-Click / L / LT  |  Cycle Lock-On Target: R / Tab / RS / Y / DPad-Up\n" +
                              $"• Disband Squad: T / DPad-Down  |  Swarm Charge: C / RS-Click  |  Pause Mouse Capture: P / Escape";

                world.AddComponent(entity, uiText);
            }
        }
    }

    public struct Pikmin3DHudMarkerComponent { }
}
