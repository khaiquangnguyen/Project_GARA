using System;
using System.Collections.Generic;
using GARA.InputSets;
using GARA.SkillCards.InputSets;
using UnityEngine;

namespace GARA.Characters.Bard
{
    // A Bard effect: plays joy or sadness, whichever the Bard is feeling
    // when it lands. Gated on the fraction of its step's codes cleared.
    [Serializable]
    public class DualEmotionEffect : InputSetStepEffect, ICarriesStatuses
    {
        [Tooltip("Fraction of the step's codes (the whole run's, on the finale) that must be cleared.")]
        [Range(0f, 1f)]
        public float requiredClearRate = 1f;

        [SerializeReference]
        [SubclassPicker]
        public EmotionOutcome joy;

        [SerializeReference]
        [SubclassPicker]
        public EmotionOutcome sadness;

        public override bool IsTriggered(InputSetCompletionReport report)
        {
            return report.TotalSets > 0 && (float)report.ClearedSets / report.TotalSets >= requiredClearRate;
        }

        public override void ApplyEffect(in SkillEffectContext context)
        {
            OutcomeFor(context.Self)?.Apply(in context);
        }

        public void CollectCarriedStatuses(ICombatTarget self, List<StatusEffectKind> kinds)
        {
            if (OutcomeFor(self) is ICarriesStatuses carried)
            {
                carried.CollectCarriedStatuses(self, kinds);
            }
        }

        private EmotionOutcome OutcomeFor(ICombatTarget self)
        {
            return MoodSwingPassive.EmotionOf(self) == Emotion.Joy ? joy : sadness;
        }
    }
}
