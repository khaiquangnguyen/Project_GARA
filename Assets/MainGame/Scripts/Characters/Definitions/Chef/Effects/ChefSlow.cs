using System;
using GARA.SkillCards.InputSets;
using UnityEngine;

namespace GARA.Characters.Chef
{
    // Slows each target, adding stacks up to maxStacks. Stacks count the
    // turns left; more stacks don't slow further.
    [Serializable]
    public class ChefSlow : ChefEffect
    {
        [Range(0f, 1f)]
        public float speedReduction = 0.25f;

        [Min(1)]
        public int stacks = 1;

        [Tooltip("Never takes the target past this many Slow stacks.")]
        [Min(1)]
        public int maxStacks = 2;

        public override void ApplyEffect(in SkillEffectContext context)
        {
            foreach (var target in context.Targets)
            {
                if (target.IsDefeated)
                {
                    continue;
                }

                // Applied (and shown) even at the cap; the cap only stops
                // more stacks being added.
                target.ApplyStatus(new StatusEffectInstance(StatusEffectKind.Slowed, stacks, "chef slow")
                {
                    speedMultiplier = 1f - speedReduction,
                    maxTurns = maxStacks
                });
            }
        }
    }
}
