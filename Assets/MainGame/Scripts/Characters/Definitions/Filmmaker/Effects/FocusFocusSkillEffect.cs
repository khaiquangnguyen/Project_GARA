using UnityEngine;

namespace GARA.Characters.Filmmaker
{
    // Focus!Focus!: each target can't apply statuses through its next turn.
    [CreateAssetMenu(menuName = "GARA/Skill Cards/Effects/Focus Focus", fileName = "FocusFocusSkillEffect")]
    public class FocusFocusSkillEffect : SkillEffectDefinition
    {
        [Tooltip("Turns (the target's own) it lasts.")]
        [Min(1)]
        public int turns = 1;

        public override void Resolve(in SkillEffectContext context)
        {
            foreach (var target in context.Targets)
            {
                target.ApplyStatus(StatusEffectInstance.FocusFocus(turns, "focus_focus"));
            }
        }
    }
}
