using System;
using ECS_Base.Mechanics.Hike.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Hike.Presentation
{
    /// <summary>Round 4 (lead) props: summit trail checkpoint stones, the barred gate, night moonpetals.</summary>
    public sealed partial class HikeWorldRenderSystem
    {
        private void DrawLeadMarker(HikeGame game, HikeMarkerSpot spot, Matrix toScreen)
        {
            switch (spot.Kind)
            {
                case HikeMarker.Checkpoint:
                {
                    bool lit = game.Progress.Collected.Contains(spot.Id);
                    var f = spot.Foot;
                    var stone = new Color(132, 128, 124);
                    _s.Rect(f.X - 5f, f.Y - 14f, 10f, 14f, stone);
                    _s.Ellipse(f + new Vector2(0, -14f), 5f, 2.5f, HikeShapes.Lighten(stone, .12f));
                    _s.Rect(f.X - 3f, f.Y - 10f, 6f, 1.5f, HikeShapes.Darken(stone, .3f));
                    var gem = lit ? new Color(255, 214, 120) : new Color(90, 90, 96);
                    _s.Circ(f + new Vector2(0, -7f), 2.5f, gem);
                    if (lit) _post.Glow(Vector2.Transform(f + new Vector2(0, -8f), toScreen), 54f, new Color(255, 200, 110) * .4f);
                    break;
                }
                case HikeMarker.Gate:
                {
                    if (game.Terrain.TileAt(spot.Tile.X, spot.Tile.Y) != HikeTile.Gate) break;
                    float x = spot.Tile.X * HikeTerrain.TileSize, y = spot.Tile.Y * HikeTerrain.TileSize;
                    var wood = new Color(120, 84, 52);
                    _s.Rect(x, y, 32f, 32f, new Color(40, 30, 24));
                    for (int i = 0; i < 4; i++) _s.Rect(x + 2f + i * 8f, y, 5f, 32f, i % 2 == 0 ? wood : HikeShapes.Darken(wood, .12f));
                    _s.Rect(x, y + 6f, 32f, 4f, new Color(70, 70, 76));
                    _s.Rect(x, y + 22f, 32f, 4f, new Color(70, 70, 76));
                    if (game.Terrain.TileAt(spot.Tile.X, spot.Tile.Y + 1) != HikeTile.Gate)
                    {
                        _s.Rect(x + 12f, y + 12f, 8f, 8f, new Color(200, 170, 70));
                        _s.Rect(x + 15f, y + 15f, 2f, 3f, new Color(40, 30, 20));
                    }
                    break;
                }
                case HikeMarker.Moonpetal:
                {
                    if (game.Progress.Collected.Contains(spot.Id)) break;
                    var f = spot.Foot;
                    _s.Rect(f.X - .75f, f.Y - 9f, 1.5f, 9f, new Color(70, 110, 70));
                    if (game.IsNight)
                    {
                        float pulse = 1f + MathF.Sin(game.Time * 2.2f + f.X) * .12f;
                        var petal = new Color(190, 215, 255);
                        for (int i = 0; i < 5; i++)
                        {
                            float a = i * MathHelper.TwoPi / 5f + game.Time * .3f;
                            _s.Ellipse(f + new Vector2(MathF.Cos(a) * 3.5f, -11f + MathF.Sin(a) * 3.5f), 2.6f, 1.6f, petal, a);
                        }
                        _s.Circ(f + new Vector2(0, -11f), 1.6f, new Color(255, 250, 220));
                        _post.Glow(Vector2.Transform(f + new Vector2(0, -11f), toScreen), 40f * pulse, new Color(150, 190, 255) * .45f);
                    }
                    else _s.Ellipse(f + new Vector2(0, -10f), 1.8f, 3f, new Color(120, 150, 120));
                    break;
                }
            }
        }
    }
}
