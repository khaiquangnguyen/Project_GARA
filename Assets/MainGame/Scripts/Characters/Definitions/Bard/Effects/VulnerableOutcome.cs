using System;
using UnityEngine;

namespace GARA.Characters.Bard
{
    // Makes its targets Vulnerable: they take more damage while it lasts.
    [Serializable]
    public class VulnerableOutcome : EmotionOutcome
    {
        [Min(1f)]
        public float damageTakenMultiplier = 1.25f;

        [Tooltip("Stacks (turns of the target's own); reapplying adds stacks.")]
        [Min(1)]
        public int stacks = 1;

        public OutcomeTargets targets = OutcomeTargets.CardTargets;

        public override void Apply(in SkillEffectContext context)
        {
            foreach (var target in TargetsOf(in context, targets))
            {
                target.ApplyStatus(new StatusEffectInstance(StatusEffectKind.Vulnerable, stacks, "bard") { incomingDamageMultiplier = damageTakenMultiplier });
            }
        }
    }
}
