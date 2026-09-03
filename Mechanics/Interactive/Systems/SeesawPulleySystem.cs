using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Interactive.Components;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Platformer.Components;

namespace ECS_Base.Mechanics.Interactive.Systems
{
    public class SeesawPulleySystem
    {
        public void Update(World world, float deltaTime)
        {
            foreach (var entity in world.Query<SeesawPulleyComponent, PositionComponent, PlatformComponent>())
            {
                if (!world.TryGetComponent<PositionComponent>(entity, out var pos) ||
                    !world.TryGetComponent<SeesawPulleyComponent>(entity, out var seesaw) ||
                    !world.TryGetComponent<PlatformComponent>(entity, out var plat))
                    continue;

                Rectangle platRect = new Rectangle((int)pos.Value.X, (int)pos.Value.Y - 6, (int)plat.Width, (int)plat.Height + 10);
                bool isWeighted = false;

                foreach (var pEnt in world.Query<PlayerController.Components.PlayerComponent, PositionComponent, GroundedComponent>())
                {
                    if (!world.TryGetComponent<PositionComponent>(pEnt, out var pPos) ||
                        !world.TryGetComponent<GroundedComponent>(pEnt, out var grounded) ||
                        !grounded.IsGrounded)
                        continue;

                    Rectangle feetRect = new Rectangle((int)pPos.Value.X, (int)pPos.Value.Y + 30, 26, 10);

                    if (feetRect.Intersects(platRect))
                    {
                        isWeighted = true;
                        break;
                    }
                }

                if (isWeighted)
                {
                    seesaw.TargetY = MathHelper.Clamp(seesaw.TargetY + 180f * deltaTime, seesaw.BaseY - seesaw.MaxOffset, seesaw.BaseY + seesaw.MaxOffset);

                    // Raise connected partner up!
                    if (seesaw.ConnectedPartner != null && world.TryGetComponent<SeesawPulleyComponent>(seesaw.ConnectedPartner, out var partner))
                    {
                        partner.TargetY = seesaw.BaseY - (seesaw.TargetY - seesaw.BaseY);
                        world.AddComponent(seesaw.ConnectedPartner, partner);
                    }
                }

                pos.Value.Y = MathHelper.Lerp(pos.Value.Y, seesaw.TargetY, deltaTime * 6f);
                world.AddComponent(entity, pos);
                world.AddComponent(entity, seesaw);
            }
        }
    }
}
