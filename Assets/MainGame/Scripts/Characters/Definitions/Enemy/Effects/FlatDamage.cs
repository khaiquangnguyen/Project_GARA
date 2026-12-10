using System;
using GARA.Characters;
using UnityEngine;

namespace GARA.Characters.Enemy
{
    // Enemy clips impact on every hit, so this deals damage per hit. Per
    // Hit, when set, gives each hit its own amount in order (hits past the
    // list deal none), e.g. to split a total unevenly over a combo.
    [Serializable]
    public class FlatDamage : EnemyEffect
    {
        [Min(0)]
        public int damage = 5;

        [Tooltip("Optional: damage of each hit in order, replacing Damage. Hits past the list deal none.")]
        public int[] perHit = Array.Empty<int>();

        public override void ApplyEffect(in SkillEffectContext context)
        {
            var amount = DamageOfHit(context.HitIndex);
            if (amount <= 0)
            {
                return;
            }

            foreach (var target in context.Targets)
            {
                target.ApplyDamage(amount);
            }
        }

        private int DamageOfHit(int hit)
        {
            if (perHit == null || perHit.Length == 0)
            {
                return damage;
            }

            return hit >= 0 && hit < perHit.Length ? Mathf.Max(0, perHit[hit]) : 0;
        }
    }
}
