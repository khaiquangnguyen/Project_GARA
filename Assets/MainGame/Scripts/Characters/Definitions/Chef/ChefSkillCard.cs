using System;
using System.Collections.Generic;
using GARA.Characters;
using GARA.InputSets;
using GARA.SkillCards.InputSets;
using UnityEngine;

namespace GARA.Characters.Chef
{
    // A recipe; every performance carries a DishReport for the Chef effects.
    [CreateAssetMenu(menuName = "GARA/Characters/Chef/Recipe Card", fileName = "RecipeCard")]
    public class ChefSkillCard : LiveInputSetSkillCard
    {
        [Header("Cooking")]
        [Tooltip("The step KeyStepDamage rewards when it comes out exquisite. -1 = none.")]
        [SerializeField]
        private int keyStepIndex = -1;

        [Header("Levels")]
        [Tooltip("Element 0 is level 2, and so on. The Chef picks one special to level up each time Masterchef levels up.")]
        [SerializeField]
        private ChefSpecialLevel[] levels = Array.Empty<ChefSpecialLevel>();

        public int KeyStepIndex => keyStepIndex;

        public override int MaxLevel => levels.Length + 1;

        public override string LevelDescription(int level)
        {
            var index = level - 2;
            return index >= 0 && index < levels.Length ? levels[index].description : string.Empty;
        }

        protected override InputSetStepEffect[] FinaleEffectsFor(ISkillInputHost host)
        {
            var level = host.CardMastery?.LevelOf(this) ?? 1;
            if (level <= 1 || levels.Length == 0)
            {
                return finaleEffects;
            }

            var effects = new List<InputSetStepEffect>(finaleEffects);
            for (var i = 0; i < level - 1 && i < levels.Length; i++)
            {
                if (levels[i]?.finaleEffects != null)
                {
                    effects.AddRange(levels[i].finaleEffects);
                }
            }

            return effects.ToArray();
        }

        protected override SkillPerformanceTiering TieringFor(CharacterDefinition actor)
        {
            return actor is Chef chef ? chef.SpecialTiering : SkillPerformanceTiering.Default;
        }

        protected override InputSetScoreModel ScoreModelFor(CharacterDefinition actor)
        {
            return actor is Chef chef ? chef.SpecialScoreModel : InputSetScoreModel.Default;
        }

        protected override InputSetRetryPolicy RetryPolicyFor(CharacterDefinition actor)
        {
            return actor is Chef chef ? chef.SpecialRetryPolicy : InputSetRetryPolicy.Default;
        }

        protected override SkillPerformance BuildPerformance(InputSetCompletionReport report, SkillPerformanceTiering tiering, InputSetScoreModel scoreModel)
        {
            var performance = base.BuildPerformance(report, tiering, scoreModel);
            var dish = DishEvaluator.Evaluate(report, this, performance.Tier);
            return new SkillPerformance(performance.Score, performance.Tier, performance.WasAborted, dish);
        }

        protected override void OnValidate()
        {
            base.OnValidate();

            keyStepIndex = Mathf.Clamp(keyStepIndex, -1, Steps.Count - 1);
        }
    }
}
