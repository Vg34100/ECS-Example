using System.Linq;
using ECS_Base.Mechanics.Camera.Components;
using ECS_Base.Mechanics.Camera.Systems;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.TopDown.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.TopDown.Systems
{
    /// <summary>
    /// Which shared camera an area uses: the open overworld follows the hero (FollowCamera with the map's regions as
    /// clamps), dungeons and interiors keep the flick-screen RoomCamera. Swapped when an area loads.
    /// </summary>
    public static class TdCamera
    {
        /// <summary>Visible world size at THORNVALE's zoom.</summary>
        public static Vector2 ViewSize => new Vector2(Game1.VirtualWidth / TdTuning.Zoom, Game1.VirtualHeight / TdTuning.Zoom);

        public static void UseFor(World world, TdSession session, Point room)
        {
            var camera = world.Query<CameraComponent>().FirstOrDefault();
            if (camera == null) return;
            if (session.IsOpen)
            {
                world.RemoveComponent<RoomCameraComponent>(camera);
                var player = TdQuery.Player(world);
                var regions = session.Area.Regions.Select(r => r.WorldRect).ToArray();
                var follow = new FollowCameraComponent(player?.Id ?? -1, ViewSize, session.AreaRect, regions)
                {
                    TargetOffset = new Vector2(TdTuning.PlayerBox / 2f),
                    InsetTopLeft = new Vector2(0f, TdTuning.HudWorldHeight),
                    DeadZone = new Vector2(TdTuning.CameraDeadZoneX, TdTuning.CameraDeadZoneY),
                    Smoothing = TdTuning.CameraSmoothing,
                    BlendSeconds = TdTuning.CameraRegionBlend,
                };
                world.AddComponent(camera, follow);
                FollowCameraSystem.SnapAll(world);
            }
            else
            {
                world.RemoveComponent<FollowCameraComponent>(camera);
                if (!world.HasComponent<RoomCameraComponent>(camera))
                    world.AddComponent(camera, new RoomCameraComponent(
                        new Vector2(TdTiles.RoomW * TdTiles.Size, TdTiles.RoomH * TdTiles.Size), new Vector2(0f, -TdTuning.HudWorldHeight), TdTuning.ScrollSeconds));
                RoomCameraSystem.SnapTo(world, room);
            }
        }

        /// <summary>The part of the world the player sees right now (under the HUD band excluded), world pixels.</summary>
        public static Rectangle View(World world)
        {
            var camera = world.Query<CameraComponent>().FirstOrDefault();
            if (camera == null) return Rectangle.Empty;
            var pos = world.GetComponent<CameraComponent>(camera).Position;
            var size = ViewSize;
            return new Rectangle((int)pos.X, (int)(pos.Y + TdTuning.HudWorldHeight), (int)size.X, (int)(size.Y - TdTuning.HudWorldHeight));
        }
    }
}
