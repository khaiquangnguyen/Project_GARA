using System.Collections.Generic;

namespace GARA.Characters
{
    // Payload handed to SkillEffectDefinition.Resolve. Mirrors
    // CharacterStateContext's shape plus the SkillPerformance the input
    // minigame produced.
    public readonly struct SkillEffectContext
    {
        public readonly IBattleQuery Battle;
        public readonly ICombatTarget Self;
        public readonly IReadOnlyList<ICombatTarget> Targets;
        public readonly SkillPerformance Performance;

        // Which hit of the move's clip this is, from 0 (multi-hit clips that
        // impact on every hit); 0 wherever hits aren't counted.
        public readonly int HitIndex;

        public SkillEffectContext(IBattleQuery battle, ICombatTarget self, IReadOnlyList<ICombatTarget> targets, SkillPerformance performance, int hitIndex = 0)
        {
            Battle = battle;
            Self = self;
            Targets = targets;
            Performance = performance;
            HitIndex = hitIndex;
        }
    }
}
