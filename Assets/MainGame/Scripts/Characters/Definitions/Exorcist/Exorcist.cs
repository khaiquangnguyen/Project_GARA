using GARA.Characters;
using GARA.Rhythm;
using UnityEngine;

namespace GARA.Characters.Exorcist
{
    // Holds what every Exorcist card shares.
    public class Exorcist : CharacterDefinition
    {
        public override ParryInputStyle ParryInputStyle => ParryInputStyle.InputSequence;

        [Header("Specials (shared by every Exorcist card)")]
        [SerializeField]
        private SkillPerformanceTiering specialTiering = SkillPerformanceTiering.Default;

        [Tooltip("Tempo (bpm) every Exorcist card's beats play at, plus the lead-in, tail-out and judging windows around its bars.")]
        [SerializeField]
        private RhythmSequenceTiming specialTiming = RhythmSequenceTiming.Default;

        public SkillPerformanceTiering SpecialTiering => specialTiering;
        public RhythmSequenceTiming SpecialTiming => specialTiming;

        private void OnValidate()
        {
            foreach (var card in SkillCards)
            {
                if (card != null && !(card is ExorcistSkillCard))
                {
                    Debug.LogWarning($"{name}: Exorcist skill cards must be ExorcistSkillCard (rhythm-only). '{card.name}' is not.", this);
                }
            }
        }
    }
}
