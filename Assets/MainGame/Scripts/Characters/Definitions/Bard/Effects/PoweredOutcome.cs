using System;
using UnityEngine;

namespace GARA.Characters.Bard
{
    // Powers up its targets: their skills deal more damage for a while.
    [Serializable]
    public class PoweredOutcome : EmotionOutcome
    {
        [Min(0f)]
        public float damageIncrease = 0.5f;

        [Tooltip("Stacks: turns of the target's own, counted at their end, so 1 covers its next turn.")]
        [Min(1)]
        public int turns = 1;

        public OutcomeTargets targets = OutcomeTargets.CardTargets;

        public override void Apply(in SkillEffectContext context)
        {
            foreach (var target in TargetsOf(in context, targets))
            {
                target.ApplyStatus(new StatusEffectInstance(StatusEffectKind.Powered, turns, "bard") { outgoingDamageMultiplier = 1f + damageIncrease, ticksAtTurnEnd = true });
            }
        }
    }
}
