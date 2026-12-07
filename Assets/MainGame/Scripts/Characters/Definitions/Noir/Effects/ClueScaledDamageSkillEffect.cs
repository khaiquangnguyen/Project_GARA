using UnityEngine;

namespace GARA.Characters.Noir
{
    // Damage that grows with the clues already on each target (Catch).
    [CreateAssetMenu(menuName = "GARA/Skill Cards/Effects/Noir/Clue Scaled Damage", fileName = "ClueScaledDamageSkillEffect")]
    public class ClueScaledDamageSkillEffect : SkillEffectDefinition
    {
        [Min(0)]
        public int damage = 20;

        [Tooltip("Extra damage per clue on the target.")]
        [Min(0)]
        public int damagePerClue = 5;

        public override void Resolve(in SkillEffectContext context)
        {
            foreach (var target in context.Targets)
            {
                var total = damage + damagePerClue * NoirPassive.CluesOn(context.Self, target);
                if (total > 0)
                {
                    target.ApplyDamage(total);
                }
            }
        }
    }
}
