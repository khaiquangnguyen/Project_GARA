namespace GARA.Characters.Gambler
{
    // Best first; a pair or flush counts even over 21.
    public enum BlackjackResult
    {
        Blackjack,
        Pair,
        Flush,
        Under,
        Bust
    }
}
