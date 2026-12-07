using System;
using GARA.Characters;
using UnityEngine;

namespace GARA.Characters.Gambler
{
    // Every coin hits: heads crits for headsDamage, tails for tailsDamage.
    // Per press, each press is one coin.
    [Serializable]
    public class CoinFaceDamage : GambleEffect<CoinTossOutcome>
    {
        [Min(0)]
        public int headsDamage = 4;

        [Min(0)]
        public int tailsDamage = 2;

        public override ISkillEffect ForPress(int press, bool landed)
        {
            return new FaceDamage(landed ? headsDamage : tailsDamage);
        }

        protected override bool IsTriggered(CoinTossOutcome outcome, SkillPerformance performance)
        {
            return true;
        }

        // A single-roll card: every coin in one hit.
        protected override void ApplyEffect(in SkillEffectContext context, CoinTossOutcome outcome)
        {
            var damage = outcome.HeadsCount * headsDamage + (outcome.Faces.Count - outcome.HeadsCount) * tailsDamage;
            Damage(context, damage);
        }

        private static void Damage(in SkillEffectContext context, int damage)
        {
            foreach (var target in context.Targets)
            {
                target.ApplyDamage(damage);
            }
        }

        private sealed class FaceDamage : ISkillEffect
        {
            private readonly int _damage;

            public FaceDamage(int damage)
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
