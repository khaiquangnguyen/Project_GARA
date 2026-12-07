using UnityEngine;

namespace GARA.Characters.Noir
{
    // Noir turns invisible, so it can play Catch on the target next turn
    // while still unseen (the passive marks the target).
    [CreateAssetMenu(menuName = "GARA/Skill Cards/Effects/Noir/Stalk", fileName = "StalkSkillEffect")]
    public class StalkSkillEffect : SkillEffectDefinition
    {
        public override void Resolve(in SkillEffectContext context)
        {
            var self = context.Self;
            self?.ApplyStatus(StatusEffectInstance.Invisible("stalk"));
        }
    }
}
