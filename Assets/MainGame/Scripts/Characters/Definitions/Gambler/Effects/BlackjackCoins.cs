using System;
using GARA.Characters;

namespace GARA.Characters.Gambler
{
    // A hand that doesn't bust banks Slot Machine coins by its result.
    [Serializable]
    public class BlackjackCoins : GambleEffect<BlackjackOutcome>
    {
        public int underCoins = 2;

        public int flushCoins = 3;

        public int pairCoins = 4;

        public int blackjackCoins = 4;

        public int CoinsFor(BlackjackResult result)
        {
            switch (result)
            {
                case BlackjackResult.Blackjack:
                    return blackjackCoins;
                case BlackjackResult.Pair:
                    return pairCoins;
                case BlackjackResult.Flush:
                    return flushCoins;
                case BlackjackResult.Under:
                    return underCoins;
                default:
                    return 0;
            }
        }

        protected override bool IsTriggered(BlackjackOutcome outcome, SkillPerformance performance)
        {
            return CoinsFor(outcome.Result) != 0;
        }

        protected override void ApplyEffect(in SkillEffectContext context, BlackjackOutcome outcome)
        {
            SlotMachineState.Of(context.Self)?.AddCoins(CoinsFor(outcome.Result));
        }
    }
}
