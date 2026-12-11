using GARA.Characters;
using GARA.Rhythm;
using UnityEngine;

namespace GARA.Characters.Mermaid
{
    // Holds what every Mermaid card shares.
    public class Mermaid : CharacterDefinition
    {
        public override ParryInputStyle ParryInputStyle => ParryInputStyle.InputSequence;

        [Header("Specials (shared by every Mermaid card)")]
        [SerializeField]
        private SkillPerformanceTiering specialTiering = SkillPerformanceTiering.Default;

        [Tooltip("Tempo (bpm) every Mermaid card's beats play at, plus the lead-in, tail-out and judging windows around its bars.")]
        [SerializeField]
        private RhythmSequenceTiming specialTiming = RhythmSequenceTiming.Default;

        public SkillPerformanceTiering SpecialTiering => specialTiering;
        public RhythmSequenceTiming SpecialTiming => specialTiming;

        private void OnValidate()
        {
            foreach (var card in SkillCards)
            {
                if (card != null && !(card is MermaidSkillCard))
                {
                    Debug.LogWarning($"{name}: Mermaid skill cards must be MermaidSkillCard (rhythm-only). '{card.name}' is not.", this);
                }
            }
        }
    }
}
