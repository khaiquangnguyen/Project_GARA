using System;
using GARA.InputSets;
using GARA.SkillCards.InputSets;
using UnityEngine;

namespace GARA.Characters.Chef
{
    // Sticky rice for every target, when every set in the report is
    // cleared: each is slowed.
    [Serializable]
    public class StickyRice : InputSetStepEffect
    {
        [Range(0f, 1f)]
        public float speedReduction = 0.25f;

        [Tooltip("Turns of the target's own; statuses tick at turn start, so 3 covers its next 2 turns.")]
        [Min(1)]
        public int turns = 3;

        public override bool IsTriggered(InputSetCompletionReport report)
        {
            return report.TotalSets > 0 && report.ClearedSets == report.TotalSets;
        }

        public override void ApplyEffect(in SkillEffectContext context)
        {
            foreach (var target in context.Targets)
            {
                target.ApplyStatus(new StatusEffectInstance(StatusEffectKind.Slowed, turns, "sticky rice") { speedMultiplier = 1f - speedReduction });
            }
        }
    }
}
