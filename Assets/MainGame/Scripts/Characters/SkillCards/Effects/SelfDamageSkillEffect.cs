using UnityEngine;

namespace GARA.Characters
{
    // The card's user hurts itself, whatever it targets.
    [CreateAssetMenu(menuName = "GARA/Skill Cards/Effects/Self Damage", fileName = "SelfDamageSkillEffect")]
    public class SelfDamageSkillEffect : SkillEffectDefinition
    {
        [Min(1)]
        public int damage = 5;

        public override void Resolve(in SkillEffectContext context)
        {
            context.Self.ApplyDamage(damage);
        }
    }
}
