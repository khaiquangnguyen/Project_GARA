namespace GARA.Characters.Gambler
{
    // Rank 1-13 (ace to king), suit 0-3 (spades, hearts, diamonds, clubs).
    public readonly struct PlayingCard
    {
        public readonly int Rank;
        public readonly int Suit;

        public PlayingCard(int rank, int suit)
        {
            Rank = rank;
            Suit = suit;
        }

        public bool IsRed => Suit == 1 || Suit == 2;

        public string RankLabel
        {
            get
            {
                switch (Rank)
                {
                    case 1:
                        return "A";
                    case 11:
                        return "J";
                    case 12:
                        return "Q";
                    case 13:
                        return "K";
                    default:
                        return Rank.ToString();
                }
            }
        }

        // Poker shorthand: s, h, d, c.
        public string SuitLabel => "shdc"[Suit].ToString();

        public override string ToString()
        {
            return RankLabel + SuitLabel;
        }
    }
}
