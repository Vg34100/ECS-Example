using System;
using System.Linq;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Dig.Data;
using ECS_Base.Mechanics.Input;
using ECS_Base.Mechanics.Movement.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace ECS_Base.Mechanics.Dig.Systems
{
    /// <summary>
    /// A CONTRACT day each frame (rules in <see cref="DigContractRules"/>): stepping into the site lift's cage banks the
    /// satchel; the interact key at the lift (F / pad X, twice) ends the day; the day clock running out ends it too
    /// (left behind if not in the cage). Runs after DigRunSystem (clock, death) and before DigShopSystem.
    /// </summary>
    public class DigContractSystem
    {
        /// <summary>Seconds the "use again to leave" confirmation waits for the second press.</summary>
        public const float LeaveConfirmSeconds = 2.5f;
        private KeyboardState _previousKeyboard;
        private GamePadState _previousPad;

        public void Update(World world, float deltaTime)
        {
            var keyboard = InputDevices.Keyboard();
            var pad = InputDevices.GamePad();
            bool interact = (keyboard.IsKeyDown(Keys.F) && _previousKeyboard.IsKeyUp(Keys.F))
                            || (pad.IsConnected && pad.IsButtonDown(Buttons.X) && _previousPad.IsButtonUp(Buttons.X));
            _previousKeyboard = keyboard;
            _previousPad = pad;
            if (DigFlowSystem.BlocksGameplay(world)) return;
            Step(world, deltaTime, interact);
        }

        /// <summary>One gameplay frame (public for tests: <paramref name="interact"/> = the interact key was pressed).</summary>
        public static void Step(World world, float deltaTime, bool interact)
        {
            if (!TryGet(world, out var runEntity, out var run, out var contractEntity, out var contract) || run.Ended) return;
            Entity playerEntity = null;
            foreach (var e in world.Query<DigPlayerComponent, PositionComponent, ColliderComponent>()) { playerEntity = e; break; }
            if (playerEntity == null) return;
            var player = world.GetComponent<DigPlayerComponent>(playerEntity);
            var bounds = DigWorldUtils.GetBounds(world.GetComponent<PositionComponent>(playerEntity), world.GetComponent<ColliderComponent>(playerEntity));
            var state = contract.State;
            bool inCage = InCage(contract, bounds);
            contract.LeaveArmed = Math.Max(0f, contract.LeaveArmed - deltaTime);

            if (inCage && DigContractRules.HaulOf(player) > 0)
            {
                int haul = DigContractRules.Bank(state, ref player, ref run);
                DigFeedbackUtils.TriggerRewardBurst(world, new Vector2(contract.LiftFloor.X, contract.LiftFloor.Y - 8), new Color(140, 255, 215), Math.Clamp(8 + haul / 8, 10, 24));
                DigFeedbackUtils.Announce(world, state.Banked >= state.Quota ? $"BANKED {haul}  QUOTA MET {state.Banked}/{state.Quota}" : $"BANKED {haul}  QUOTA {state.Banked}/{state.Quota}");
                Console.WriteLine($"[dig-contract] banked {haul} day={state.Day + 1} total={state.Banked}/{state.Quota} t={run.Time:0.0}");
            }

            float left = DigContractRules.TimeLeft(run);
            if (!contract.HurryShown && left <= DigContractRules.HurryAt && left > 0f)
            {
                contract.HurryShown = true;
                DigFeedbackUtils.Announce(world, $"{(int)DigContractRules.HurryAt} SECONDS LEFT: BACK TO THE LIFT");
            }
            if (left <= 0f)
            {
                DigContractRules.ClockOut(state, ref player, ref run, inCage);
                DigFeedbackUtils.Announce(world, inCage ? "END OF DAY" : "THE LIFT LEFT WITHOUT YOU");
                Console.WriteLine($"[dig-contract] clock ran out day={state.Day + 1} inLift={inCage} lost={state.LostToday}");
            }
            else if (interact && DigShiftSystem.NearLift(world, bounds) && !NearRack(world, bounds))
            {
                if (contract.LeaveArmed > 0f)
                {
                    DigContractRules.Bank(state, ref player, ref run); // anything still carried goes in with the miner
                    DigContractRules.Leave(ref run);
                    Console.WriteLine($"[dig-contract] left the site day={state.Day + 1} t={run.Time:0.0} total={state.Banked}/{state.Quota}");
                }
                else
                {
                    contract.LeaveArmed = LeaveConfirmSeconds;
                    DigFeedbackUtils.Announce(world, $"LEAVE THE SITE? USE AGAIN TO END {DigContractRules.DayLabel(state)}");
                }
            }

            world.AddComponent(playerEntity, player);
            world.AddComponent(runEntity, run);
            world.AddComponent(contractEntity, contract);
        }

        /// <summary>The cage around the lift's floor point: standing in it banks the satchel.</summary>
        public static bool InCage(DigContractComponent contract, Rectangle playerBounds) =>
            new Rectangle((int)contract.LiftFloor.X - 9, (int)contract.LiftFloor.Y - 18, 18, 18).Intersects(playerBounds);

        private static bool NearRack(World world, Rectangle playerBounds)
        {
            foreach (var e in world.Query<DigShopItemComponent, PositionComponent, ColliderComponent>())
            {
                var b = DigWorldUtils.GetBounds(world.GetComponent<PositionComponent>(e), world.GetComponent<ColliderComponent>(e));
                b.Inflate(12, 12);
                if (b.Intersects(playerBounds)) return true;
            }
            return false;
        }

        public static bool TryGet(World world, out Entity runEntity, out DigRunComponent run, out Entity contractEntity, out DigContractComponent contract)
        {
            runEntity = contractEntity = null;
            run = default;
            contract = default;
            foreach (var e in world.Query<DigContractComponent>())
            {
                contractEntity = e;
                contract = world.GetComponent<DigContractComponent>(e);
                break;
            }
            if (contractEntity == null || contract.State == null) return false;
            return DigWorldUtils.TryGetRun(world, out runEntity, out run);
        }

        /// <summary>The contract carried by this world (null outside CONTRACT).</summary>
        public static DigContractState StateOf(World world)
        {
            foreach (var e in world.Query<DigContractComponent>()) return world.GetComponent<DigContractComponent>(e).State;
            return null;
        }

        /// <summary>Is the miner standing in the cage right now (tests, HUD)?</summary>
        public static bool PlayerInCage(World world)
        {
            if (!TryGet(world, out _, out _, out _, out var contract)) return false;
            var p = world.Query<DigPlayerComponent, PositionComponent, ColliderComponent>().FirstOrDefault();
            if (p == null) return false;
            return InCage(contract, DigWorldUtils.GetBounds(world.GetComponent<PositionComponent>(p), world.GetComponent<ColliderComponent>(p)));
        }
    }
}
