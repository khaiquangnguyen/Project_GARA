using UnityEngine;

namespace GARA.Characters
{
    // Slows every opponent among the targets: lower Speed.
    [CreateAssetMenu(menuName = "GARA/Skill Cards/Effects/Slow", fileName = "SlowSkillEffect")]
    public class SlowSkillEffect : SkillEffectDefinition
    {
        [Range(0f, 1f)]
        public float speedReduction = 0.25f;

        [Tooltip("Turns of the target's own; 2 lasts through its next turn (statuses tick at turn start).")]
        [Min(1)]
        public int turns = 2;

        public override void Resolve(in SkillEffectContext context)
        {
            foreach (var target in context.Targets)
            {
                if (target.Faction != context.Self.Faction)
                {
                    target.ApplyStatus(new StatusEffectInstance(StatusEffectKind.Slowed, turns, "slow") { speedMultiplier = 1f - speedReduction });
                }
            }
        }
    }
}
