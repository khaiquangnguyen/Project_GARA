using UnityEngine;

namespace GARA.Characters.Filmmaker
{
    // Cut!!!!: until the user's next turn, each opponent's hit past
    // maxHits interrupts that attack.
    [CreateAssetMenu(menuName = "GARA/Skill Cards/Effects/Cut Self", fileName = "CutSelfSkillEffect")]
    public class CutSelfSkillEffect : SkillEffectDefinition
    {
        [Tooltip("Hits each opponent may land before the next is interrupted.")]
        [Min(1)]
        public int maxHits = 3;

        [Tooltip("Turns (the user's own) it lasts.")]
        [Min(1)]
        public int turns = 1;

        public override void Resolve(in SkillEffectContext context)
        {
            context.Self?.ApplyStatus(StatusEffectInstance.Cut(maxHits, turns, "cut"));
        }
    }
}
