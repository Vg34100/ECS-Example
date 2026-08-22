using System;
using ECS_Base.Mechanics.UI.Components;

namespace ECS_Base.Mechanics.UI.Systems
{
    /// <summary>Shared stack operations used by menu/content systems without coupling them to screen names.</summary>
    public static class UIScreenStack
    {
        public static void Ensure(ref UIScreenStackComponent stack)
        {
            if (stack.History == null || stack.History.Length == 0) stack.History = new int[8];
            stack.Count = Math.Clamp(stack.Count, 0, stack.History.Length);
        }

        public static void Push(ref UIScreenStackComponent stack, int next)
        {
            Ensure(ref stack);
            if (stack.Current == next) return;
            if (stack.Count == stack.History.Length) Array.Resize(ref stack.History, stack.History.Length * 2);
            stack.History[stack.Count++] = stack.Current;
            stack.Current = next;
        }

        public static void Pop(ref UIScreenStackComponent stack, int fallback = 0)
        {
            Ensure(ref stack);
            stack.Current = stack.Count > 0 ? stack.History[--stack.Count] : fallback;
        }

        public static void Reset(ref UIScreenStackComponent stack, int screen = 0)
        {
            Ensure(ref stack);
            stack.Current = screen;
            stack.Count = 0;
        }
    }
}
