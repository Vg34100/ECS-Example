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

                Rectangle platRect = new Rectangle((int)pos.Value.X, (int)pos.Value.Y - 6, (int)plat.Width, (int)plat.Height + 12);
                bool isWeighted = false;
                Entity standingPlayer = null;

                foreach (var pEnt in world.Query<PlayerController.Components.PlayerComponent, PositionComponent, GroundedComponent>())
                {
                    if (!world.TryGetComponent<PositionComponent>(pEnt, out var pPos) ||
                        !world.TryGetComponent<GroundedComponent>(pEnt, out var grounded) ||
                        !grounded.IsGrounded)
                        continue;

                    Rectangle feetRect = new Rectangle((int)pPos.Value.X, (int)pPos.Value.Y + 28, 26, 12);

                    if (feetRect.Intersects(platRect))
                    {
                        isWeighted = true;
                        standingPlayer = pEnt;
                        break;
                    }
                }

                if (isWeighted)
                {
                    seesaw.TargetY = MathHelper.Clamp(seesaw.TargetY + 180f * deltaTime, seesaw.BaseY - seesaw.MaxOffset, seesaw.BaseY + seesaw.MaxOffset);

                    if (seesaw.ConnectedPartner != null && world.TryGetComponent<SeesawPulleyComponent>(seesaw.ConnectedPartner, out var partner))
                    {
                        partner.TargetY = seesaw.BaseY - (seesaw.TargetY - seesaw.BaseY);
                        world.AddComponent(seesaw.ConnectedPartner, partner);
                    }
                }

                float oldY = pos.Value.Y;
                float newY = MathHelper.Lerp(oldY, seesaw.TargetY, deltaTime * 8f);
                float deltaY = newY - oldY;

                pos.Value.Y = newY;

                // Ride player smoothly with zero vertical jitter!
                if (standingPlayer != null && world.TryGetComponent<PositionComponent>(standingPlayer, out var playerPos))
                {
                    playerPos.Value.Y += deltaY;
                    world.AddComponent(standingPlayer, playerPos);
                }

                world.AddComponent(entity, pos);
                world.AddComponent(entity, seesaw);
            }
        }
    }
}
