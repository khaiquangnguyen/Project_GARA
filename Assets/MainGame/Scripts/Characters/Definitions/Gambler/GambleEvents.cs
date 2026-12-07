using System;
using System.Collections.Generic;
using GARA.Characters;

namespace GARA.Characters.Gambler
{
    // Rolls, decisions and spins as they happen, for displays
    // (GambleOutcomeView) to show. Raised by the Gambler's sessions and Slot
    // Machine passive.
    public static class GambleEvents
    {
        // The card's hand or roll just changed: dealt, or a press taken (a
        // card, a reroll, a coin, a shot), or a per-press card's run ended.
        public static event Action<GamblerSkillCard, GambleOutcome> Rolled;

        // Every frame of a decision: the timer bar's fill (1 = full, 0 =
        // out), and whether the player (not the AI) is deciding.
        public static event Action<GamblerSkillCard, float, bool> DecisionChanged;

        public static event Action<GamblerSkillCard> DecisionEnded;

        // The Slot Machine passive's reels just stopped; carries the jackpot
        // flag and the coins bet.
        public static event Action<ICombatTarget, IReadOnlyList<SlotSymbol>, bool, int> SlotSpun;

        internal static void RaiseRolled(GamblerSkillCard card, GambleOutcome outcome)
        {
            Rolled?.Invoke(card, outcome);
        }

        internal static void RaiseDecisionChanged(GamblerSkillCard card, float timeLeft, bool isPlayerControlled)
        {
            DecisionChanged?.Invoke(card, timeLeft, isPlayerControlled);
        }

        internal static void RaiseDecisionEnded(GamblerSkillCard card)
        {
            DecisionEnded?.Invoke(card);
        }

        internal static void RaiseSlotSpun(ICombatTarget spinner, IReadOnlyList<SlotSymbol> spin, bool jackpot, int bet)
        {
            SlotSpun?.Invoke(spinner, spin, jackpot, bet);
        }
    }
}
