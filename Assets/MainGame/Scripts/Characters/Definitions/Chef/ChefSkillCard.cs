using GARA.Characters;
using GARA.InputSets;
using GARA.SkillCards.InputSets;
using UnityEngine;

namespace GARA.Characters.Chef
{
    // A dish: each step is a cook, a clip set pairing a cooking clip with its
    // fixed input set (4, 6 or 8 inputs, by the clip). A cleared set plays
    // its cook, then its move — a toss whose projectile is the dish's food —
    // and the step's effects land when the food does.
    [CreateAssetMenu(menuName = "GARA/Characters/Chef/Recipe Card", fileName = "RecipeCard")]
    public class ChefSkillCard : LiveInputSetSkillCard
    {
        // Every cook and toss plays out, even when the next set is cleared
        // first.
        protected override bool StepsPlayInOrder => true;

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

        public override System.Collections.Generic.IReadOnlyList<string> StartPosesFor(CharacterDefinition actor)
        {
            return actor is Chef chef ? chef.SkillStartPoses : null;
        }

        protected override float SetGapFor(CharacterDefinition actor)
        {
            return actor is Chef chef ? chef.SetGap : 0f;
        }

        // One timer for the whole dish: the cooks' limits summed.
        protected override bool SharesTimerAcrossSets => true;

        protected override float SetClearedTimeRefillFor(CharacterDefinition actor)
        {
            return actor is Chef chef ? chef.SetClearedTimeRefill : 0f;
        }

        protected override void OnValidate()
        {
            base.OnValidate();
            for (var s = 0; s < Steps.Count; s++)
            {
                var cook = Steps[s].clipSet;
                if (cook == null)
                {
                    Debug.LogWarning($"{name}: step {s + 1} has no cook (Clip Set).", this);
                }
                else if (cook.InputCount != 4 && cook.InputCount != 6 && cook.InputCount != 8)
                {
                    Debug.LogWarning($"{name}: step {s + 1}'s cook '{cook.name}' has {cook.InputCount} inputs; cooks have 4, 6 or 8.", this);
                }
            }
        }
    }
}
