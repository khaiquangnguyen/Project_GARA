using System;
using System.Linq;
using UnityEngine;

namespace GARA.Characters.Bard
{
    // Hits each target for damage, plus bonusPerStack for every stack of
    // positive (or negative) statuses on it, all kinds together.
    [Serializable]
    public class StatusScaledDamageOutcome : EmotionOutcome
    {
        [Min(0)]
        public int damage = 4;

        [Min(0)]
        public int bonusPerStack = 2;

        public StatusKindFilter counts = StatusKindFilter.Positive;

        public OutcomeTargets targets = OutcomeTargets.CardTargets;

        public override void Apply(in SkillEffectContext context)
        {
            foreach (var target in TargetsOf(in context, targets))
            {
                var stacks = target.Statuses
                    .Where(status => !status.IsExpired && (counts == StatusKindFilter.Positive ? status.kind.IsPositive() : status.kind.IsNegative()))
                    .Sum(status => status.StackCount);
                target.ApplyDamage(damage + stacks * bonusPerStack);
            }
        }
    }
}
