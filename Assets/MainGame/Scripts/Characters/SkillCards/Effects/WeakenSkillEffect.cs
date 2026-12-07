using UnityEngine;

namespace GARA.Characters
{
    // Weakens every opponent among the targets: less damage dealt.
    [CreateAssetMenu(menuName = "GARA/Skill Cards/Effects/Weaken", fileName = "WeakenSkillEffect")]
    public class WeakenSkillEffect : SkillEffectDefinition
    {
        [Range(0f, 1f)]
        public float damageReduction = 0.25f;

        [Tooltip("Turns of the target's own; 2 lasts through its next turn (statuses tick at turn start).")]
        [Min(1)]
        public int turns = 2;

        public override void Resolve(in SkillEffectContext context)
        {
            foreach (var target in context.Targets)
            {
                if (target.Faction != context.Self.Faction)
                {
                    target.ApplyStatus(new StatusEffectInstance(StatusEffectKind.Weakened, turns, "weaken") { outgoingDamageMultiplier = 1f - damageReduction });
                }
            }
        }
    }
}
