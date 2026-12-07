using System;
using GARA.Rhythm;
using GARA.SkillCards.Rhythm;

namespace GARA.Characters.Dancer
{
    // Mirror Practice: gives the user the Rehearsed status, so once its next
    // card resolves, its mirror figure replays that card (see
    // CombatSceneManager.MirrorReplay). Only when every note of the step is
    // hit. Lasts until that card starts.
    [Serializable]
    public class AllNotesHitRequiredForRehearsal : RhythmStepEffect
    {
        public override bool IsTriggered(RhythmCompletionReport report)
        {
            return report.TotalNotes > 0 && report.MissCount == 0;
        }

        public override void ApplyEffect(in SkillEffectContext context)
        {
            var rehearsed = StatusEffectInstance.Permanent(StatusEffectKind.Rehearsed, "mirror_practice");
            rehearsed.doublesNextCard = true;
            context.Self?.ApplyStatus(rehearsed);
        }
    }
}
