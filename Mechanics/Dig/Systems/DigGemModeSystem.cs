using System;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Data;
using ECS_Base.Mechanics.Input;
using Microsoft.Xna.Framework.Input;

namespace ECS_Base.Mechanics.Dig.Systems
{
    /// <summary>
    /// Dev key F1 flips what gems are (gems:gold / gems:resource, DigEconomy; the pick is pending with the user). Saved in
    /// the meta save so it sticks between sessions; a shift reads it when it starts (the current shift keeps its mode).
    /// </summary>
    public class DigGemModeSystem
    {
        public const Keys ToggleKey = Keys.F1;
        private readonly Func<DigMetaState> _meta;
        private readonly Action _save;
        private KeyboardState _previous;

        public DigGemModeSystem(Func<DigMetaState> meta, Action save) { _meta = meta; _save = save; }

        public void Update(World world)
        {
            var keyboard = InputDevices.Keyboard();
            bool pressed = DevMode.Enabled && keyboard.IsKeyDown(ToggleKey) && _previous.IsKeyUp(ToggleKey);
            _previous = keyboard;
            if (!pressed) return;
            var meta = _meta?.Invoke();
            if (meta == null) return;
            var next = DigEconomy.GemModeOf(meta) == DigGemMode.Gold ? DigGemMode.Resource : DigGemMode.Gold;
            meta.GemMode = DigEconomy.GemModeId(next);
            _save?.Invoke();
            DigFeedbackUtils.Announce(world, next == DigGemMode.Gold ? "GEMS PAY GOLD (F1)  -  NEXT SHIFT" : "GEMS ARE THEIR OWN CURRENCY (F1)  -  NEXT SHIFT");
            Console.WriteLine($"[dig-economy] gem mode {DigEconomy.GemModeId(next)}");
        }
    }
}
