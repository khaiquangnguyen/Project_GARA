using System;
using System.Collections.Generic;
using UnityEngine;

namespace GARA.Characters.Gambler
{
    // Deals startingCards from an endless deck; each press deals one more,
    // up to maxCards. Busting or hitting 21 stands on its own.
    [Serializable]
    public class BlackjackGame : GamblingGame<BlackjackOutcome>, IHandGame
    {
        [Min(1)]
        public int startingCards = 2;

        [Min(1)]
        public int maxCards = 5;

        [Tooltip("The AI hits below this total.")]
        public int aiHitBelow = 17;

        public GambleOutcome Deal(IGambleRandom rng)
        {
            var cards = new List<PlayingCard>();
            for (var i = 0; i < startingCards; i++)
            {
                cards.Add(Draw(rng));
            }

            return new BlackjackOutcome(cards);
        }

        public GambleOutcome Press(GambleOutcome hand, IGambleRandom rng)
        {
            var cards = new List<PlayingCard>(((BlackjackOutcome)hand).Cards) { Draw(rng) };
            return new BlackjackOutcome(cards);
        }

        public bool CanPress(GambleOutcome hand)
        {
            return hand is BlackjackOutcome blackjack && blackjack.Cards.Count < maxCards && blackjack.Total < BlackjackOutcome.Target;
        }

        public bool AiPresses(GambleOutcome hand)
        {
            return ((BlackjackOutcome)hand).Total < aiHitBelow;
        }

        private static PlayingCard Draw(IGambleRandom rng)
        {
            return new PlayingCard(rng.Range(1, 14), rng.Range(0, 4));
        }
    }
}
