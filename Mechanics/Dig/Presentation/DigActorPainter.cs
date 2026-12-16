using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Dig.Data;
using ECS_Base.Mechanics.Dig.Systems;
using ECS_Base.Mechanics.Dig.Presentation.Sprites;
using ECS_Base.Mechanics.Dig.Presentation.Ui;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Rendering.Components;

namespace ECS_Base.Mechanics.Dig.Presentation
{
    /// <summary>
    /// Draws every Dig actor and structure as pixel sprites in the active style (inside the camera-transformed,
    /// point-sampled terrain batch): outpost / dropship, mine supports, rails and lanterns at relays, the surface
    /// lift, relays, shop crates, wares and keeper, ore bars, the relic, enemies (bat, crawler, burrower, nest heart),
    /// bombs and the animated miner with the tool in hand, grapple line and dig bracket. Structures only paint air
    /// cells, so nothing drawn here ever covers rock or ore. The ShapeComponent rectangles are hidden meanwhile.
    /// </summary>
    public sealed partial class DigActorPainter : System.IDisposable
    {
        /// <summary>World restarts (every Dig screen change) drop this: free the GPU objects it made (the white pixel is shared).</summary>
        public void Dispose()
        {
            _bank.Dispose();
            _font.Dispose();
        }

        private readonly Texture2D _pixel;
        private readonly DigSpriteBank _bank;
        private readonly DigPixelFont _font;
        private readonly DigPropAnimator _props = new DigPropAnimator();
        private readonly System.Diagnostics.Stopwatch _clock = System.Diagnostics.Stopwatch.StartNew();
        private DigWorldComponent _map;
        private bool _hasMap;
        private SpriteBatch _batch;

        public DigActorPainter(GraphicsDevice graphicsDevice)
        {
            _pixel = ECS_Base.Mechanics.Rendering.WhitePixel.For(graphicsDevice);
            _bank = new DigSpriteBank(graphicsDevice);
            DigArtAssets.EnsureLoaded(graphicsDevice); // hand-drawn sheets/tiles, before the first terrain raster
            _font = new DigPixelFont(graphicsDevice);
        }

        public void Draw(SpriteBatch batch, World world, IDigArtStyle style) => Draw(batch, world, style, default, Rectangle.Empty);

        public void Draw(SpriteBatch batch, World world, IDigArtStyle style, in DigShadeContext context, Rectangle visible)
        {
            _batch = batch;
            _hasMap = Systems.DigWorldUtils.TryGetWorld(world, out _, out _map);
            var p = style.Actors;
            float time = (float)_clock.Elapsed.TotalSeconds;
            bool carved = style.Kind == DigArtStyleKind.Carved;

            DrawOutposts(world, time);
            if (carved && context.Cells != null && !visible.IsEmpty)
                _props.Draw(this, context, visible, time);

            foreach (var e in world.Query<DigDepositPointComponent, PositionComponent>())
            {
                var deposit = world.GetComponent<DigDepositPointComponent>(e);
                var pos = world.GetComponent<PositionComponent>(e).Value;
                if (deposit.IsSurface) DrawLift(style, (int)pos.X, (int)pos.Y, time);
                else DrawRelay(style, (int)pos.X, (int)pos.Y, time, deposit.ConversionRate);
            }

            foreach (var e in world.Query<DigLiftCageComponent, PositionComponent>())
            {
                var cage = world.GetComponent<DigLiftCageComponent>(e);
                var pos = world.GetComponent<PositionComponent>(e).Value;
                DrawShiftLift((int)pos.X, (int)pos.Y, cage.Arrived, cage.Station, time);
            }

            foreach (var e in world.Query<DigPickupComponent, PositionComponent>())
            {
                var pickup = world.GetComponent<DigPickupComponent>(e);
                var pos = world.GetComponent<PositionComponent>(e).Value;
                if (pickup.Kind == DigPickupKind.Fuel) DrawFuelCan((int)pos.X, (int)pos.Y, time);
                else DrawChargeCrate((int)pos.X, (int)pos.Y, time);
            }

            foreach (var e in world.Query<DigRescueSpotComponent, PositionComponent>())
                DrawRescueCell(world.GetComponent<PositionComponent>(e).Value, time);

            foreach (var e in world.Query<DigShopkeeperComponent, PositionComponent>())
                DrawKeeper(style, world.GetComponent<PositionComponent>(e).Value, time, e.Id);

            // One counter per shop (crates in a row, a board over it); its wares stand on top.
            foreach (var e in world.Query<DigShopCounterComponent, PositionComponent, ColliderComponent>())
                DrawCounter(style, world.GetComponent<DigShopCounterComponent>(e), world.GetComponent<PositionComponent>(e).Value, world.GetComponent<ColliderComponent>(e).Bounds.Width);

            foreach (var e in world.Query<DigShopItemComponent, PositionComponent>())
            {
                var item = world.GetComponent<DigShopItemComponent>(e);
                var pos = world.GetComponent<PositionComponent>(e).Value;
                // The ware's 4x5 box sits on the counter top; the 5x5 sprite fills it.
                int x = (int)pos.X, y = (int)pos.Y;
                if (!item.Purchased) Sprite(style, "ware-" + item.Type, DigSpritePalettes.WareMask(item.Type), DigSpriteFamily.Ware, (int)item.Type, x, y, false, null);
                else Fill(x + 1, y + 4, 3, 1, new Color(90, 80, 70)); // SOLD: an empty tag
            }

            foreach (var e in world.Query<DigResourceBarComponent, PositionComponent>())
            {
                var bar = world.GetComponent<DigResourceBarComponent>(e);
                var pos = world.GetComponent<PositionComponent>(e).Value;
                Vector2 size = world.TryGetComponent<ShapeComponent>(e, out var shape) ? shape.Size : new Vector2(6, 3);
                DrawBar(bar, pos, size, p, time);
            }

            foreach (var e in world.Query<DigRelicComponent, PositionComponent>())
            {
                var pos = world.GetComponent<PositionComponent>(e).Value;
                int bob = (int)MathF.Round(MathF.Sin(time * 2.4f) * 1f);
                Sprite(style, "relic", DigSprites.Relic, DigSpriteFamily.Relic, 0, (int)pos.X, (int)pos.Y - 1 + bob, false, Color.White);
                if (((int)(time * 3f) % 4) == 0) Fill((int)pos.X + 3, (int)pos.Y - 2 + bob, 1, 1, Color.White);
            }

            foreach (var e in world.Query<DigEnemyComponent, PositionComponent>())
            {
                var enemy = world.GetComponent<DigEnemyComponent>(e);
                var pos = world.GetComponent<PositionComponent>(e).Value;
                bool flash = enemy.HitFlash > 0f || IsFlashing(world, e);
                switch (enemy.Kind)
                {
                    case DigEnemyKind.Bat:
                    {
                        int f = ((int)(time * 12f + e.Id)) % 4;
                        var mask = f == 0 ? DigSprites.BatUp : f == 2 ? DigSprites.BatDown : DigSprites.BatMid;
                        Sprite(style, "bat-" + f, mask, DigSpriteFamily.Bat, 0, (int)pos.X, (int)pos.Y - 1, false, flash ? Color.White : (Color?)null);
                        break;
                    }
                    case DigEnemyKind.Crawler:
                    {
                        int dir = world.TryGetComponent<DigCrawlerComponent>(e, out var crawler) ? crawler.Direction : 1;
                        int f = ((int)(pos.X * 0.7f)) & 1;
                        Sprite(style, "crawler-" + f, f == 0 ? DigSprites.Crawler0 : DigSprites.Crawler1, DigSpriteFamily.Crawler, 0, (int)pos.X, (int)pos.Y, dir < 0, flash ? Color.White : (Color?)null);
                        break;
                    }
                    case DigEnemyKind.Burrower:
                    {
                        // In its tunnel it is not seen, only the dirt it churns; the body shows where it breaks into a cave.
                        if (DigWorldUtils.TryGetWorld(world, out _, out var rockMap) && DigCritterSystem.IsInRock(rockMap, (int)pos.X + 3, (int)pos.Y + 3))
                        {
                            Churn(new Vector2(pos.X + 3, pos.Y + 3), time, e.Id, flash);
                            break;
                        }
                        var heading = world.TryGetComponent<DigBurrowerComponent>(e, out var burrower) ? burrower.Heading : Vector2.UnitX;
                        int f = ((int)(time * 10f)) & 1;
                        var mask = f == 0 ? DigSprites.Burrower0 : DigSprites.Burrower1;
                        string dirKey;
                        if (MathF.Abs(heading.X) >= MathF.Abs(heading.Y))
                        {
                            dirKey = heading.X < 0 ? "l" : "r";
                            if (heading.X < 0) mask = DigMask.FlipHorizontal(mask);
                        }
                        else
                        {
                            dirKey = heading.Y < 0 ? "u" : "d";
                            mask = DigMask.RotateClockwise(mask);
                            if (heading.Y < 0) mask = DigMask.FlipVertical(mask);
                        }
                        Sprite(style, "burrower-" + f + dirKey, mask, DigSpriteFamily.Burrower, 0, (int)pos.X, (int)pos.Y, false, flash ? Color.White : (Color?)null);
                        break;
                    }
                    case DigEnemyKind.NestHeart:
                        DrawNestHeart(pos, time, flash, enemy.Health / Math.Max(0.01f, enemy.MaxHealth));
                        break;
                    default:
                        DrawCritter(world, e, enemy, pos, style, time, flash);
                        break;
                }
            }
            DrawCritterExtras(world, time);

            foreach (var e in world.Query<DigBombComponent, PositionComponent>())
            {
                var bomb = world.GetComponent<DigBombComponent>(e);
                var pos = world.GetComponent<PositionComponent>(e).Value;
                bool hot = bomb.Fuse < 0.6f && ((int)(time * 16f) & 1) == 0;
                int x = (int)pos.X, y = (int)pos.Y - 2;
                Sprite(style, "bomb", DigSprites.Bomb, DigSpriteFamily.Bomb, 0, x, y, false, hot ? p.BombFuse : (Color?)null);
                Fill(x + 3, y - 1, 1, 1, ((int)(time * 20f) & 1) == 0 ? Color.White : new Color(255, 200, 80)); // fuse spark
            }

            foreach (var e in world.Query<DigPlayerComponent, PositionComponent>())
                DrawMiner(world, e, style, time);
        }

        // ---------------- miner ----------------

        private void DrawMiner(World world, Entity e, IDigArtStyle style, float time)
        {
            var player = world.GetComponent<DigPlayerComponent>(e);
            var pos = world.GetComponent<PositionComponent>(e).Value;
            var bounds = world.TryGetComponent<ColliderComponent>(e, out var collider) ? collider.Bounds : new Rectangle(0, 0, 6, 10);
            DigMinerAnimInput input;
            if (world.TryGetComponent<DigMinerAnimStateComponent>(e, out var anim) && anim.Input.Facing != 0) input = anim.Input;
            else input = new DigMinerAnimInput { Facing = player.Facing == 0 ? 1 : player.Facing, Grounded = true, Aim = player.AimDirection, Tool = player.SelectedTool, SwingProgress = -1f, Time = time };

            var frame = DigMinerAnimator.Select(input);
            if (style.Kind != DigArtStyleKind.Classic && DigArtAssets.Loaded)
            {
                DrawSheetMiner(world, e, style, player, pos, bounds, input, frame, time);
                return;
            }
            var mask = DigMinerAnimator.Mask(frame);
            bool left = DigMinerAnimator.FacesLeft(input, frame);
            int width = DigSpriteBank.MaskWidth(mask);
            int sx = (int)MathF.Round(pos.X + bounds.X + bounds.Width / 2f) - width / 2;
            int sy = (int)MathF.Round(pos.Y + bounds.Y + bounds.Height) - mask.Length;
            bool flash = IsFlashing(world, e);

            var hand = DigMinerAnimator.Hand(frame);
            var handWorld = new Point(sx + (left ? width - 1 - hand.X : hand.X), sy + hand.Y);
            var center = new Vector2(pos.X + bounds.X + bounds.Width / 2f, pos.Y + bounds.Y + bounds.Height / 2f);

            if (!input.Dead && input.GrappleAttached)
                Rope(handWorld, input.GrappleAnchor);

            // Pick carried on the back behind the body.
            if (!input.Dead && input.Tool == DigToolType.Pickaxe && frame.Pose != DigMinerPose.Swing)
            {
                int bx = sx + (left ? width - 3 : 2), by = sy + 4;
                Pick(new Point(bx, by), left ? -MathF.PI * 0.3f : -MathF.PI * 0.7f, 5, 3);
            }

            if (flash) SpriteSilhouette(DigMinerAnimator.MaskKey(frame), mask, sx, sy, left, Color.White);
            else Sprite(style, DigMinerAnimator.MaskKey(frame), mask, DigSpriteFamily.Miner, 0, sx, sy, left, null);

            if (input.Dead) return;
            float aimAngle = MathF.Atan2(input.Aim.Y, input.Aim.X);
            int side = left ? -1 : 1;
            switch (input.Tool)
            {
                case DigToolType.Pickaxe when frame.Pose == DigMinerPose.Swing:
                {
                    float wind = aimAngle - side * 2.9f;
                    float s = input.SwingProgress;
                    float angle = s < 0.35f ? wind + side * 0.3f * (s / 0.35f) : MathHelper.Lerp(wind, aimAngle + side * 0.15f, MathHelper.Clamp((s - 0.35f) / 0.2f, 0f, 1f));
                    Pick(handWorld, angle, 6, 5);
                    break;
                }
                case DigToolType.Drill:
                {
                    int jitter = input.Drilling && ((int)(time * 30f) & 1) == 0 ? 1 : 0;
                    Drill(handWorld, aimAngle, jitter, input.Drilling, time);
                    break;
                }
                case DigToolType.Grapple when !input.GrappleAttached:
                    LineAt(handWorld, aimAngle, 3, new Color(70, 74, 86));
                    var tip = Along(handWorld, aimAngle, 3);
                    Fill(tip.X, tip.Y, 1, 1, new Color(210, 214, 226));
                    break;
                case DigToolType.Bomb:
                    Sprite(style, "bomb", DigSprites.Bomb, DigSpriteFamily.Bomb, 0, handWorld.X - 2, handWorld.Y - 4, false, null);
                    break;
            }

            // Dig bracket: where the next bite lands.
            if (input.Tool == DigToolType.Pickaxe || input.Tool == DigToolType.Drill)
            {
                var target = center + input.Aim * player.MiningReach;
                int r = input.Tool == DigToolType.Drill ? 2 : 3;
                float pulse = 0.55f + 0.25f * MathF.Sin(time * 8f);
                Bracket((int)MathF.Round(target.X), (int)MathF.Round(target.Y), r, style.Actors.Lamp * pulse);
            }
        }

        /// <summary>The hand-drawn miner (Content/Dig/Art/miner.png): pick baked into the frames, the other tools drawn
        /// at the sheet's glove point.</summary>
        private void DrawSheetMiner(World world, Entity e, IDigArtStyle style, DigPlayerComponent player, Vector2 pos, Rectangle bounds, DigMinerAnimInput input, DigMinerFrame frame, float time)
        {
            bool flash = IsFlashing(world, e);
            var sheet = DigArtAssets.MinerSheet(flash);
            int index = DigMinerSheet.Frame(frame, input);
            bool left = DigMinerAnimator.FacesLeft(input, frame);
            if (frame.Pose == DigMinerPose.WallSlide && player.WallDirection != 0) left = player.WallDirection < 0;
            int sx = (int)MathF.Round(pos.X + bounds.X + bounds.Width / 2f) - DigMinerSheet.CenterX;
            int sy = (int)MathF.Round(pos.Y + bounds.Y + bounds.Height) - DigMinerSheet.FrameHeight;
            if (left) sx += 1; // the body is centred on x 12 of 24: keep it over the collider when mirrored
            var hand = DigMinerSheet.Hand(index);
            var handWorld = new Point(sx + (left ? DigMinerSheet.FrameWidth - 1 - hand.X : hand.X), sy + hand.Y);
            var center = new Vector2(pos.X + bounds.X + bounds.Width / 2f, pos.Y + bounds.Y + bounds.Height / 2f);

            if (!input.Dead && input.GrappleAttached)
                Rope(handWorld, input.GrappleAnchor);

            var source = new Rectangle(index * DigMinerSheet.FrameWidth, 0, DigMinerSheet.FrameWidth, DigMinerSheet.FrameHeight);
            // SCANNER keeps its look: the miner reads as a cyan-tinted scan.
            Color tint = flash ? Color.White : style.Kind == DigArtStyleKind.Scanner ? new Color(150, 255, 240) : Color.White;
            _batch.Draw(sheet, new Vector2(sx, sy), source, tint, 0f, Vector2.Zero, 1f, left ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0f);

            if (input.Dead) return;
            float aimAngle = MathF.Atan2(input.Aim.Y, input.Aim.X);
            switch (input.Tool)
            {
                case DigToolType.Drill:
                {
                    int jitter = input.Drilling && ((int)(time * 30f) & 1) == 0 ? 1 : 0;
                    Drill(handWorld, aimAngle, jitter, input.Drilling, time);
                    break;
                }
                case DigToolType.Grapple when !input.GrappleAttached:
                    LineAt(handWorld, aimAngle, 3, new Color(70, 74, 86));
                    var tip = Along(handWorld, aimAngle, 3);
                    Fill(tip.X, tip.Y, 1, 1, new Color(210, 214, 226));
                    break;
                case DigToolType.Bomb:
                    Sprite(style, "bomb", DigSprites.Bomb, DigSpriteFamily.Bomb, 0, handWorld.X - 2, handWorld.Y - 4, false, null);
                    break;
            }

            if (input.Tool == DigToolType.Pickaxe || input.Tool == DigToolType.Drill)
            {
                var target = center + input.Aim * player.MiningReach;
                int r = input.Tool == DigToolType.Drill ? 2 : 3;
                float pulse = 0.55f + 0.25f * MathF.Sin(time * 8f);
                Bracket((int)MathF.Round(target.X), (int)MathF.Round(target.Y), r, style.Actors.Lamp * pulse);
            }
        }

        private void Pick(Point hand, float angle, int handle, int head)
        {
            var wood = new Color(156, 104, 62);
            var woodDark = new Color(104, 66, 42);
            var steel = new Color(196, 202, 216);
            var steelDark = new Color(118, 124, 140);
            for (int i = 0; i <= handle; i++)
            {
                var pt = Along(hand, angle, i);
                Fill(pt.X, pt.Y, 1, 1, (i & 1) == 0 ? wood : woodDark);
            }
            var end = Along(hand, angle, handle);
            float perp = angle + MathF.PI / 2f;
            for (int i = -head / 2 - 1; i <= head / 2 + 1; i++)
            {
                var pt = Along(end, perp, i);
                bool tipPixel = Math.Abs(i) > head / 2;
                Fill(pt.X, pt.Y, 1, 1, tipPixel ? Color.White : (i < 0 ? steelDark : steel));
            }
        }

        private void Drill(Point hand, float angle, int jitter, bool running, float time)
        {
            var body = new Color(238, 188, 60);
            var bodyDark = new Color(170, 118, 36);
            var bit = new Color(190, 196, 210);
            float perp = angle + MathF.PI / 2f;
            var start = Along(hand, angle, jitter);
            for (int i = 0; i < 4; i++)
            {
                var a = Along(start, angle, i);
                var b = Along(a, perp, 1);
                Fill(a.X, a.Y, 1, 1, body);
                Fill(b.X, b.Y, 1, 1, bodyDark);
            }
            for (int i = 4; i < 7; i++)
            {
                var a = Along(start, angle, i);
                bool spin = running && (((int)(time * 40f) + i) & 1) == 0;
                Fill(a.X, a.Y, 1, 1, spin ? Color.White : bit);
            }
        }

        private void Rope(Point from, Vector2 anchor)
        {
            int x0 = from.X, y0 = from.Y, x1 = (int)MathF.Round(anchor.X), y1 = (int)MathF.Round(anchor.Y);
            int dx = Math.Abs(x1 - x0), dy = -Math.Abs(y1 - y0), sx = x0 < x1 ? 1 : -1, sy = y0 < y1 ? 1 : -1, err = dx + dy, i = 0;
            while (true)
            {
                Fill(x0, y0, 1, 1, (i++ % 3) == 0 ? new Color(120, 104, 84) : new Color(214, 198, 166));
                if (x0 == x1 && y0 == y1) break;
                int e2 = 2 * err;
                if (e2 >= dy) { err += dy; x0 += sx; }
                if (e2 <= dx) { err += dx; y0 += sy; }
            }
            Fill(x1 - 1, y1, 3, 1, new Color(210, 214, 226));
            Fill(x1, y1 - 1, 1, 3, new Color(210, 214, 226));
        }

        private void Bracket(int cx, int cy, int r, Color color)
        {
            Fill(cx - r, cy - r, 2, 1, color); Fill(cx - r, cy - r, 1, 2, color);
            Fill(cx + r - 1, cy - r, 2, 1, color); Fill(cx + r, cy - r, 1, 2, color);
            Fill(cx - r, cy + r, 2, 1, color); Fill(cx - r, cy + r - 1, 1, 2, color);
            Fill(cx + r - 1, cy + r, 2, 1, color); Fill(cx + r, cy + r - 1, 1, 2, color);
        }

        // ---------------- structures ----------------

        private void DrawOutposts(World world, float time)
        {
            foreach (var e in world.Query<DigOutpostComponent, PositionComponent>())
            {
                var pos = world.GetComponent<PositionComponent>(e).Value;
                int left = (int)pos.X, ground = (int)pos.Y;
                var steel = new Color(70, 76, 92);
                var steelLight = new Color(116, 124, 142);
                var steelDark = new Color(40, 42, 54);
                var orange = new Color(236, 118, 44);

                // Prison fence on the left, wire between posts.
                for (int x = left - 22; x <= left - 2; x += 5)
                    FillAir(x, ground - 9, 1, 9, steelLight);
                FillAir(left - 22, ground - 8, 21, 1, new Color(96, 100, 118));
                FillAir(left - 22, ground - 5, 21, 1, new Color(96, 100, 118));
                for (int x = left - 21; x < left - 2; x += 2) FillAir(x, ground - 9, 1, 1, new Color(150, 150, 166)); // barbs

                // Landing pad with hazard edge.
                FillAir(left + 2, ground - 2, 46, 2, steelDark);
                for (int x = left + 2; x < left + 48; x += 4) { FillAir(x, ground - 2, 2, 1, new Color(236, 182, 40)); FillAir(x + 2, ground - 2, 2, 1, new Color(30, 28, 26)); }

                // Dropship: hull, tapered nose, prison stripe, cockpit, legs, engine glow.
                int hx = left + 6, hy = ground - 14;
                FillAir(hx + 2, hy, 30, 2, steelLight);
                FillAir(hx, hy + 2, 36, 7, steel);
                FillAir(hx + 36, hy + 3, 3, 5, steel);
                FillAir(hx + 39, hy + 4, 2, 3, steel);
                FillAir(hx, hy + 9, 34, 1, steelDark);
                FillAir(hx, hy + 5, 39, 1, orange);
                FillAir(hx + 31, hy + 2, 6, 2, new Color(90, 220, 255));
                FillAir(hx + 32, hy + 2, 2, 1, new Color(210, 250, 255));
                FillAir(hx + 6, hy + 10, 1, 2, steelDark);
                FillAir(hx + 28, hy + 10, 1, 2, steelDark);
                FillAir(hx - 3, hy + 3, 3, 5, steelDark);
                bool flicker = ((int)(time * 9f) & 1) == 0;
                FillAir(hx - 5, hy + 4, 2, 3, flicker ? new Color(255, 170, 80) : new Color(255, 110, 60));
                _font.Draw(_batch, "D-7", new Vector2(hx + 6, hy + 2), new Color(28, 30, 40), 1);
                // Warning light on the tail.
                if (((int)(time * 2f) & 1) == 0) FillAir(hx + 2, hy - 1, 1, 1, new Color(255, 70, 50));

                // Floodlight mast on the right.
                int mx = left + 56;
                FillAir(mx, ground - 22, 1, 22, steelLight);
                FillAir(mx - 2, ground - 23, 5, 2, steelDark);
                FillAir(mx - 1, ground - 21, 3, 1, new Color(255, 244, 200));
            }
        }

        private void DrawLift(IDigArtStyle style, int x, int y, float time)
        {
            var steel = new Color(120, 128, 146);
            var steelDark = new Color(62, 66, 80);
            var hazard = new Color(236, 182, 40);
            int left = x - 3, right = x + 8, top = y - 2, floor = y + 10;
            // Cable up to a gantry with a pulley.
            int gantry = Math.Min(top - 6, Systems.DigRunFactory.SurfaceY - 16);
            FillAir(x + 2, gantry, 1, top - gantry, new Color(180, 176, 160));
            FillAir(left - 2, gantry - 1, right - left + 5, 1, steel);
            FillAir(left - 2, gantry, 1, top - gantry, steelDark);
            FillAir(right + 2, gantry, 1, top - gantry, steelDark);
            bool spin = ((int)(time * 6f) & 1) == 0;
            FillAir(x + 1, gantry - 2, 3, 3, steelDark);
            FillAir(x + 2, gantry - 1, 1, 1, spin ? Color.White : steel);
            // Cage.
            FillAir(left, top, right - left + 1, 1, steel);
            FillAir(left, top, 1, floor - top, steel);
            FillAir(right, top, 1, floor - top, steel);
            for (int gx = left + 2; gx < right; gx += 2) FillAir(gx, top + 1, 1, floor - top - 1, new Color(70, 76, 92, 255));
            for (int fx = left; fx <= right; fx += 2) { FillAir(fx, floor - 1, 1, 1, hazard); FillAir(fx + 1, floor - 1, 1, 1, new Color(30, 28, 26)); }
            // Beacon + sign.
            bool blink = ((int)(time * 2.5f) & 1) == 0;
            FillAir(x + 2, top - 1, 1, 1, blink ? style.Actors.DepositCore : style.Actors.DepositGlow);
            _font.Draw(_batch, "LIFT", new Vector2(left - 7, gantry - 10), new Color(140, 255, 215), 1, new Color(10, 20, 18));
        }

        /// <summary>A shift lift cage standing on <paramref name="floor"/>: cable up to a pulley in the rock, steel cage with
        /// mesh, hazard sill. The bottom lift blinks an amber beacon under a LIFT plate; a STATION lift adds lamp posts
        /// with green lamps, chasing roof lights and a lit STATION sign. The arrival cage stands open and dark.</summary>
        private void DrawShiftLift(int x, int floor, bool arrived, bool station, float time)
        {
            var steel = new Color(120, 128, 146);
            var steelLight = new Color(168, 176, 192);
            var steelDark = new Color(62, 66, 80);
            var mesh = new Color(78, 84, 100);
            var hazard = new Color(236, 182, 40);
            var mint = new Color(120, 240, 200);
            int left = x - 8, right = x + 8, top = floor - 18;

            // Cable up into the rock, pulley block where it meets it.
            int ceiling = top - 1;
            for (int k = 0; k < 90 && IsAirAt(x, ceiling - 1); k++) ceiling--;
            FillAir(x, ceiling + 3, 1, top - ceiling - 3, new Color(176, 170, 152));
            FillAir(x - 2, ceiling, 5, 3, steelDark);
            FillAir(x - 1, ceiling + 1, 3, 1, ((int)(time * 6f) & 1) == 0 && !arrived ? steelLight : steel);

            // Cage: roof beam, posts, mesh, sill.
            FillAir(left - 1, top - 2, right - left + 3, 2, steel);
            FillAir(left - 1, top - 2, right - left + 3, 1, steelLight);
            FillAir(left, top, 1, floor - top, steel);
            FillAir(right, top, 1, floor - top, steel);
            FillAir(left + 1, top, 1, floor - top, steelDark);
            int meshTop = arrived ? top + 1 : top + 1, meshBottom = arrived ? top + 6 : floor - 1; // arrived: the gate is up
            for (int gx = left + 3; gx < right; gx += 3) FillAir(gx, meshTop, 1, meshBottom - meshTop, mesh);
            FillAir(left + 1, top + 6, right - left - 1, 1, steelDark); // gate rail
            for (int fx = left; fx <= right; fx += 2) { FillAir(fx, floor - 1, 1, 1, hazard); FillAir(fx + 1, floor - 1, 1, 1, new Color(30, 28, 26)); }
            if (arrived) return;

            if (!station)
            {
                bool blink = ((int)(time * 2.5f) & 1) == 0;
                FillAir(x - 1, top - 4, 3, 2, steelDark);
                FillAir(x, top - 4, 1, 1, blink ? new Color(255, 190, 70) : new Color(120, 70, 20));
                // LIFT plate hung over the cage.
                int px0 = x - 10, py0 = top - 15;
                FillAir(px0, py0, 21, 9, new Color(30, 32, 40));
                FillAir(px0, py0, 21, 1, steel);
                FillAir(x - 6, py0 + 9, 1, 4, steelDark);
                FillAir(x + 6, py0 + 9, 1, 4, steelDark);
                if (IsAirAt(px0 + 2, py0 + 2)) _font.Draw(_batch, "LIFT", new Vector2(px0 + 2, py0 + 1), new Color(255, 190, 70), 1);
                return;
            }

            // STATION: chasing roof lights, lamp posts with green lamps, lit sign above.
            int chase = (int)(time * 8f) % 5;
            for (int i = 0; i < 5; i++)
                FillAir(left + 1 + i * 3, top - 3, 2, 1, i == chase ? Color.White : mint);
            foreach (int px in new[] { left - 7, right + 6 })
            {
                FillAir(px, floor - 22, 2, 22, steelDark);
                FillAir(px, floor - 22, 1, 22, steel);
                FillAir(px - 1, floor - 25, 4, 3, new Color(40, 60, 54));
                FillAir(px, floor - 24, 2, 1, ((int)(time * 1.5f + px) & 1) == 0 ? Color.White : mint);
            }
            int sw = 41, sx = x - sw / 2, sy = top - 15;
            FillAir(sx, sy, sw, 10, new Color(18, 44, 38));
            FillAir(sx, sy, sw, 1, mint);
            FillAir(sx, sy + 9, sw, 1, new Color(40, 110, 90));
            if (IsAirAt(sx + 2, sy + 2)) _font.Draw(_batch, "STATION", new Vector2(sx + 2, sy + 2), mint, 1, new Color(6, 20, 16));
        }

        /// <summary>Fuel canister (4x6 box at its position): an amber jerrycan with a dark handle and a travelling glint.</summary>
        private void DrawFuelCan(int x, int y, float time)
        {
            var body = new Color(236, 162, 40);
            var shade = new Color(160, 96, 24);
            Fill(x + 1, y - 1, 2, 1, new Color(50, 44, 40));      // handle
            Fill(x, y, 4, 6, shade);
            Fill(x, y, 3, 5, body);
            Fill(x + 3, y, 1, 1, new Color(50, 44, 40));          // spout
            Fill(x + 1, y + 2, 1, 2, new Color(255, 230, 150));   // stamped cross
            if (((int)(time * 2f + x) % 4) == 0) Fill(x, y, 1, 1, Color.White);
        }

        /// <summary>Bomb charge (4x4 box): a small crate with a charge and a sparking fuse on top.</summary>
        private void DrawChargeCrate(int x, int y, float time)
        {
            var wood = new Color(130, 88, 52);
            var woodDark = new Color(80, 52, 32);
            Fill(x - 1, y + 1, 6, 3, woodDark);
            Fill(x - 1, y + 1, 6, 1, wood);
            Fill(x, y + 2, 4, 1, wood);
            Fill(x + 1, y - 1, 2, 2, new Color(60, 56, 64));       // charge
            Fill(x + 2, y - 2, 1, 1, ((int)(time * 10f) & 1) == 0 ? new Color(255, 200, 80) : new Color(255, 120, 60));
        }

        /// <summary>Rescue spot (placeholder until inmates): a barred cell niche with a slumped figure and a warning lamp.</summary>
        private void DrawRescueCell(Vector2 pos, float time)
        {
            int x = (int)pos.X, y = (int)pos.Y; // 6x10 box
            var bar = new Color(130, 136, 150);
            FillAir(x - 2, y - 2, 10, 1, bar);
            FillAir(x + 1, y + 4, 3, 6, new Color(236, 112, 38)); // inmate in prison orange
            FillAir(x + 1, y + 2, 3, 2, new Color(220, 180, 150));
            for (int bx = x - 2; bx <= x + 7; bx += 2) FillAir(bx, y - 1, 1, 11, bar);
            if (((int)(time * 2f) & 1) == 0) FillAir(x + 2, y - 4, 2, 1, new Color(255, 80, 60));
        }

        private void DrawRelay(IDigArtStyle style, int x, int y, float time, float rate)
        {
            int floor = y + 10;
            for (int k = 0; k < 12 && IsAirAt(x + 2, floor); k++) floor++;
            var wood = new Color(120, 82, 50);
            var woodDark = new Color(80, 52, 34);
            // Mine supports: two posts and a cross beam, only in open air.
            int l = x - 8, r = x + 13, beam = y - 6;
            FillAir(l, beam, 2, floor - beam, wood);
            FillAir(r, beam, 2, floor - beam, wood);
            FillAir(l, beam, 1, floor - beam, woodDark);
            FillAir(r, beam, 1, floor - beam, woodDark);
            FillAir(l - 1, beam - 2, r - l + 4, 2, wood);
            FillAir(l - 1, beam - 1, r - l + 4, 1, woodDark);
            // Old rails along the floor.
            for (int rx = x - 18; rx <= x + 22; rx++)
            {
                if (!IsAirAt(rx, floor - 1) || IsAirAt(rx, floor)) continue;
                Fill(rx, floor - 1, 1, 1, (rx % 3) == 0 ? new Color(90, 62, 44) : new Color(60, 50, 50));
                if (IsAirAt(rx, floor - 2)) Fill(rx, floor - 2, 1, 1, new Color(150, 150, 164));
            }
            // Lantern hanging from the beam.
            int lx = r - 3, ly = beam + 1;
            FillAir(lx + 1, ly, 1, 2, new Color(70, 64, 70));
            Sprite(style, "lantern", DigSprites.Lantern, DigSpriteFamily.Lantern, 0, lx, ly + 2, false, null);
            if (((int)(time * 7f + x) % 5) == 0) Fill(lx + 1, ly + 3, 1, 2, new Color(255, 250, 220));

            Sprite(style, "relay", DigSprites.Relay, DigSpriteFamily.Relay, 0, x - 1, y, false, null);
            bool blink = ((int)(time * 3f + x) & 1) == 0;
            Fill(x + 2, y, 1, 1, blink ? style.Actors.DepositCore : style.Actors.DepositBase);
            // Screen ticker: a pixel running along the readout.
            int tick = (int)(time * 5f) % 4;
            Fill(x + 1 + tick, y + 4, 1, 1, style.Actors.DepositCore);
        }

        private void DrawKeeper(IDigArtStyle style, Vector2 pos, float time, int id)
        {
            bool blink = ((int)(time * 0.8f + id) % 5) == 0;
            int x = (int)pos.X - 1, y = (int)pos.Y + 2; // stands on the shop floor, left of the counter
            Sprite(style, blink ? "keeper-1" : "keeper-0", blink ? DigSprites.Keeper1 : DigSprites.Keeper0, DigSpriteFamily.Keeper, 0, x, y, false, null);
        }

        /// <summary>A shop counter: supply crates side by side (<paramref name="width"/> px, whole crates) and a hanging
        /// board above the wares (SHOP, or SUPPLY at a CONTRACT rack).</summary>
        private void DrawCounter(IDigArtStyle style, DigShopCounterComponent counter, Vector2 pos, int width)
        {
            int x = (int)pos.X, y = (int)pos.Y;
            for (int cx = 0; cx + DigShop.CounterCrate <= width; cx += DigShop.CounterCrate)
                Sprite(style, "crate", DigSprites.Crate, DigSpriteFamily.Crate, 0, x + cx, y, false, null);
            string label = counter.Kind == DigCounterKind.Rack ? "SUPPLY" : "SHOP";
            int bw = label.Length * DigPixelFont.Advance + 3;
            int bx = x + width / 2 - bw / 2, by = y - 20;
            FillAir(bx, by, bw, 11, new Color(70, 46, 32));
            FillAir(bx, by + 10, bw, 1, new Color(44, 28, 20));
            FillAir(bx + 2, by - 3, 1, 3, new Color(60, 60, 66)); // chains
            FillAir(bx + bw - 3, by - 3, 1, 3, new Color(60, 60, 66));
            if (IsAirAt(bx + 2, by) && IsAirAt(bx + bw - 2, by)) _font.Draw(_batch, label, new Vector2(bx + 2, by + 2), new Color(255, 214, 120), 1);
        }

        private void DrawNestHeart(Vector2 pos, float time, bool flash, float health)
        {
            float pulse = 0.5f + 0.5f * MathF.Sin(time * (5f + (1f - health) * 6f));
            float radius = 4.6f + pulse * 1.2f;
            int cx = (int)pos.X + 5, cy = (int)pos.Y + 5;
            var flesh = new Color(214, 54, 104);
            var dark = new Color(110, 22, 60);
            var core = new Color(255, 190, 220);
            for (int oy = -7; oy <= 7; oy++)
                for (int ox = -7; ox <= 7; ox++)
                {
                    float d = MathF.Sqrt(ox * ox + oy * oy);
                    if (d > radius) continue;
                    Color c;
                    if (flash) c = Color.White;
                    else if (d > radius - 1.2f) c = dark;
                    else if (d < 1.6f + pulse) c = core;
                    else c = ((DigArtMath.Hash(ox, oy, 5) % 5) == 0) ? new Color(250, 110, 150) : flesh;
                    Fill(cx + ox, cy + oy, 1, 1, c);
                }
            // Veins reaching into the rock.
            if (!flash)
                for (int i = 0; i < 6; i++)
                {
                    float a = i * MathF.Tau / 6f + 0.3f;
                    for (int k = (int)radius; k < radius + 3 + (i % 2); k++)
                        FillAir(cx + (int)MathF.Round(MathF.Cos(a) * k), cy + (int)MathF.Round(MathF.Sin(a) * k), 1, 1, dark);
                }
        }

        private void DrawBar(DigResourceBarComponent bar, Vector2 pos, Vector2 size, DigActorPalette p, float time)
        {
            bool gold = bar.Type == DigResourceBarType.Gold;
            Color main = gold ? p.Gold : p.Iron;
            Color light = gold ? p.GoldLight : p.IronLight;
            Color dark = gold ? p.GoldDark : p.IronDark;
            if (bar.HitFlashTimer > 0f)
                main = light = dark = Color.White;

            int x0 = (int)pos.X, y0 = (int)pos.Y;
            int w = Math.Max(2, (int)size.X), h = Math.Max(2, (int)size.Y);
            if (DigArtAssets.Deposits != null)
            {
                // Hand-drawn lump (deposits.png: gold nuggets in quartz / rusty iron with steel flecks), scaled to the bar.
                for (int ly = 0; ly < h; ly++)
                    for (int lx = 0; lx < w; lx++)
                    {
                        var px = DigArtAssets.DepositAt(!gold, lx * DigArtAssets.DepositW / w, ly * DigArtAssets.DepositH / h);
                        if (px.A == 0) continue;
                        Fill(x0 + lx, y0 + ly, 1, 1, bar.HitFlashTimer > 0f ? Color.White : px);
                    }
                int shine = (int)((time * 6f + pos.X) % (w + 8));
                if (shine < w && bar.HitFlashTimer <= 0f)
                    Fill(x0 + shine, y0 + 1, 1, 1, Color.White);
                return;
            }
            // Ingot: dark outline, bevelled top, stamped mark, travelling glint.
            Fill(x0 - 1, y0, w + 2, h, dark);
            Fill(x0, y0 - 1, w, 1, dark);
            Fill(x0, y0, w, h - 1, main);
            Fill(x0 + 1, y0, w - 2, 1, light);
            Fill(x0, y0 + h - 1, w, 1, dark);
            if (w >= 5 && h >= 3) Fill(x0 + w / 2, y0 + 1, 1, 1, dark);
            int glint = (int)((time * 6f + pos.X) % (w + 8));
            if (glint < w)
                Fill(x0 + glint, y0, 1, Math.Min(2, h), Color.White);
        }

        // ---------------- primitives ----------------

        private static bool IsFlashing(World world, Entity e) => world.TryGetComponent<DamageFlashComponent>(e, out var flash) && flash.FlashOn;

        internal void Sprite(IDigArtStyle style, string key, string[] mask, DigSpriteFamily family, int variant, int x, int y, bool flip, Color? tint)
        {
            Texture2D texture = tint.HasValue ? _bank.Silhouette(key, mask) : _bank.Get(key, DigSpritePalettes.Key(style.Kind, family, variant), mask, DigSpritePalettes.For(style, family, variant));
            _batch.Draw(texture, new Vector2(x, y), null, tint ?? Color.White, 0f, Vector2.Zero, 1f, flip ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0f);
        }

        private void SpriteSilhouette(string key, string[] mask, int x, int y, bool flip, Color color)
        {
            _batch.Draw(_bank.Silhouette(key, mask), new Vector2(x, y), null, color, 0f, Vector2.Zero, 1f, flip ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0f);
        }

        internal void Fill(int x, int y, int w, int h, Color color)
        {
            if (w <= 0 || h <= 0 || color.A == 0) return;
            _batch.Draw(_pixel, new Rectangle(x, y, w, h), color);
        }

        internal bool IsAirAt(int x, int y)
        {
            if (!_hasMap) return true;
            if (x < 0 || y < 0 || x >= _map.Width || y >= _map.Height) return false;
            return _map.Cells[y * _map.Width + x] == 0;
        }

        /// <summary>Fills only the air cells of the rectangle (row spans), so structures never cover rock or ore.</summary>
        internal void FillAir(int x, int y, int w, int h, Color color)
        {
            if (!_hasMap) { Fill(x, y, w, h, color); return; }
            for (int row = y; row < y + h; row++)
            {
                int start = -1;
                for (int col = x; col <= x + w; col++)
                {
                    bool air = col < x + w && IsAirAt(col, row);
                    if (air && start < 0) start = col;
                    else if (!air && start >= 0) { Fill(start, row, col - start, 1, color); start = -1; }
                }
            }
        }

        private void LineAt(Point from, float angle, int length, Color color)
        {
            for (int i = 0; i <= length; i++)
            {
                var pt = Along(from, angle, i);
                Fill(pt.X, pt.Y, 1, 1, color);
            }
        }

        private static Point Along(Point from, float angle, float distance) =>
            new Point(from.X + (int)MathF.Round(MathF.Cos(angle) * distance), from.Y + (int)MathF.Round(MathF.Sin(angle) * distance));
    }
}
