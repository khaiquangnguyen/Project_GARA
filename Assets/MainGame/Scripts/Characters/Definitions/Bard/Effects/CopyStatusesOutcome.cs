using System;

namespace GARA.Characters.Bard
{
    // Copies every positive (or negative) status on the Bard onto the
    // targets on one side: Joy shares buffs with allies, Sadness passes
    // debuffs to foes. Targets on the other side get nothing.
    [Serializable]
    public class CopyStatusesOutcome : EmotionOutcome
    {
        public StatusKindFilter copies = StatusKindFilter.Positive;

        public bool toAllies = true;

        public override void Apply(in SkillEffectContext context)
        {
            var self = context.Self;
            if (self == null)
            {
                return;
            }

            foreach (var target in context.Targets)
            {
                if (target == self || target.IsDefeated || (target.Faction == self.Faction) != toAllies)
                {
                    continue;
                }

                foreach (var status in self.Statuses)
                {
                    var matches = copies == StatusKindFilter.Positive ? status.kind.IsPositive() : status.kind.IsNegative();
                    if (matches && status.kind.IsTransferable())
                    {
                        target.ApplyStatus(status.Clone());
                    }
                }
            }
        }
    }
}
