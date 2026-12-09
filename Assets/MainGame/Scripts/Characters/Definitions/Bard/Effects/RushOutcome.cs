using System;
using UnityEngine;

namespace GARA.Characters.Bard
{
    // Gives its targets Rush: faster while it lasts.
    [Serializable]
    public class RushOutcome : EmotionOutcome
    {
        [Min(0f)]
        public float speedIncrease = 0.25f;

        [Tooltip("Stacks (turns of the target's own).")]
        [Min(1)]
        public int stacks = 1;

        public OutcomeTargets targets = OutcomeTargets.CardTargets;

        public override void Apply(in SkillEffectContext context)
        {
            foreach (var target in TargetsOf(in context, targets))
            {
                target.ApplyStatus(new StatusEffectInstance(StatusEffectKind.Rush, stacks, "bard") { speedMultiplier = 1f + speedIncrease });
            }
        }
    }
}
