using System;
using GARA.SkillCards.InputSets;
using UnityEngine;

namespace GARA.Characters.Chef
{
    // Gives each target Rush: faster while it lasts. Stacks count the turns
    // left; more stacks don't add speed.
    [Serializable]
    public class ChefRush : ChefEffect
    {
        [Min(0f)]
        public float speedIncrease = 0.25f;

        [Tooltip("Stacks (turns of the target's own).")]
        [Min(1)]
        public int stacks = 1;

        public override void ApplyEffect(in SkillEffectContext context)
        {
            foreach (var target in context.Targets)
            {
                if (!target.IsDefeated)
                {
                    target.ApplyStatus(new StatusEffectInstance(StatusEffectKind.Rush, stacks, "chef rush") { speedMultiplier = 1f + speedIncrease });
                }
            }
        }
    }
}
