using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Hike.Components;
using ECS_Base.Mechanics.Hike.Data;
using ECS_Base.Mechanics.Hike.Systems;
using ECS_Base.Mechanics.SideScroller.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Hike.Presentation
{
    /// <summary>Round 4 (creatures helper): obstacles, logs and the new creature kinds.</summary>
    public sealed partial class HikeWorldRenderSystem
    {
        /// <summary>Obstacles and rolling logs (drawn with the props, before NPCs and critters).</summary>
        private void DrawRound4Props(World world, HikeGame game, Matrix toScreen)
        {
            float vw = 1280f / game.Zoom + 96f, vh = 720f / game.Zoom + 96f;
            foreach (var e in world.Query<HikeObstacleComponent>())
            {
                var o = world.GetComponent<HikeObstacleComponent>(e);
                if (System.Math.Abs(o.Foot.X - game.Camera.X) > vw || System.Math.Abs(o.Foot.Y - game.Camera.Y) > vh) continue;
                switch (o.Kind)
                {
                    case HikeObstacleKind.Icicle:
                        HikeActorPainter.Icicle(_s, world.GetComponent<SideScrollerBodyComponent>(e), world.GetComponent<DropHazardComponent>(e), game.Time);
                        break;
                    case HikeObstacleKind.CrumbleLedge: HikeActorPainter.CrumbleLedge(_s, o, game.Time); break;
                    case HikeObstacleKind.LogRoller: HikeActorPainter.LogPile(_s, o, HikeObstacleSystem.RollerTelling(o), game.Time); break;
                    case HikeObstacleKind.GustVent:
                        if (world.TryGetComponent<ForceZoneComponent>(e, out var zone)) HikeActorPainter.GustVent(_s, o, zone, game.Time);
                        break;
                    case HikeObstacleKind.PuffMushroom: HikeActorPainter.PuffMushroom(_s, o, game.Time); break;
                }
            }
            foreach (var e in world.Query<HikeLogComponent, SideScrollerBodyComponent>())
                HikeActorPainter.Log(_s, world.GetComponent<SideScrollerBodyComponent>(e), world.GetComponent<HikeLogComponent>(e));
        }

        /// <summary>One round 4 creature (and its glow, for wisps).</summary>
        private void DrawRound4Critter(World world, Entity e, HikeCritterComponent c, SideScrollerBodyComponent body, HikeGame game, Matrix toScreen)
        {
            float presence = HikeCritterSystem.Presence(world, e);
            if (presence <= .01f) return;
            switch (c.Kind)
            {
                case HikeCritterKind.Swift: HikeActorPainter.Swift(_s, c, body, world.GetComponent<SwooperComponent>(e), game.Time); break;
                case HikeCritterKind.PillBug:
                {
                    int dir = world.TryGetComponent<PatrolWalkerComponent>(e, out var w) ? w.Direction : body.Facing;
                    HikeActorPainter.PillBug(_s, c, body, world.GetComponent<CurlRollerComponent>(e), dir, game.Time);
                    break;
                }
                case HikeCritterKind.WallSnail: HikeActorPainter.WallSnail(_s, c, body, world.GetComponent<SurfaceCrawlerComponent>(e), game.Time); break;
                case HikeCritterKind.Bat: HikeActorPainter.Bat(_s, c, body, world.GetComponent<SwooperComponent>(e), game.Time); break;
                case HikeCritterKind.Jelly:
                    HikeActorPainter.Jelly(_s, c, body, game.Time);
                    _post.Glow(Vector2.Transform(body.Center, toScreen), 26f, new Color(255, 150, 210) * .25f);
                    break;
                case HikeCritterKind.Wisp:
                    HikeActorPainter.Wisp(_s, c, body, presence, game.Time);
                    _post.Glow(Vector2.Transform(body.Center, toScreen), 60f, new Color(150, 255, 210) * (.45f * presence));
                    break;
            }
        }
    }
}
