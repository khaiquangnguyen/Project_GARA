using UnityEngine;

namespace GARA.Characters.Filmmaker
{
    // Show by Example: until the user's next turn, its next perfect parry
    // plays the parried card back at its user, in the user's form.
    [CreateAssetMenu(menuName = "GARA/Skill Cards/Effects/Show by Example Self", fileName = "ShowByExampleSelfSkillEffect")]
    public class ShowByExampleSelfSkillEffect : SkillEffectDefinition
    {
        [Tooltip("Turns (the user's own) it lasts.")]
        [Min(1)]
        public int turns = 1;

        public override void Resolve(in SkillEffectContext context)
        {
            context.Self?.ApplyStatus(StatusEffectInstance.ShowByExample(turns, "show_by_example"));
        }
    }
}
