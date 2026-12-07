using System;
using UnityEngine;

namespace GARA.Characters.Filmmaker
{
    // Slows every opponent among the targets; reapplying adds turns.
    [Serializable]
    public class SlowTargets : FilmmakerEffect
    {
        [Range(0f, 1f)]
        public float speedReduction = 0.25f;

        [Tooltip("Turns of the target's own; 2 lasts through its next turn (statuses tick at turn start).")]
        [Min(1)]
        public int turns = 2;

        public override void ApplyEffect(in SkillEffectContext context)
        {
            foreach (var target in context.Targets)
            {
                if (target.Faction != context.Self.Faction)
                {
                    target.ApplyStatus(new StatusEffectInstance(StatusEffectKind.Slowed, turns, "slow_motion") { speedMultiplier = 1f - speedReduction });
                }
            }
        }
    }
}
