using GARA.Characters;
using GARA.InputSets;
using GARA.SkillCards.InputSets;
using UnityEngine;

namespace GARA.Characters.Chef
{
    // Holds what every Chef card shares.
    public class Chef : CharacterDefinition
    {
        public override ParryInputStyle ParryInputStyle => ParryInputStyle.InputSet;

        [Header("Specials (shared by every Chef card)")]
        [SerializeField]
        private SkillPerformanceTiering specialTiering = SkillPerformanceTiering.Default;

        [SerializeField]
        private InputSetScoreModel specialScoreModel = InputSetScoreModel.Default;

        [SerializeField]
        private InputSetRetryPolicy specialRetryPolicy = InputSetRetryPolicy.Default;

        [Tooltip("Seconds between one input set finishing and the next starting.")]
        [SerializeField]
        [Min(0)]
        private float setGap = 0.2f;

        [Tooltip("Fraction of the dish's whole time limit a cleared set gives back, up to full.")]
        [SerializeField]
        [Range(0f, 1f)]
        private float setClearedTimeRefill = 0.25f;

        [Tooltip("Clips the Chef strikes (one at random, looping) as any card starts.")]
        [SerializeField]
        private string[] skillStartPoses = { "wait-1", "wait-2" };

        public string[] SkillStartPoses => skillStartPoses;

        public SkillPerformanceTiering SpecialTiering => specialTiering;
        public InputSetScoreModel SpecialScoreModel => specialScoreModel;
        public InputSetRetryPolicy SpecialRetryPolicy => specialRetryPolicy;
        public float SetGap => setGap;
        public float SetClearedTimeRefill => setClearedTimeRefill;

        private void OnValidate()
        {
            foreach (var card in SkillCards)
            {
                if (card != null && !(card is ChefSkillCard))
                {
                    Debug.LogWarning($"{name}: Chef skill cards must be ChefSkillCard. '{card.name}' is not.", this);
                }
            }
        }
    }
}
