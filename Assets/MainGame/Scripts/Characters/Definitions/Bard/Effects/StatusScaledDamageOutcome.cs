using System;
using System.Linq;
using UnityEngine;

namespace GARA.Characters.Bard
{
    // Hits each target for damage, plus bonusPerStatus for each kind of
    // positive (or negative) status on it.
    [Serializable]
    public class StatusScaledDamageOutcome : EmotionOutcome
    {
        [Min(0)]
        public int damage = 4;

        [Min(0)]
        public int bonusPerStatus = 1;

        public StatusKindFilter counts = StatusKindFilter.Positive;

        public OutcomeTargets targets = OutcomeTargets.CardTargets;

        public override void Apply(in SkillEffectContext context)
        {
            foreach (var target in TargetsOf(in context, targets))
            {
                var kinds = target.Statuses.Select(status => status.kind).Distinct()
                    .Count(kind => counts == StatusKindFilter.Positive ? kind.IsPositive() : kind.IsNegative());
                target.ApplyDamage(damage + kinds * bonusPerStatus);
            }
        }
    }
}
