using UnityEngine;

namespace GARA.Characters.Noir
{
    // Spends every clue on each target for damage, then executes it if it's
    // low enough (or a Suspect).
    [CreateAssetMenu(menuName = "GARA/Skill Cards/Effects/Noir/Case Closed", fileName = "CaseClosedSkillEffect")]
    public class CaseClosedSkillEffect : SkillEffectDefinition
    {
        [Tooltip("Damage per clue spent.")]
        [Min(0)]
        public int damagePerClue = 8;

        [Tooltip("Executed at or below this fraction of max HP, after the damage.")]
        [Range(0f, 1f)]
        public float executeHpFraction = 0.25f;

        [Tooltip("A Suspect is executed whatever its HP.")]
        public bool executesSuspects = true;

        public override void Resolve(in SkillEffectContext context)
        {
            foreach (var target in context.Targets)
            {
                var wasSuspect = target.HasStatus(StatusEffectKind.Noirified);
                var clues = NoirPassive.TakeClues(context.Self, target);
                if (clues > 0 && damagePerClue > 0)
                {
                    target.ApplyDamage(clues * damagePerClue);
                }

                if (target.IsDefeated)
                {
                    continue;
                }

                var low = target.CurrentHp <= target.CurrentStats.MaxHp.Value * executeHpFraction;
                if (low || (executesSuspects && wasSuspect))
                {
                    target.Execute();
                }
            }
        }
    }
}
