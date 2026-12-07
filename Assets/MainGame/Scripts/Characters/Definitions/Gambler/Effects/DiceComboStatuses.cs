using System;
using GARA.Characters;
using UnityEngine;

namespace GARA.Characters.Gambler
{
    // A straight or low triple makes the targets Vulnerable; a high triple
    // (top half of the faces, so 6s too) also Slows them.
    [Serializable]
    public class DiceComboStatuses : GambleEffect<DiceOutcome>
    {
        [Min(1f)]
        public float damageTakenMultiplier = 1.25f;

        [Tooltip("Vulnerable stacks (turns of the target's own); one is lost per turn.")]
        [Min(1)]
        public int vulnerableStacks = 1;

        [Range(0f, 1f)]
        public float speedReduction = 0.25f;

        [Tooltip("Turns of the target's own; 2 lasts through its next turn (statuses tick at turn start).")]
        [Min(1)]
        public int slowTurns = 2;

        protected override bool IsTriggered(DiceOutcome outcome, SkillPerformance performance)
        {
            return outcome.Combo == DiceCombo.Straight || IsTriple(outcome);
        }

        protected override void ApplyEffect(in SkillEffectContext context, DiceOutcome outcome)
        {
            if (!IsTriggered(outcome, default))
            {
                return;
            }

            var slow = IsHighTriple(outcome);
            foreach (var target in context.Targets)
            {
                target.ApplyStatus(new StatusEffectInstance(StatusEffectKind.Vulnerable, vulnerableStacks, "dice combo") { incomingDamageMultiplier = damageTakenMultiplier });
                if (slow)
                {
                    target.ApplyStatus(new StatusEffectInstance(StatusEffectKind.Slowed, slowTurns, "dice combo") { speedMultiplier = 1f - speedReduction });
                }
            }
        }

        private static bool IsTriple(DiceOutcome outcome)
        {
            return outcome.Combo == DiceCombo.Triple || outcome.Combo == DiceCombo.TopTriple;
        }

        // The tripled face is above the middle: 4-6 on a d6.
        private static bool IsHighTriple(DiceOutcome outcome)
        {
            if (!IsTriple(outcome))
            {
                return false;
            }

            foreach (var face in outcome.Faces)
            {
                var count = 0;
                foreach (var other in outcome.Faces)
                {
                    if (other == face)
                    {
                        count++;
                    }
                }

                if (count >= 3)
                {
                    return face * 2 > outcome.Sides;
                }
            }

            return false;
        }
    }
}
