using System;
using GARA.SkillCards.InputSets;
using UnityEngine;

namespace GARA.Characters.Chef
{
    // Makes each target Vulnerable: it takes more damage while it lasts.
    [Serializable]
    public class ChefVulnerable : ChefEffect
    {
        [Min(1f)]
        public float damageTakenMultiplier = 1.25f;

        [Tooltip("Stacks (turns of the target's own); reapplying adds stacks, one is lost per turn.")]
        [Min(1)]
        public int stacks = 1;

        public override void ApplyEffect(in SkillEffectContext context)
        {
            foreach (var target in context.Targets)
            {
                if (!target.IsDefeated)
                {
                    target.ApplyStatus(new StatusEffectInstance(StatusEffectKind.Vulnerable, stacks, "chef vulnerable") { incomingDamageMultiplier = damageTakenMultiplier });
                }
            }
        }
    }
}
