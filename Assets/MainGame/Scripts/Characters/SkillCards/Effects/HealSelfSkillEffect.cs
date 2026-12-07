using UnityEngine;

namespace GARA.Characters
{
    // The card's user heals itself, whatever it targets.
    [CreateAssetMenu(menuName = "GARA/Skill Cards/Effects/Heal Self", fileName = "HealSelfSkillEffect")]
    public class HealSelfSkillEffect : SkillEffectDefinition
    {
        [Min(1)]
        public int heal = 20;

        public override void Resolve(in SkillEffectContext context)
        {
            context.Self.Heal(heal);
        }
    }
}
