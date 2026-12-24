using System;
using ECS_Base.Mechanics.Input;
using ECS_Base.Mechanics.PipMote.Data;
using ECS_Base.Mechanics.PipMote.Systems;
using ECS_Base.Mechanics.WorldMap.Data;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ECS_Base.Mechanics.PipMote.Presentation
{
    /// <summary>The walkable MOSSY VALE map (round 4): cells drawn from the overworld rows, a camera on Pip, spots, info panel.</summary>
    public sealed partial class PipScreenRenderer
    {
        private const float MapZoom = 2f;

        private static uint Hash(int x, int y)
        {
            uint h = (uint)(x * 73856093) ^ (uint)(y * 19349663);
            h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
            return h;
        }

        private void DrawMap()
        {
            var map = _map?.Invoke();
            _d.Rect(0, 0, 1280, 720, new Color(60, 104, 60));
            if (map == null) return;
            var field = map.Field;
            float t = _ctx.Clock;
            float cs = field.CellSize * MapZoom;
            // Camera: Pip in the middle, clamped to the field.
            var focus = map.Walker.Position * MapZoom;
            float camX = Math.Clamp(focus.X - 640f, 0f, Math.Max(0f, field.PixelWidth * MapZoom - 1280f));
            float camY = Math.Clamp(focus.Y - 380f, 0f, Math.Max(0f, field.PixelHeight * MapZoom - 720f));
            camX = MathF.Round(camX); camY = MathF.Round(camY);
            Vector2 S(Vector2 fieldPixel) => fieldPixel * MapZoom - new Vector2(camX, camY);
            int x0 = Math.Max(0, (int)(camX / cs) - 1), x1 = Math.Min(field.Width - 1, (int)((camX + 1280) / cs) + 1);
            int y0 = Math.Max(0, (int)(camY / cs) - 1), y1 = Math.Min(field.Height - 1, (int)((camY + 720) / cs) + 1);
            bool Met(string key) => map.IsCleared(key);

            // Pass 1: ground.
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    char c = field.At(x, y);
                    float sx = x * cs - camX, sy = y * cs - camY;
                    uint h = Hash(x, y);
                    var grass = (h & 3) == 0 ? new Color(118, 178, 92) : (h & 3) == 1 ? new Color(110, 170, 86) : new Color(114, 174, 90);
                    string key = field.GateKey(c);
                    bool secret = c == 'x' || c == 'u' || c == 'y' || c == 'z';
                    if (secret && !Met(key)) c = '#';
                    switch (c)
                    {
                        case '~':
                        case 'B' when !_ctx.Save.SeedBridge:
                            _d.Rect(sx, sy, cs + 1, cs + 1, new Color(70, 130, 200));
                            if (((h >> 4) & 3) == 0)
                                _d.Rect(sx + ((h >> 8) % 16) + MathF.Sin(t * 1.5f + x) * 4f, sy + 10 + (h >> 12) % 12, 10, 2, new Color(170, 210, 245));
                            if (c == 'B')
                            {
                                for (int k = 0; k < 4; k++) _d.Rect(sx + 3 + k * 8, sy + 6, 4, cs - 12, new Color(220, 190, 130) * 0.35f);
                            }
                            break;
                        case 'W':
                            _d.Rect(sx, sy, cs + 1, cs + 1, new Color(120, 180, 230));
                            for (int k = 0; k < 4; k++)
                            {
                                float fy = (t * 90f + k * 9f + (h % 7) * 3f) % cs;
                                _d.Rect(sx + 3 + k * 8, sy + fy, 3, 9, new Color(235, 248, 255));
                            }
                            break;
                        case '=':
                        case 'H':
                        case 'B':
                            _d.Rect(sx, sy, cs + 1, cs + 1, grass);
                            if (c == '=')
                            {
                                _d.Rect(sx + 3, sy + 3, cs - 6, cs - 6, new Color(222, 196, 140));
                                Connect(field, x, y, sx, sy, cs, new Color(222, 196, 140), "=HBabdeghijklmnopqrs");
                                if ((h & 7) == 0) _d.Rect(sx + 8 + (h >> 5) % 14, sy + 8 + (h >> 9) % 14, 3, 3, new Color(190, 160, 110));
                            }
                            else
                            {
                                _d.Rect(sx, sy, cs + 1, cs + 1, new Color(70, 130, 200));
                                bool across = field.At(x - 1, y) is '=' or 'H' or 'B' || field.At(x + 1, y) is '=' or 'H' or 'B';
                                for (int k = 0; k < 4; k++)
                                {
                                    if (across) _d.Rect(sx + k * 8, sy + 2, 7, cs - 4, new Color(170, 120, 70));
                                    else _d.Rect(sx + 2, sy + k * 8, cs - 4, 7, new Color(170, 120, 70));
                                }
                                if (across) { _d.Rect(sx, sy + 2, cs, 2, new Color(110, 74, 44)); _d.Rect(sx, sy + cs - 4, cs, 2, new Color(110, 74, 44)); }
                                else { _d.Rect(sx + 2, sy, 2, cs, new Color(110, 74, 44)); _d.Rect(sx + cs - 4, sy, 2, cs, new Color(110, 74, 44)); }
                            }
                            break;
                        case '#':
                            _d.Rect(sx, sy, cs + 1, cs + 1, new Color(48, 94, 56));
                            break;
                        default:
                            _d.Rect(sx, sy, cs + 1, cs + 1, grass);
                            if (secret)
                            {
                                // An open secret path: purple stepping stones.
                                _d.Rect(sx + 3, sy + 3, cs - 6, cs - 6, new Color(196, 160, 222));
                                Connect(field, x, y, sx, sy, cs, new Color(196, 160, 222), "xuyz");
                                if (((int)(t * 2f) + x + y) % 7 == 0) _d.Rect(sx + cs / 2 - 2, sy + cs / 2 - 2, 4, 4, new Color(250, 240, 255));
                            }
                            else if (key != null)
                            {
                                bool open = Met(key);
                                if (open)
                                {
                                    _d.Rect(sx + 3, sy + 3, cs - 6, cs - 6, new Color(222, 196, 140));
                                    Connect(field, x, y, sx, sy, cs, new Color(222, 196, 140), "=HB");
                                    _d.Rect(sx + 2, sy + cs - 10, 7, 7, new Color(120, 84, 50));
                                    _d.Rect(sx + cs - 9, sy + cs - 10, 7, 7, new Color(120, 84, 50));
                                }
                            }
                            else if (c == 'f')
                            {
                                var petal = (h % 3) switch { 0 => new Color(250, 120, 140), 1 => new Color(255, 230, 110), _ => new Color(240, 240, 255) };
                                for (int k = 0; k < 4; k++) _d.Rect(sx + 5 + ((h >> (k * 3)) % 20), sy + 5 + ((h >> (k * 3 + 12)) % 20), 4, 4, petal);
                            }
                            else if ((h & 15) == 0)
                            {
                                _d.Rect(sx + 10, sy + 14, 2, 6, new Color(80, 140, 70));
                                _d.Rect(sx + 14, sy + 12, 2, 8, new Color(80, 140, 70));
                            }
                            break;
                    }
                }

            // Pass 2: things that stand up (wood crowns, trees, cloud stones, brambles), drawn top to bottom.
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    char c = field.At(x, y);
                    float sx = x * cs - camX, sy = y * cs - camY;
                    uint h = Hash(x, y);
                    string key = field.GateKey(c);
                    bool hiddenSecret = (c == 'x' || c == 'u' || c == 'y' || c == 'z') && !Met(key);
                    if (c == '#' || hiddenSecret)
                    {
                        bool edge = field.At(x, y + 1) != '#';
                        var crown = (h & 1) == 0 ? new Color(58, 116, 64) : new Color(64, 124, 68);
                        float jx = (h >> 3) % 6 - 3, jy = (h >> 7) % 6 - 3;
                        if (edge) _d.Rect(sx + 2, sy + cs - 6, cs - 4, 8, new Color(30, 60, 36) * 0.6f);
                        _d.Dot(new Vector2(sx + cs / 2 + jx, sy + cs / 2 + jy - 2), cs * 0.62f, crown);
                        _d.Dot(new Vector2(sx + cs / 2 + jx - 5, sy + cs / 2 + jy - 7), cs * 0.25f, new Color(96, 156, 86));
                    }
                    else if (c == 't')
                    {
                        _d.Rect(sx + cs / 2 - 3, sy + cs / 2, 6, 14, new Color(110, 76, 48));
                        _d.Dot(new Vector2(sx + cs / 2, sy + cs / 2 - 6), cs * 0.6f, new Color(70, 136, 70));
                        _d.Dot(new Vector2(sx + cs / 2 - 5, sy + cs / 2 - 11), cs * 0.25f, new Color(120, 180, 100));
                    }
                    else if (c == 'c')
                    {
                        _d.Dot(new Vector2(sx + cs / 2, sy + cs / 2 + 2), cs * 0.36f, new Color(240, 245, 255));
                        _d.Dot(new Vector2(sx + cs / 2 - 8, sy + cs / 2 + 5), cs * 0.25f, new Color(240, 245, 255));
                        _d.Dot(new Vector2(sx + cs / 2 + 8, sy + cs / 2 + 5), cs * 0.25f, new Color(220, 228, 245));
                    }
                    else if (key != null && key != PipMapData.Bridge && !(c == 'x' || c == 'u' || c == 'y' || c == 'z') && !Met(key))
                    {
                        // Closed brambles: a thorny knot across the road.
                        _d.Rect(sx + 1, sy + 4, cs - 2, cs - 6, new Color(96, 56, 70));
                        _d.Rect(sx + 4, sy + 8, cs - 8, cs - 14, new Color(124, 72, 86));
                        for (int k = 0; k < 4; k++) _d.Triangle(sx + 1 + k * 8, sy - 2, 7, 8, new Color(150, 90, 100));
                        _d.Rect(sx + cs / 2 - 1, sy + 10, 2, 12, new Color(70, 40, 50));
                    }
                }

            // Region names
            foreach (var (name, rx, ry) in PipOverworld.Regions)
            {
                var at = S(new Vector2((rx + 0.5f) * field.CellSize, (ry + 0.5f) * field.CellSize));
                if (at.X < -200 || at.X > 1480 || at.Y < -40 || at.Y > 760) continue;
                _d.TextCentered(name, at, new Color(255, 250, 230, 210), 1.1f);
            }

            // Spots
            for (int i = 0; i < field.Spots.Count; i++)
            {
                var spot = field.Spots[i];
                var p = S(field.CenterOf(spot.Cell));
                if (p.X < -60 || p.X > 1340 || p.Y < -60 || p.Y > 780) continue;
                if (!SpotVisible(map, spot)) continue;
                DrawSpot(spot.Id, p, i == map.Spot, t);
            }

            // Pip and Mote
            var cp = S(map.Walker.Position);
            float hop = map.Walker.Moving ? MathF.Abs(MathF.Sin(map.Walker.Walked * 0.35f)) * 5f : MathF.Abs(MathF.Sin(t * 3f)) * 1.5f;
            int face = map.Walker.Facing.X < -0.1f ? -1 : 1;
            _d.Rect(cp.X - 9, cp.Y + 4, 18, 4, new Color(0, 0, 0, 60));
            _d.Rect(cp.X - 8, cp.Y - 16 - hop, 16, 18, PipPalette.Hero);
            _d.Rect(cp.X - 7, cp.Y - 22 - hop, 5, 6, PipPalette.HeroEar);
            _d.Rect(cp.X + 2, cp.Y - 22 - hop, 5, 6, PipPalette.HeroEar);
            _d.Rect(cp.X + (face > 0 ? 2 : -5), cp.Y - 12 - hop, 3, 4, PipPalette.Ink);
            _d.Rect(cp.X + (face > 0 ? 0 : -8), cp.Y - 6 - hop, 8, 7, PipPalette.HeroBelly);
            _d.Rect(cp.X - face * 14, cp.Y - 2 - hop, 8, 2, PipPalette.HeroEar);
            var motePos = new Vector2(cp.X - face * 18, cp.Y - 26 + MathF.Sin(t * 4f) * 3f);
            _d.Dot(motePos, 10f, PipPalette.MoteGlow * 0.45f);
            _batch.Draw(_d.Pixel, motePos, null, PipPalette.Mote, MathF.PI / 4f, new Vector2(0.5f), 6f, SpriteEffects.None, 0f);
            DrawBarkBubble(motePos + new Vector2(0, -16));

            DrawMapPanel(map);
        }

        /// <summary>Secret levels stay hidden until their secret exit is found; MOONLIT FALLS until Pip is close.</summary>
        private bool SpotVisible(PipMapSystem map, WorldMapSpot spot)
        {
            foreach (var (secret, from) in PipMapData.SecretExits)
                if (spot.Id == secret) return map.IsCleared(from + "*");
            if (spot.Id == PipMapData.Hidden)
                return _ctx.Save.IsCleared(spot.Id) || Vector2.Distance(map.Walker.Position, map.Field.CenterOf(spot.Cell)) < 7 * map.Field.CellSize;
            return true;
        }

        /// <summary>Joins a path cell to its path neighbours (so roads read as lines, not dots).</summary>
        private void Connect(WorldMapField field, int x, int y, float sx, float sy, float cs, Color c, string joins)
        {
            if (joins.IndexOf(field.At(x + 1, y)) >= 0) _d.Rect(sx + cs - 4, sy + 3, 5, cs - 6, c);
            if (joins.IndexOf(field.At(x - 1, y)) >= 0) _d.Rect(sx - 1, sy + 3, 5, cs - 6, c);
            if (joins.IndexOf(field.At(x, y + 1)) >= 0) _d.Rect(sx + 3, sy + cs - 4, cs - 6, 5, c);
            if (joins.IndexOf(field.At(x, y - 1)) >= 0) _d.Rect(sx + 3, sy - 1, cs - 6, 5, c);
        }

        private void DrawSpot(string id, Vector2 p, bool here, float t)
        {
            var save = _ctx.Save;
            if (here) _d.Dot(p, 26f + MathF.Sin(t * 5f) * 2f, new Color(255, 240, 170) * (90f / 255f));
            switch (id)
            {
                case PipMapData.Home:
                    _d.Rect(p.X - 20, p.Y - 10, 40, 26, new Color(214, 176, 124));
                    _d.Triangle(p.X - 26, p.Y - 32, 52, 22, new Color(176, 74, 64));
                    _d.Rect(p.X - 5, p.Y + 2, 10, 14, new Color(96, 64, 44));
                    _d.Rect(p.X + 9, p.Y - 4, 7, 7, new Color(250, 230, 150));
                    DrawDecor(p, t);
                    return;
                case PipMapData.Shop:
                    _d.Rect(p.X - 20, p.Y - 12, 40, 28, new Color(236, 196, 96));
                    for (int k = 0; k < 5; k++) _d.Rect(p.X - 24 + k * 10, p.Y - 20, 10, 9, k % 2 == 0 ? new Color(210, 80, 80) : new Color(250, 240, 230));
                    _d.Diamond(p + new Vector2(0, 2), 9f, PipPalette.Accent);
                    return;
                case PipMapData.Inn:
                    _d.Rect(p.X - 22, p.Y - 12, 44, 28, new Color(176, 136, 96));
                    _d.Triangle(p.X - 26, p.Y - 32, 52, 21, new Color(96, 120, 76));
                    _d.Rect(p.X - 18, p.Y - 6, 36, 10, new Color(250, 240, 210));
                    _d.TextCentered("INN", new Vector2(p.X, p.Y - 1), PipPalette.Ink, 0.7f, false);
                    if (save.InnPower != 0) _d.Dot(p + new Vector2(20, -26), 6f, PipPowers.Info((PipPower)save.InnPower).Accent);
                    return;
                case PipMapData.Bridge:
                    _d.Rect(p.X - 2, p.Y - 8, 4, 22, new Color(110, 76, 48));
                    _d.Rect(p.X - 16, p.Y - 20, 32, 16, new Color(214, 180, 120));
                    _d.TextCentered(save.SeedBridge ? "OK" : PipOverworld.BridgePrice.ToString(), new Vector2(p.X, p.Y - 12), PipPalette.Ink, 0.75f, false);
                    return;
            }
            var def = PipLevels.Get(id);
            if (def == null) return;
            var rec = save.Levels.TryGetValue(id, out var r) ? r : null;
            bool cleared = rec != null && rec.Cleared;
            var ring = def.Kind switch
            {
                PipLevelKind.Secret => new Color(180, 120, 230),
                PipLevelKind.Challenge => new Color(90, 150, 230),
                PipLevelKind.Bonus => new Color(110, 200, 110),
                PipLevelKind.Gauntlet => new Color(170, 60, 70),
                PipLevelKind.Boss => new Color(220, 90, 60),
                _ => new Color(230, 96, 86),
            };
            float rad = def.Kind == PipLevelKind.Boss ? 18f : 13f;
            _d.Dot(p + new Vector2(0, 3), rad + 3f, new Color(0, 0, 0, 70));
            _d.Dot(p, rad + 3f, PipPalette.Ink);
            _d.Dot(p, rad, cleared ? new Color(250, 210, 90) : ring);
            _d.Dot(p, rad - 5f, cleared ? new Color(255, 236, 160) : Color.Lerp(ring, Color.White, 0.25f));
            switch (def.Kind)
            {
                case PipLevelKind.Challenge:
                    _d.Diamond(p, 7f, PipPalette.Ink);
                    if (def.RewardBadge >= 0 && (save.BadgesOwned & (1 << def.RewardBadge)) != 0) _d.Diamond(p, 4f, PipPalette.Accent);
                    break;
                case PipLevelKind.Bonus:
                    _d.Rect(p.X - 3, p.Y - 6, 6, 10, PipPalette.Seed); _d.Rect(p.X - 5, p.Y - 3, 10, 5, PipPalette.Seed);
                    break;
                case PipLevelKind.Gauntlet:
                    for (int k = 0; k < 3; k++) _d.Triangle(p.X - 9 + k * 6, p.Y - 4, 6, 8, PipPalette.Ink);
                    break;
                case PipLevelKind.Boss:
                    _d.Rect(p.X - 11, p.Y - 1, 22, 9, PipPalette.Ink);
                    for (int k = 0; k < 4; k++) _d.Triangle(p.X - 11 + k * 5.5f, p.Y - 8, 6, 7, PipPalette.Ink);
                    break;
                case PipLevelKind.Secret:
                    _d.Rect(p.X - 1.5f, p.Y - 7, 3, 14, PipPalette.Ink); _d.Rect(p.X - 7, p.Y - 1.5f, 14, 3, PipPalette.Ink);
                    break;
                default:
                    _d.TextCentered(id.Substring(2), p, PipPalette.Ink, 0.8f, false);
                    break;
            }
            if (def.SunstoneCount > 0)
            {
                int stones = rec != null ? PipPickupSystem.CountBits(rec.Sunstones) : 0;
                for (int s = 0; s < 3; s++)
                    _batch.Draw(_d.Pixel, p + new Vector2(-12 + s * 12, rad + 9), null, s < stones ? PipPalette.Sunstone : new Color(40, 50, 40, 200), MathF.PI / 4f, new Vector2(0.5f), 7f, SpriteEffects.None, 0f);
            }
            foreach (var (_, from) in PipMapData.SecretExits)
                if (from == id && rec != null && rec.SecretExit) _d.Dot(p + new Vector2(rad, -rad), 5f, new Color(200, 150, 240));
        }

        /// <summary>Garden decorations bought for Wren's house.</summary>
        private void DrawDecor(Vector2 p, float t)
        {
            int d = _ctx.Save.Decor;
            if ((d & 1) != 0)
                for (int k = 0; k < 6; k++) _d.Rect(p.X - 26 + k * 5, p.Y + 18, 4, 4, k % 2 == 0 ? new Color(250, 120, 150) : new Color(255, 230, 110));
            if ((d & 2) != 0) { _d.Rect(p.X + 26, p.Y + 6, 14, 6, new Color(170, 170, 180)); _d.Rect(p.X + 28, p.Y + 6, 10, 3, new Color(120, 180, 230)); _d.Rect(p.X + 31, p.Y + 12, 4, 6, new Color(150, 150, 160)); }
            if ((d & 4) != 0)
            {
                var hub = new Vector2(p.X - 34, p.Y - 16);
                _d.Rect(hub.X - 2, hub.Y, 4, 26, new Color(200, 190, 170));
                for (int k = 0; k < 4; k++)
                {
                    float a = t * 2f + k * MathF.PI / 2f;
                    _d.Line(hub, hub + new Vector2(MathF.Cos(a), MathF.Sin(a)) * 12f, new Color(240, 236, 220), 3f);
                }
            }
            if ((d & 8) != 0) { _d.Rect(p.X + 14, p.Y - 46, 2, 18, new Color(90, 70, 50)); _d.Rect(p.X + 16, p.Y - 46, 14 + MathF.Sin(t * 3f) * 2f, 9, PipPalette.Mote); }
        }

        private void DrawMapPanel(PipMapSystem map)
        {
            var id = map.CurrentId;
            var lvl = id != null ? PipLevels.Get(id) : null;
            string title, line1 = "", line2 = "";
            if (lvl != null)
            {
                var rec = _ctx.Save.Levels.TryGetValue(id, out var rr) ? rr : null;
                title = lvl.Kind == PipLevelKind.Main || lvl.Kind == PipLevelKind.Boss ? $"{lvl.Id}  {lvl.Name}" : lvl.Name;
                line1 = lvl.Gimmick;
                if (lvl.Kind == PipLevelKind.Challenge && lvl.RewardBadge >= 0)
                    line2 = (_ctx.Save.BadgesOwned & (1 << lvl.RewardBadge)) != 0 ? $"BADGE WON: {PipBadges.All[lvl.RewardBadge].Name}" : $"PRIZE: THE {PipBadges.All[lvl.RewardBadge].Name} BADGE";
                else if (rec != null && rec.Cleared)
                {
                    line2 = $"BEST {FormatTime(rec.BestTime)}";
                    if (lvl.SunstoneCount > 0) line2 += $"   SUNSTONES {PipPickupSystem.CountBits(rec.Sunstones)}/3";
                    foreach (var (_, from) in PipMapData.SecretExits)
                        if (from == id) line2 += rec.SecretExit ? "   SECRET EXIT FOUND" : "   SECRET EXIT ?";
                }
                else line2 = "NOT CLEARED YET";
            }
            else if (id == PipMapData.Shop) { title = "BURR'S SHOP"; line1 = "Badges that change your moves, and things for Wren's garden."; }
            else if (id == PipMapData.Inn) { title = "THE MOSSY INN"; line1 = $"Pack a power-up for the next level ({PipOverworld.InnPrice} seeds)."; line2 = _ctx.Save.InnPower != 0 ? "PACKED: " + PipPowers.Info((PipPower)_ctx.Save.InnPower).Name : ""; }
            else if (id == PipMapData.Home) { title = "WREN'S HOUSE"; line1 = "Talk to Wren for a hint."; }
            else if (id == PipMapData.Bridge) { title = "SEED BRIDGE"; line1 = _ctx.Save.SeedBridge ? "A shortcut across the river." : $"Pay {PipOverworld.BridgePrice} seeds to build a shortcut across the river."; }
            else { title = "MOSSY VALE"; line1 = "Walk to a level and press " + Key(PipControls.Jump) + "."; }
            var r = new Rectangle(24, 20, 470, line2.Length > 0 ? 118 : 92);
            float widest = Math.Max(_d.Measure(line1, 1.05f).X, Math.Max(_d.Measure(line2, 1.05f).X, _d.Measure(title, 1.5f).X));
            r.Width = Math.Max(r.Width, (int)MathF.Ceiling(widest) + 40);
            _d.Panel(r, PipPalette.PanelFill, PipPalette.PanelBorder);
            _d.Text(title, new Vector2(r.X + 20, r.Y + 12), PipPalette.Accent, 1.5f);
            _d.Text(line1, new Vector2(r.X + 20, r.Y + 52), PipPalette.TextMain, 1.05f);
            if (line2.Length > 0) _d.Text(line2, new Vector2(r.X + 20, r.Y + 80), PipPalette.TextDim, 1.05f);

            var tr = new Rectangle(1040, 20, 216, 80);
            _d.Panel(tr, PipPalette.PanelFill, PipPalette.PanelBorder);
            _d.Text($"SEEDS {_ctx.Save.Seeds}", new Vector2(tr.X + 18, tr.Y + 12), PipPalette.Seed, 1.2f);
            _d.Text($"SUNSTONES {_ctx.Save.TotalSunstones()}/{PipLevels.TotalSunstones}", new Vector2(tr.X + 18, tr.Y + 44), PipPalette.Sunstone, 1.2f);
            if (_ctx.Overlay == PipOverlay.None && !_ctx.DialogueOpen)
            {
                string go = lvl != null ? "PLAY" : id == PipMapData.Shop || id == PipMapData.Inn ? "ENTER" : id == PipMapData.Home ? "TALK" : id == PipMapData.Bridge ? (_ctx.Save.SeedBridge ? "LOOK" : "BUILD") : null;
                if (go != null) Hints(InputDeviceTracker.IsGamepad ? "STICK" : "ARROWS", "WALK", Key(PipControls.Jump), go, InputDeviceTracker.IsGamepad ? "START" : Key(PipControls.Pause), "MENU");
                else Hints(InputDeviceTracker.IsGamepad ? "STICK" : "ARROWS", "WALK", InputDeviceTracker.IsGamepad ? "START" : Key(PipControls.Pause), "MENU");
            }
        }

        /// <summary>Mote's current bark as a small bubble above <paramref name="anchor"/> (screen pixels). Never blocks play.</summary>
        private void DrawBarkBubble(Vector2 anchor)
        {
            var q = _ctx.Barks?.Queue;
            var bark = q?.Current;
            if (bark == null) return;
            float a = q.Alpha;
            string shown = bark.Text.Substring(0, Math.Min(bark.Text.Length, q.Revealed));
            var lines = _d.Wrap(bark.Text, 320, 1f);
            float w = 0f;
            foreach (var l in lines) w = Math.Max(w, _d.Measure(l, 1f).X);
            int bw = (int)w + 24, bh = 14 + lines.Count * 22;
            int bx = (int)Math.Clamp(anchor.X - bw / 2f, 8, 1272 - bw), by = (int)Math.Clamp(anchor.Y - bh - 10, 8, 700 - bh);
            var r = new Rectangle(bx, by, bw, bh);
            _d.Panel(r, new Color(250, 248, 236) * a, new Color(60, 50, 60) * a);
            float tipX = Math.Clamp(anchor.X, r.X + 10, r.Right - 18);
            if (anchor.Y > r.Bottom) _d.Triangle(tipX - 6, r.Bottom - 1, 12, 8, new Color(250, 248, 236) * a, down: true);
            int left = shown.Length;
            float y = r.Y + 7;
            foreach (var l in lines)
            {
                string part = l.Substring(0, Math.Min(l.Length, Math.Max(0, left)));
                _d.Text(part, new Vector2(r.X + 12, y), new Color(40, 34, 44) * a, 1f, false);
                left -= l.Length + 1;
                y += 22;
            }
        }
    }
}
