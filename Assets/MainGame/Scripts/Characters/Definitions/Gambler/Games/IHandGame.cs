namespace GARA.Characters.Gambler
{
    // A hand dealt, then changed one press at a time (Blackjack: a card;
    // dice: a reroll) until the player stands; the final hand is scored.
    public interface IHandGame
    {
        GambleOutcome Deal(IGambleRandom rng);

        GambleOutcome Press(GambleOutcome hand, IGambleRandom rng);

        // False = the hand stands on its own (bust, 21, out of rerolls).
        bool CanPress(GambleOutcome hand);

        // Whether the AI takes another press on hand.
        bool AiPresses(GambleOutcome hand);
    }
}
