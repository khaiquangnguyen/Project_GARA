using System;
using System.Linq;
using UnityEngine;

namespace GARA.Characters.Bard
{
    // Feelings Are Ephemeral: hits the step's foe (the card picks one at
    // random per step, so the thrown sun/cloud lands where the hit does) and
    // takes one stack of a random positive status off it; a foe with none
    // takes the bigger hit.
    [Serializable]
    public class EphemeralStrikeEffect : BardEffect
    {
        [Min(0)]
        public int damage = 1;

        [Min(0)]
        public int damageWithoutPositive = 2;

        public override void ApplyEffect(in SkillEffectContext context)
        {
            if (context.Targets == null)
            {
                return;
            }

            foreach (var foe in context.Targets)
            {
                if (foe != null && !foe.IsDefeated)
                {
                    Strike(foe);
                }
            }
        }

        private void Strike(ICombatTarget foe)
        {
            var positives = foe.Statuses.Select(status => status.kind).Where(kind => kind.IsPositive()).Distinct().ToList();
            if (positives.Count == 0)
            {
                foe.ApplyDamage(damageWithoutPositive);
                return;
            }

            foe.ApplyDamage(damage);
            foe.RemoveStatusStack(positives[UnityEngine.Random.Range(0, positives.Count)]);
        }
    }
}
