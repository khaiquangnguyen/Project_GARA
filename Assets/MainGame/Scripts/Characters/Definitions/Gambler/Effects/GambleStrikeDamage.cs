using System;
using GARA.Characters;
using UnityEngine;

namespace GARA.Characters.Gambler
{
    // Flat damage to the targets on every strike; any game. On a per-press
    // card, a press that doesn't land hits for whiffDamage instead (0 = it
    // whiffs).
    [Serializable]
    public class GambleStrikeDamage : GambleEffect
    {
        [Min(0)]
        public int damage = 8;

        [Min(0)]
        public int whiffDamage;

        public override bool IsTriggered(GambleOutcome outcome, SkillPerformance performance)
        {
            return outcome != null;
        }

        public override ISkillEffect ForPress(int press, bool landed)
        {
            if (landed)
            {
                return this;
            }

            return whiffDamage > 0 ? new WhiffDamage(whiffDamage) : null;
        }

        public override void ApplyEffect(in SkillEffectContext context)
        {
            Damage(context, damage);
        }

        private static void Damage(in SkillEffectContext context, int amount)
        {
            foreach (var target in context.Targets)
            {
                target.ApplyDamage(amount);
            }
        }

        private sealed class WhiffDamage : ISkillEffect
        {
            private readonly int _damage;

            public WhiffDamage(int damage)
            {
                _damage = damage;
            }

            public void ApplyEffect(in SkillEffectContext context)
            {
                Damage(context, _damage);
            }
        }
    }
}
