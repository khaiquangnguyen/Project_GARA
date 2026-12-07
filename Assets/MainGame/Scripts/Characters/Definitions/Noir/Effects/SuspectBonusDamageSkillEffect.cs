using UnityEngine;

namespace GARA.Characters.Noir
{
    // Flat damage to every target, plus a bonus against a Suspect.
    [CreateAssetMenu(menuName = "GARA/Skill Cards/Effects/Noir/Suspect Bonus Damage", fileName = "SuspectBonusDamageSkillEffect")]
    public class SuspectBonusDamageSkillEffect : SkillEffectDefinition
    {
        [Min(0)]
        public int damage = 10;

        [Min(0)]
        public int suspectBonusDamage = 15;

        public override void Resolve(in SkillEffectContext context)
        {
            foreach (var target in context.Targets)
            {
                var total = damage + (target.HasStatus(StatusEffectKind.Noirified) ? suspectBonusDamage : 0);
                if (total > 0)
                {
                    target.ApplyDamage(total);
                }
            }
        }
    }
}
