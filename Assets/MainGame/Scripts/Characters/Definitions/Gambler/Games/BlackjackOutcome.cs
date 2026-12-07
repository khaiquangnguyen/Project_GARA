using System.Collections.Generic;

namespace GARA.Characters.Gambler
{
    // Faces count 10, an ace 11 unless that busts the hand.
    public sealed class BlackjackOutcome : GambleOutcome
    {
        public const int Target = 21;

        public readonly IReadOnlyList<PlayingCard> Cards;
        public readonly int Total;
        public readonly bool HasPair;
        public readonly bool IsFlush;

        public BlackjackOutcome(IReadOnlyList<PlayingCard> cards)
        {
            Cards = cards;
            var hasAce = false;
            IsFlush = cards.Count > 1;
            for (var i = 0; i < cards.Count; i++)
            {
                var rank = cards[i].Rank;
                Total += rank >= 10 ? 10 : rank;
                hasAce |= rank == 1;
                IsFlush &= cards[i].Suit == cards[0].Suit;
                for (var j = 0; j < i; j++)
                {
                    HasPair |= cards[j].Rank == rank;
                }
            }

            if (hasAce && Total + 10 <= Target)
            {
                Total += 10;
            }
        }

        public BlackjackResult Result
        {
            get
            {
                if (Total == Target)
                {
                    return BlackjackResult.Blackjack;
                }

                if (HasPair)
                {
                    return BlackjackResult.Pair;
                }

                if (IsFlush)
                {
                    return BlackjackResult.Flush;
                }

                return Total > Target ? BlackjackResult.Bust : BlackjackResult.Under;
            }
        }

        public override float Significance => Result == BlackjackResult.Bust ? 0f : System.Math.Min(1f, Total / (float)Target);

        public override string ToString()
        {
            return $"Blackjack: [{string.Join(", ", Cards)}] = {Total} ({Result})";
        }
    }
}
