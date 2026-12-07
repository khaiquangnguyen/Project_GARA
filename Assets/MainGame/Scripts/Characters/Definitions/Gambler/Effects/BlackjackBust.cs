using System;
using GARA.Characters;
using UnityEngine;

namespace GARA.Characters.Gambler
{
    // A bust makes every opposing target Vulnerable and puts a coin bounty
    // on it, paid to the Gambler if it defeats that target (SlotMachinePassive).
    [Serializable]
    public class BlackjackBust : GambleEffect<BlackjackOutcome>
    {
        [Min(1f)]
        public float damageTakenMultiplier = 1.25f;

        [Tooltip("Vulnerable stacks (turns of the target's own); one is lost per turn.")]
        [Min(1)]
        public int vulnerableStacks = 1;

        [Min(0)]
        public int bountyCoins = 2;

        protected override bool IsTriggered(BlackjackOutcome outcome, SkillPerformance performance)
        {
            return outcome.Result == BlackjackResult.Bust;
        }

        protected override void ApplyEffect(in SkillEffectContext context, BlackjackOutcome outcome)
        {
            if (outcome.Result != BlackjackResult.Bust)
            {
                return;
            }

            var purse = SlotMachineState.Of(context.Self);
            foreach (var target in context.Targets)
            {
                if (target.Faction == context.Self.Faction)
                {
                    continue;
                }

                target.ApplyStatus(new StatusEffectInstance(StatusEffectKind.Vulnerable, vulnerableStacks, "blackjack bust") { incomingDamageMultiplier = damageTakenMultiplier });
                purse?.AddBounty(target, bountyCoins);
            }
        }
    }
}
