using System;
using GARA.Rhythm;
using GARA.SkillCards.Rhythm;
using UnityEngine;

namespace GARA.Characters.Dancer
{
    // Marks every target: it takes extra flat damage from every hit, from
    // any source. Only when every note of the step is hit.
    [Serializable]
    public class AllNotesHitRequiredForMarked : RhythmStepEffect
    {
        [Min(1)]
        public int bonusDamagePerHit = 1;

        [Tooltip("Stacks: turns of the target's own; reapplying adds stacks, one is lost per turn.")]
        [Min(1)]
        public int stacks = 2;

        public override bool IsTriggered(RhythmCompletionReport report)
        {
            return report.TotalNotes > 0 && report.MissCount == 0;
        }

        public override void ApplyEffect(in SkillEffectContext context)
        {
            foreach (var target in context.Targets)
            {
                target.ApplyStatus(new StatusEffectInstance(StatusEffectKind.Marked, stacks, "marked") { bonusDamageTakenPerHit = bonusDamagePerHit });
            }
        }
    }
}
