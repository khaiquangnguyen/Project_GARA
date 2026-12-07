using System.Linq;
using UnityEngine;

namespace GARA.Characters.Noir
{
    // Damage to each target, multiplied if it hasn't targeted Noir since
    // Noir last played the set-up card (Distract).
    [CreateAssetMenu(menuName = "GARA/Skill Cards/Effects/Noir/Backstab", fileName = "BackstabSkillEffect")]
    public class BackstabSkillEffect : SkillEffectDefinition
    {
        [Min(0)]
        public int damage = 15;

        [Tooltip("Damage multiplier when the target stayed distracted.")]
        [Min(1f)]
        public float distractedMultiplier = 2f;

        [Tooltip("The card whose last play starts the window (Distract).")]
        public SkillCardDefinition setUpCard;

        public override void Resolve(in SkillEffectContext context)
        {
            foreach (var target in context.Targets)
            {
                var total = TargetedSinceSetUp(context, target) ? damage : Mathf.RoundToInt(damage * distractedMultiplier);
                if (total > 0)
                {
                    target.ApplyDamage(total);
                }
            }
        }

        private bool TargetedSinceSetUp(in SkillEffectContext context, ICombatTarget target)
        {
            var entries = context.Battle.CardHistory.Entries;
            for (var i = entries.Count - 1; i >= 0; i--)
            {
                var entry = entries[i];
                if (entry.player == context.Self && entry.card == setUpCard)
                {
                    return false;
                }

                if (entry.player == target && entry.targets.Contains(context.Self))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
