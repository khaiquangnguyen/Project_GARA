using System;
using GARA.Characters;
using UnityEngine;

namespace GARA.Characters.Gambler
{
    // Exactly 21 hits for blackjackDamage; any other hand that doesn't bust
    // (a pair or flush counts even over 21) hits for its total.
    [Serializable]
    public class BlackjackHandDamage : GambleEffect<BlackjackOutcome>
    {
        [Min(0)]
        public int blackjackDamage = 30;

        [Min(0)]
        public int damagePerPoint = 1;

        protected override bool IsTriggered(BlackjackOutcome outcome, SkillPerformance performance)
        {
            return outcome.Result != BlackjackResult.Bust;
        }

        protected override void ApplyEffect(in SkillEffectContext context, BlackjackOutcome outcome)
        {
            if (outcome.Result == BlackjackResult.Bust)
            {
                return;
            }

            var damage = outcome.Result == BlackjackResult.Blackjack ? blackjackDamage : outcome.Total * damagePerPoint;
            foreach (var target in context.Targets)
            {
                target.ApplyDamage(damage);
            }
        }
    }
}
