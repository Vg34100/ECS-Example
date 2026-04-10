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
            int depth = 0;

            foreach (var entity in world.Query<DigPlayerComponent, PositionComponent>())
            {
                var player = world.GetComponent<DigPlayerComponent>(entity);
                var position = world.GetComponent<PositionComponent>(entity);
                gold = player.Gold;
                depth = (int)position.Value.Y;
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
                    case DigHudLabelKind.Depth:
                        text.Text = $"Depth: {depth}";
                        break;
                    case DigHudLabelKind.Help:
                        text.Text = "A/D or left stick move  Space/Cross jump  Left Click or RT mine  Mouse/right stick aim";
                        break;
                }

                world.AddComponent(entity, text);
            }
        }
    }
}
