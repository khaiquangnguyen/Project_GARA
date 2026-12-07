using System;
using GARA.Rhythm;
using GARA.SkillCards.Rhythm;
using UnityEngine;

namespace GARA.Characters.Dancer
{
    // Makes every target Vulnerable (takes more damage), only when every
    // note of the step is hit.
    [Serializable]
    public class AllNotesHitRequiredForVulnerable : RhythmStepEffect
    {
        [Min(1f)]
        public float damageTakenMultiplier = 1.25f;

        [Tooltip("Stacks: turns of the target's own; reapplying adds stacks, one is lost per turn.")]
        [Min(1)]
        public int stacks = 1;

        public override bool IsTriggered(RhythmCompletionReport report)
        {
            return report.TotalNotes > 0 && report.MissCount == 0;
        }

        public override void ApplyEffect(in SkillEffectContext context)
        {
            foreach (var target in context.Targets)
            {
                target.ApplyStatus(new StatusEffectInstance(StatusEffectKind.Vulnerable, stacks, "vulnerable") { incomingDamageMultiplier = damageTakenMultiplier });
            }
        }
    }
}
