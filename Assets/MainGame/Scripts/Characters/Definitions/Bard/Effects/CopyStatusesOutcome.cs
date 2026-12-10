using System;
using System.Collections.Generic;

namespace GARA.Characters.Bard
{
    // Copies every positive (or negative) status on the Bard onto the
    // targets on one side: Joy shares buffs with allies, Sadness passes
    // debuffs to foes. Targets on the other side get nothing.
    [Serializable]
    public class CopyStatusesOutcome : EmotionOutcome, ICarriesStatuses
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
                    if (Copies(status.kind))
                    {
                        target.ApplyStatus(status.Clone());
                    }
                }
            }
        }

        public void CollectCarriedStatuses(ICombatTarget self, List<StatusEffectKind> kinds)
        {
            foreach (var status in self.Statuses)
            {
                if (Copies(status.kind) && !kinds.Contains(status.kind))
                {
                    kinds.Add(status.kind);
                }
            }
        }

        private bool Copies(StatusEffectKind kind)
        {
            var matches = copies == StatusKindFilter.Positive ? kind.IsPositive() : kind.IsNegative();
            return matches && kind.IsTransferable();
        }
    }
}
