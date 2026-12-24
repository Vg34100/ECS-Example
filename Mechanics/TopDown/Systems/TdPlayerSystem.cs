using System;
using System.Linq;
using ECS_Base.Mechanics.Combat.Systems;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.TopDown.Components;
using ECS_Base.Mechanics.TopDown.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.TopDown.Systems
{
    /// <summary>
    /// The hero: walking (8-way), the sword, DASH BOOTS, BLAST SEEDS, the VINE HOOK, and the interact button
    /// (chests, people, signs, shop wares, the shrine, locked doors). Hits are resolved in <see cref="TdCombatSystem"/>.
    /// </summary>
    public class TdPlayerSystem
    {
        public void Update(World world, float deltaTime)
        {
            var session = TdQuery.Session(world);
            var player = TdQuery.Player(world);
            if (session == null || player == null) return;
            var pc = world.GetComponent<TdPlayerComponent>(player);
            var velocity = world.GetComponent<VelocityComponent>(player);
            var body = world.GetComponent<TdBodyComponent>(player);
            var input = session.Input;

            pc.HurtFlash = Math.Max(0f, pc.HurtFlash - deltaTime);
            pc.BlinkTime += deltaTime;

            // Item pose and death run even while the rest of the world is frozen.
            if (pc.Action == TdPlayerAction.ItemGet)
            {
                pc.ActionTime += deltaTime;
                velocity.Value = Vector2.Zero;
                if (pc.ActionTime >= 1.5f && (pc.ActionTime >= 3f || input.Confirm || input.Move.LengthSquared() > 0.25f)) { pc.Action = TdPlayerAction.Free; pc.HeldItem = null; }
                Write(world, player, pc, velocity, body);
                return;
            }
            if (pc.Action == TdPlayerAction.Dead)
            {
                pc.ActionTime += deltaTime;
                velocity.Value = Vector2.Zero;
                Write(world, player, pc, velocity, body);
                return;
            }
            if (TdQuery.Frozen(world, session))
            {
                velocity.Value = Vector2.Zero;
                Write(world, player, pc, velocity, body);
                return;
            }

            pc.SwordCooldown = Math.Max(0f, pc.SwordCooldown - deltaTime);
            pc.DashCooldown = Math.Max(0f, pc.DashCooldown - deltaTime);
            pc.ActionTime += deltaTime;
            Vector2 center = TdQuery.Center(world, player);
            body.NoClip = false;

            switch (pc.Action)
            {
                case TdPlayerAction.Free:
                {
                    Vector2 move = input.Move;
                    if (pc.HurtFlash > 0.1f) move = Vector2.Zero;
                    velocity.Value = move * TdTuning.WalkSpeed;
                    if (move.LengthSquared() > 0.09f)
                    {
                        pc.Facing = Snap8(move);
                        pc.StepTime += deltaTime;
                        session.Walked += move.Length() * TdTuning.WalkSpeed * deltaTime;
                    }
                    if (pc.Facing == Vector2.Zero) pc.Facing = Vector2.UnitY;

                    if (input.SwordPressed && pc.SwordCooldown <= 0f && !session.HeroSmall && !Pitches.TdPitchRules.NoSword(session)) StartSword(world, session, ref pc, ref velocity);
                    else if (input.DashPressed && session.Save.HasBoots && pc.DashCooldown <= 0f) StartDash(world, ref pc, ref velocity, center);
                    else if (input.SeedsPressed && session.Save.HasSeeds) PlantSeed(world, session, player, pc, center);
                    else if (input.HookPressed && session.Save.HasHook) StartHook(ref pc, ref velocity, center);
                    else if (input.InteractPressed) Interact(world, session, player, ref pc, center);
                    else if (move.Y > 0.6f && TryStartHop(world, session, player, ref pc, ref velocity)) { }
                    else if (move.LengthSquared() > 0.25f) PushDoors(world, session, center, move);
                    break;
                }
                case TdPlayerAction.Hop:
                {
                    body.NoClip = true;
                    float t = MathHelper.Clamp(pc.ActionTime / TdTuning.HopSeconds, 0f, 1f);
                    var pos = world.GetComponent<PositionComponent>(player);
                    pos.Value = Vector2.Lerp(pc.HopFrom, pc.HopTo, t);
                    world.AddComponent(player, pos);
                    velocity.Value = Vector2.Zero;
                    if (t >= 1f)
                    {
                        pc.Action = TdPlayerAction.Free;
                        body.Remainder = Vector2.Zero;
                        TdActions.Burst(world, TdQuery.Center(world, player) + new Vector2(0, 5), TdFxKind.Dust, new Color(200, 190, 160), 4, 25f, 0.3f, 3f);
                    }
                    break;
                }
                case TdPlayerAction.Sword:
                    velocity.Value = Vector2.Zero;
                    if (pc.ActionTime >= TdTuning.SwordSeconds) { pc.Action = TdPlayerAction.Free; pc.SwordCooldown = TdTuning.SwordCooldown; }
                    break;
                case TdPlayerAction.Dash:
                    velocity.Value = pc.DashDirection * TdTuning.DashSpeed;
                    SmashAhead(world, session, center, pc.DashDirection);
                    if ((int)(pc.ActionTime * 40) % 2 == 0) TdActions.Burst(world, center + new Vector2(0, 5), TdFxKind.Dust, new Color(200, 190, 160), 1, 15f, 0.3f, 3f);
                    if (pc.ActionTime >= TdTuning.DashSeconds || body.HitWallThisFrame && pc.ActionTime > 0.05f)
                    {
                        pc.Action = TdPlayerAction.Free;
                        pc.DashCooldown = TdTuning.DashCooldown;
                    }
                    break;
                case TdPlayerAction.HookOut:
                    velocity.Value = Vector2.Zero;
                    UpdateHook(world, session, player, ref pc, center, deltaTime);
                    break;
                case TdPlayerAction.HookPull:
                {
                    body.NoClip = true;
                    Vector2 to = pc.HookPullTarget - center;
                    float distance = to.Length();
                    float step = TdTuning.HookPullSpeed * deltaTime;
                    if (distance <= step + 0.5f)
                    {
                        var pos = world.GetComponent<PositionComponent>(player);
                        pos.Value += to;
                        world.AddComponent(player, pos);
                        velocity.Value = Vector2.Zero;
                        pc.Action = TdPlayerAction.Free;
                        body.Remainder = Vector2.Zero;
                    }
                    else velocity.Value = to / distance * TdTuning.HookPullSpeed;
                    pc.HookHead = pc.HookPullTarget + pc.HookDirection * 14f;
                    break;
                }
                case TdPlayerAction.Falling:
                    velocity.Value = Vector2.Zero;
                    break;
            }

            Write(world, player, pc, velocity, body);
        }

        private static void Write(World world, Entity player, TdPlayerComponent pc, VelocityComponent velocity, TdBodyComponent body)
        {
            world.AddComponent(player, pc);
            world.AddComponent(player, velocity);
            world.AddComponent(player, body);
        }

        public static Vector2 Snap8(Vector2 v)
        {
            if (v.LengthSquared() < 1e-6f) return Vector2.UnitY;
            float angle = MathF.Atan2(v.Y, v.X);
            float snapped = MathF.Round(angle / (MathHelper.PiOver4)) * MathHelper.PiOver4;
            return new Vector2(MathF.Cos(snapped), MathF.Sin(snapped));
        }

        /// <summary>Walking south into a ledge hops down over it (one way), if the ground beyond is open.</summary>
        public static bool TryStartHop(World world, TdSession session, Entity player, ref TdPlayerComponent pc, ref VelocityComponent velocity)
        {
            var box = TdQuery.Bounds(world, player);
            int below = (box.Bottom + 2) / TdTiles.Size;
            int left = box.Left / TdTiles.Size, right = (box.Right - 1) / TdTiles.Size;
            for (int x = left; x <= right; x++) if (session.Tile(x, below) != TdTiles.Ledge) return false;
            int land = below + 1;
            for (int x = left; x <= right; x++) if (TdTiles.BlocksPlayer(session.Tile(x, land)) || session.Tile(x, land) == TdTiles.Pit) return false;
            var pos = world.GetComponent<PositionComponent>(player).Value;
            pc.Action = TdPlayerAction.Hop;
            pc.ActionTime = 0f;
            pc.Facing = Vector2.UnitY;
            pc.HopFrom = pos;
            pc.HopTo = new Vector2(pos.X, land * TdTiles.Size + (TdTiles.Size - TdTuning.PlayerBox) / 2f);
            velocity.Value = Vector2.Zero;
            TdSounds.Play(TdSounds.Dash, 0.6f, 0.2f);
            return true;
        }

        private static void StartSword(World world, TdSession session, ref TdPlayerComponent pc, ref VelocityComponent velocity)
        {
            pc.Action = TdPlayerAction.Sword;
            pc.ActionTime = 0f;
            velocity.Value = Vector2.Zero;
            session.SwordHits.Clear();
            session.SwordTiles.Clear();
            session.SwordSwing++;
            TdSounds.Play(TdSounds.Swing, 0.8f, (float)(WorldRandom.Get(world).NextDouble() * 0.2 - 0.1));
        }

        private static void StartDash(World world, ref TdPlayerComponent pc, ref VelocityComponent velocity, Vector2 center)
        {
            pc.Action = TdPlayerAction.Dash;
            pc.ActionTime = 0f;
            pc.DashDirection = pc.Facing;
            velocity.Value = pc.DashDirection * TdTuning.DashSpeed;
            TdSounds.Play(TdSounds.Dash);
            TdActions.Burst(world, center, TdFxKind.Dust, new Color(210, 200, 170), 5, 30f, 0.35f, 3f);
        }

        private static void SmashAhead(World world, TdSession session, Vector2 center, Vector2 dir)
        {
            // The tiles a few pixels ahead of the body edge, both corners of the leading side.
            var side = new Vector2(-dir.Y, dir.X) * 4f;
            foreach (var probe in new[] { center + dir * 10f + side, center + dir * 10f - side, center + dir * 10f })
            {
                var tile = TdSession.TileAt(probe);
                if (TdRules.Smash(session, tile))
                {
                    TdSounds.Play(TdSounds.Smash);
                    TdActions.Burst(world, TdSession.TileCenter(tile), TdFxKind.Puff, new Color(170, 165, 150), 10, 70f, 0.45f, 3f);
                    ECS_Base.Mechanics.Camera.Systems.CameraShakeSystem.TriggerShake(world, 0.25f);
                    TdRoomSystem.RefreshNavigation(world, session);
                }
            }
        }

        private static void PlantSeed(World world, TdSession session, Entity player, TdPlayerComponent pc, Vector2 center)
        {
            if (session.Save.Seeds <= 0) { session.ShowToast("OUT OF BLAST SEEDS"); TdSounds.Play(TdSounds.Deny); return; }
            int live = world.Query<TdSeedComponent>().Count();
            if (live >= 2) return;
            Vector2 at = center + TdQuery.FacingStep(pc.Facing).ToVector2() * 11f;
            // Never inside a wall: fall back to the player's own spot.
            if (TdTiles.BlocksPlayer(session.Tile(TdSession.TileAt(at))))
            {
                // Against a wall: drop it just behind the hero so it stays visible (still in blast reach of the wall).
                Vector2 behind = center - TdQuery.FacingStep(pc.Facing).ToVector2() * 7f;
                at = TdTiles.BlocksPlayer(session.Tile(TdSession.TileAt(behind))) ? center : behind;
            }
            session.Save.Seeds--;
            var seed = BombSystem.Spawn(world, at, player.Id, TdTuning.SeedFuse, TdTuning.SeedRadius, TdTuning.SeedDamage, withIcon: false);
            world.AddComponent(seed, new TdSeedComponent { Fuse = TdTuning.SeedFuse });
            world.AddComponent(seed, new TdRoomEntityComponent { Room = session.Room });
            TdSounds.Play(TdSounds.Plant);
        }

        private static void StartHook(ref TdPlayerComponent pc, ref VelocityComponent velocity, Vector2 center)
        {
            pc.Action = TdPlayerAction.HookOut;
            pc.ActionTime = 0f;
            pc.HookDirection = pc.Facing;
            pc.HookHead = center;
            pc.HookTravel = 0f;
            pc.HookReturning = false;
            pc.HookedEnemyId = -1;
            pc.HookedPickupId = -1;
            velocity.Value = Vector2.Zero;
            TdSounds.Play(TdSounds.Hook);
        }

        private static void UpdateHook(World world, TdSession session, Entity player, ref TdPlayerComponent pc, Vector2 center, float deltaTime)
        {
            float step = TdTuning.HookSpeed * deltaTime;
            if (pc.HookReturning)
            {
                Vector2 back = center - pc.HookHead;
                float d = back.Length();
                if (d <= step + 2f)
                {
                    pc.Action = TdPlayerAction.Free;
                    pc.HookedPickupId = -1;
                    return;
                }
                pc.HookHead += back / d * step;
                if (pc.HookedPickupId >= 0)
                {
                    var pickup = EntityLookup.Find(world, pc.HookedPickupId);
                    if (pickup != null && world.TryGetComponent<PositionComponent>(pickup, out var pp)) { pp.Value = pc.HookHead; world.AddComponent(pickup, pp); }
                }
                return;
            }

            // Out: advance in small steps so a fast head never skips a post or an enemy.
            int sub = Math.Max(1, (int)MathF.Ceiling(step / 4f));
            for (int i = 0; i < sub; i++)
            {
                pc.HookHead += pc.HookDirection * (step / sub);
                pc.HookTravel += step / sub;
                var tile = TdSession.TileAt(pc.HookHead);
                char c = session.Tile(tile);
                if (TdTiles.IsHookAnchor(c))
                {
                    // Pull to the tile before the post, on the player's side.
                    Vector2 postCenter = TdSession.TileCenter(tile);
                    var dir4 = TdQuery.FacingStep(pc.HookDirection).ToVector2();
                    pc.HookDirection = Vector2.Normalize(pc.HookDirection);
                    pc.HookPullTarget = postCenter - (MathF.Abs(pc.HookDirection.X) > 0.1f && MathF.Abs(pc.HookDirection.Y) > 0.1f ? pc.HookDirection * 14f : dir4 * 15f);
                    pc.HookHead = postCenter;
                    pc.Action = TdPlayerAction.HookPull;
                    pc.ActionTime = 0f;
                    TdSounds.Play(TdSounds.HookHit);
                    TdActions.Burst(world, postCenter, TdFxKind.Spark, new Color(230, 210, 140), 5, 50f);
                    return;
                }
                if (c == TdTiles.Switch)
                {
                    if (TdRules.HitSwitch(session, tile)) TdCombatSystem.OnSwitch(world, session, tile);
                    pc.HookReturning = true;
                    return;
                }
                if (TdTiles.StopsHook(c))
                {
                    TdSounds.Play(TdSounds.Clink, 0.6f);
                    TdActions.Burst(world, pc.HookHead, TdFxKind.Spark, new Color(230, 230, 230), 3, 40f);
                    pc.HookReturning = true;
                    return;
                }
                if (TdCombatSystem.HookTouch(world, session, ref pc))
                {
                    pc.HookReturning = true;
                    return;
                }
                if (pc.HookTravel >= TdTuning.HookRange) { pc.HookReturning = true; return; }
            }
        }

        /// <summary>Walking into a locked door with a key opens it (no button needed).</summary>
        private static void PushDoors(World world, TdSession session, Vector2 center, Vector2 move)
        {
            var dir = TdQuery.FacingStep(move);
            var tile = TdSession.TileAt(center + dir.ToVector2() * 9f);
            char c = session.Tile(tile);
            if (c != TdTiles.Locked && c != TdTiles.GreatDoor) return;
            session.DoorPush += 1f / 60f;
            if (session.DoorPush < 0.15f) return;
            session.DoorPush = 0f;
            TryDoor(world, session, tile);
        }

        public static void TryDoor(World world, TdSession session, Point tile)
        {
            var result = TdRules.TryOpenDoor(session, tile);
            switch (result)
            {
                case TdRules.OpenResult.Opened:
                    TdSounds.Play(TdSounds.Unlock);
                    TdActions.Burst(world, TdSession.TileCenter(tile), TdFxKind.Puff, new Color(180, 140, 90), 8, 50f);
                    TdRoomSystem.RefreshNavigation(world, session);
                    TdSaveStore.Save(session.Save);
                    break;
                case TdRules.OpenResult.NeedKey:
                    if (session.ToastTime <= 0f) { session.ShowToast("LOCKED. FIND A SMALL KEY IN THIS DUNGEON."); TdSounds.Play(TdSounds.Deny); }
                    break;
                case TdRules.OpenResult.NeedGreatKey:
                    if (session.ToastTime <= 0f) { session.ShowToast("THE GREAT DOOR NEEDS THE GREAT KEY."); TdSounds.Play(TdSounds.Deny); }
                    break;
            }
        }

        private static void Interact(World world, TdSession session, Entity player, ref TdPlayerComponent pc, Vector2 center)
        {
            var target = InteractTarget(session, center, pc.Facing);
            if (!target.HasValue) return;
            var tile = target.Value;
            char c = session.Tile(tile);
            if (Pitches.TdPitchSystem.TryInteract(world, session, tile, c)) { pc = world.GetComponent<TdPlayerComponent>(player); return; }
            switch (c)
            {
                case TdTiles.Chest:
                {
                    string contents = TdRules.OpenChest(session, tile);
                    TdSounds.Play(TdSounds.Unlock, 0.6f);
                    if (contents != null && !Pitches.TdPitchSystem.TryReward(world, session, contents)) TdActions.Reward(world, session, contents);
                    TdSaveStore.Save(session.Save);
                    break;
                }
                case TdTiles.Npc:
                    if (session.Npcs.TryGetValue(tile, out var npc)) Talk(world, session, npc);
                    break;
                case TdTiles.Sign:
                    if (session.Signs.TryGetValue(tile, out var text)) { session.Say("SIGN", new[] { text }); session.Dialogue.Portrait = "sign"; TdSounds.Play(TdSounds.Text); }
                    break;
                case TdTiles.Ware:
                    if (session.Wares.TryGetValue(tile, out var ware)) Buy(world, session, tile, ware);
                    break;
                case TdTiles.Pedestal:
                    Shrine(world, session);
                    break;
                case TdTiles.Locked:
                case TdTiles.GreatDoor:
                    TryDoor(world, session, tile);
                    break;
            }
            // Rewards write the hero's pose straight into the world: pick it up so Update does not overwrite it.
            pc = world.GetComponent<TdPlayerComponent>(player);
        }

        /// <summary>The interactable tile the player faces (one tile ahead, 4-way), if any.</summary>
        public static Point? InteractTarget(TdSession session, Vector2 center, Vector2 facing)
        {
            var dir = TdQuery.FacingStep(facing);
            foreach (float reach in new[] { 10f, 16f })
            {
                var tile = TdSession.TileAt(center + dir.ToVector2() * reach);
                char c = session.Tile(tile);
                if (c is TdTiles.Chest or TdTiles.Npc or TdTiles.Sign or TdTiles.Ware or TdTiles.Pedestal or TdTiles.Locked or TdTiles.GreatDoor or TdTiles.Lamp or TdTiles.LampLit) return tile;
            }
            return null;
        }

        private static void Talk(World world, TdSession session, string npc)
        {
            if (Pitches.TdPitchSystem.TryTalk(world, session, npc)) return;
            var lines = TdText.NpcLines(npc, session.Save);
            Action after = null;
            if (npc == TdWorld.HermitId && session.SetFlag("gift:hermit")) after = () => TdActions.Reward(world, session, "piece");
            if (npc == TdWorld.ElderId) session.SetFlag("talked:elder");
            session.Say(TdText.NpcName(npc), lines, after);
            if (session.Dialogue != null) session.Dialogue.Portrait = npc;
            TdSounds.Play(TdSounds.Text);
        }

        private static void Buy(World world, TdSession session, Point tile, string ware)
        {
            var (kind, price) = TdRules.ParseWare(ware);
            var result = TdRules.TryBuy(session, tile, ware);
            switch (result)
            {
                case TdRules.BuyResult.Bought:
                    TdSounds.Play(TdSounds.Confirm);
                    var (title, sub) = TdText.ItemBanner(kind);
                    if (TdRules.IsBigItem(kind))
                    {
                        // Give() already applied it: pose without giving twice.
                        var player = TdQuery.Player(world);
                        var pc = world.GetComponent<TdPlayerComponent>(player);
                        pc.Action = TdPlayerAction.ItemGet; pc.ActionTime = 0f; pc.HeldItem = kind;
                        world.AddComponent(player, pc);
                        session.ShowBanner(title, sub, 3.6f);
                        TdSounds.Play(TdSounds.Item);
                    }
                    else session.ShowToast(title);
                    TdActions.SyncPlayerHealth(world, session);
                    TdSaveStore.Save(session.Save);
                    break;
                case TdRules.BuyResult.TooPoor:
                    session.ShowToast($"{TdText.WareName(kind)} COSTS {price} {TdText.Currency}.");
                    TdSounds.Play(TdSounds.Deny);
                    break;
                case TdRules.BuyResult.NotNeeded:
                    session.ShowToast("YOUR HEARTS ARE FULL.");
                    break;
                case TdRules.BuyResult.SoldOut:
                    session.ShowToast("SOLD OUT.");
                    break;
            }
        }

        private static void Shrine(World world, TdSession session)
        {
            var lines = TdText.ShrineLines(session.Save);
            if (session.Save.Wardstones >= TdTuning.WardstonesNeeded)
                session.Say("SHRINE", lines, () => TdFlowSystem.BeginEnding(world, session));
            else session.Say("SHRINE", lines);
            TdSounds.Play(TdSounds.Text);
        }
    }
}
