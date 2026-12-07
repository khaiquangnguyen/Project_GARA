using System;
using UnityEngine;

namespace GARA.Characters.Noir
{
    // Stacks clues on every opponent among the targets (see NoirPassive).
    // Plants comboClues instead when the user's previous card (see
    // SkillCardHistory) is one of comboAfter.
    [CreateAssetMenu(menuName = "GARA/Skill Cards/Effects/Noir/Add Clues", fileName = "AddCluesSkillEffect")]
    public class AddCluesSkillEffect : SkillEffectDefinition
    {
        [Min(1)]
        public int clues = 1;

        [Tooltip("Cards that, played right before this one, raise it to comboClues.")]
        public SkillCardDefinition[] comboAfter = Array.Empty<SkillCardDefinition>();

        [Min(1)]
        public int comboClues = 2;

        public override void Resolve(in SkillEffectContext context)
        {
            var amount = Array.IndexOf(comboAfter, context.Battle.CardHistory.PreviousCardOf(context.Self)) >= 0 ? comboClues : clues;
            foreach (var target in context.Targets)
            {
                NoirPassive.AddClues(context.Battle, context.Self, target, amount);
            }
        }
    }
}
