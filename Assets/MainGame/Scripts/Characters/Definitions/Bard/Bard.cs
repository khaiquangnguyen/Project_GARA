using GARA.Characters;
using GARA.InputSets;
using GARA.SkillCards.InputSets;
using UnityEngine;

namespace GARA.Characters.Bard
{
    // Holds what every Bard card shares.
    public class Bard : CharacterDefinition
    {
        public override ParryInputStyle ParryInputStyle => ParryInputStyle.InputSet;

        [Header("Specials (shared by every Bard card)")]
        [SerializeField]
        private SkillPerformanceTiering specialTiering = SkillPerformanceTiering.Default;

        [SerializeField]
        private InputSetScoreModel specialScoreModel = InputSetScoreModel.Default;

        [SerializeField]
        private InputSetRetryPolicy specialRetryPolicy = InputSetRetryPolicy.Default;

        [Tooltip("Seconds between one code finishing and the next starting.")]
        [SerializeField]
        [Min(0)]
        private float setGap = 0.2f;

        [Tooltip("Fraction of the song's whole time limit a cleared code gives back, up to full.")]
        [SerializeField]
        [Range(0f, 1f)]
        private float setClearedTimeRefill = 0.25f;

        [Tooltip("Clips the Bard strikes (one at random, looping) as any card starts, in Joy.")]
        [SerializeField]
        private string[] skillStartPoses = { "wait" };

        [Tooltip("The same, in Sadness.")]
        [SerializeField]
        private string[] sadnessStartPoses = { "idle-sad" };

        [Tooltip("Played when a card's effect lands (a step with effects, and the finale) while the Bard is in Joy.")]
        [SerializeField]
        private AttackAnimationSpec joySpecial;

        [Tooltip("Played when a card's effect lands while the Bard is in Sadness.")]
        [SerializeField]
        private AttackAnimationSpec sadnessSpecial;

        public SkillPerformanceTiering SpecialTiering => specialTiering;
        public InputSetScoreModel SpecialScoreModel => specialScoreModel;
        public InputSetRetryPolicy SpecialRetryPolicy => specialRetryPolicy;
        public float SetGap => setGap;
        public float SetClearedTimeRefill => setClearedTimeRefill;
        public string[] StartPosesFor(Emotion emotion)
        {
            return emotion == Emotion.Joy ? skillStartPoses : sadnessStartPoses;
        }

        public AttackAnimationSpec SpecialFor(Emotion emotion)
        {
            return emotion == Emotion.Joy ? joySpecial : sadnessSpecial;
        }

        private void OnValidate()
        {
            foreach (var card in SkillCards)
            {
                if (card != null && !(card is BardSkillCard))
                {
                    Debug.LogWarning($"{name}: Bard skill cards must be BardSkillCard. '{card.name}' is not.", this);
                }
            }
        }
    }
}
