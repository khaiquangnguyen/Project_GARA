using GARA.Characters;
using UnityEngine;

namespace GARA.Characters.Gambler
{
    // Holds what every Gambler card shares.
    public class Gambler : CharacterDefinition
    {
        public override ParryInputStyle ParryInputStyle => ParryInputStyle.Qte;

        [Header("Specials (shared by every Gambler card)")]
        [SerializeField]
        private SkillPerformanceTiering specialTiering = SkillPerformanceTiering.Default;

        [Tooltip("The keys every card decides with: take another, stand, and A/D to put time back on the bar.")]
        [SerializeField]
        private GambleDecisionInput decisionInput = new GambleDecisionInput();

        [Tooltip("Seconds the final hand is shown before the card's move plays.")]
        [Min(0f)]
        [SerializeField]
        private float outcomeRevealSeconds = 1.2f;

        public SkillPerformanceTiering SpecialTiering => specialTiering;

        public float OutcomeRevealSeconds => outcomeRevealSeconds;

        public GambleDecisionInput DecisionInput => decisionInput;

        private void OnValidate()
        {
            foreach (var card in SkillCards)
            {
                if (card != null && !(card is GamblerSkillCard))
                {
                    Debug.LogWarning($"{name}: Gambler skill cards must be GamblerSkillCard. '{card.name}' is not.", this);
                }
            }
        }
    }
}
