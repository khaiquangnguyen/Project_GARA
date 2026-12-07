using System;
using GARA.Rhythm;
using GARA.SkillCards.Rhythm;
using UnityEngine;

namespace GARA.Characters.Dancer
{
    // Makes every target taunt its opponents (see TargetRestrictions), only
    // when every note of the step is hit.
    [Serializable]
    public class AllNotesHitRequiredForTaunt : RhythmStepEffect
    {
        [Tooltip("Stacks: turns of the target's own; reapplying adds stacks, one is lost per turn.")]
        [Min(1)]
        public int turns = 2;

        public override bool IsTriggered(RhythmCompletionReport report)
        {
            return report.TotalNotes > 0 && report.MissCount == 0;
        }

        public override void ApplyEffect(in SkillEffectContext context)
        {
            foreach (var target in context.Targets)
            {
                target.ApplyStatus(StatusEffectInstance.Taunt(turns, "spotlight"));
            }
        }
    }
}
