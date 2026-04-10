using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.UI.Components;

namespace ECS_Base.Mechanics.Dig.Systems
{
    public class DigHudSystem
    {
        public void Update(World world)
        {
            int gold = 0;
            int iron = 0;
            int depth = 0;
            DigToolType tool = DigToolType.Pickaxe;

            foreach (var entity in world.Query<DigPlayerComponent, PositionComponent>())
            {
                var player = world.GetComponent<DigPlayerComponent>(entity);
                var position = world.GetComponent<PositionComponent>(entity);
                gold = player.Gold;
                iron = player.Iron;
                depth = (int)position.Value.Y;
                tool = player.SelectedTool;
                break;
            }

            foreach (var entity in world.Query<DigHudLabelComponent, UITextComponent>())
            {
                var label = world.GetComponent<DigHudLabelComponent>(entity);
                var text = world.GetComponent<UITextComponent>(entity);

                switch (label.Kind)
                {
                    case DigHudLabelKind.Gold:
                        text.Text = $"Gold: {gold}";
                        break;
                    case DigHudLabelKind.Iron:
                        text.Text = $"Iron: {iron}";
                        break;
                    case DigHudLabelKind.Depth:
                        text.Text = $"Depth: {depth}";
                        break;
                    case DigHudLabelKind.Tool:
                        text.Text = $"Tool: {tool}";
                        break;
                    case DigHudLabelKind.Help:
                        text.Text = "1-4 tools  A/D move  Space jump  Click/RT use  Mouse/right stick aim";
                        break;
                }

                world.AddComponent(entity, text);
            }
        }
    }
}
