using System.Collections.Generic;
using ECS_Base.Mechanics.Tutorial.Data;

namespace ECS_Base.Mechanics.PipMote.Systems
{
    /// <summary>First-level tutorial steps for the shared Tutorial mechanic (body text uses {KEY} tokens expanded by the HUD).</summary>
    public static class PipTutorial
    {
        public static IReadOnlyList<TutorialStep> Steps(PipContext ctx) => new List<TutorialStep>
        {
            new TutorialStep { Id = "move", Title = "RUN", Body = _ => "Move with {MOVE}.", Progress = (_, _) => ctx.StatDistance / 64f },
            new TutorialStep { Id = "jump", Title = "JUMP", Body = _ => "Press {JUMP} to jump.", Progress = (_, _) => ctx.StatJumps },
            new TutorialStep { Id = "high", Title = "JUMP HIGHER", Body = _ => "Hold {JUMP} longer for a higher jump.", Progress = (_, _) => ctx.StatHighJumps },
            new TutorialStep { Id = "stomp", Title = "STOMP", Body = _ => "Land on an enemy to stomp it.", Progress = (_, _) => ctx.StatStomps },
            new TutorialStep { Id = "dive", Title = "AIR DIVE", Body = _ => "Jump, then press {DIVE} to dive forward.", Progress = (_, _) => ctx.StatDives },
            new TutorialStep { Id = "throw", Title = "THROW MOTE", Body = _ => "Hold {THROW}, aim, let go.", Progress = (_, _) => ctx.StatThrows },
        };
    }
}
