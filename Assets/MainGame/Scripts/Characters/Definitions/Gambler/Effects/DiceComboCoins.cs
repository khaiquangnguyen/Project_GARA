using System;
using GARA.Characters;

namespace GARA.Characters.Gambler
{
    // The roll's combo banks (or loses) Slot Machine coins.
    [Serializable]
    public class DiceComboCoins : GambleEffect<DiceOutcome>
    {
        public int pairCoins = 1;

        public int straightCoins = 2;

        public int tripleCoins = 2;

        public int topTripleCoins = 3;

        public int snakeEyesCoins = -1;

        public int CoinsFor(DiceCombo combo)
        {
            switch (combo)
            {
                case DiceCombo.Pair:
                    return pairCoins;
                case DiceCombo.Straight:
                    return straightCoins;
                case DiceCombo.Triple:
                    return tripleCoins;
                case DiceCombo.TopTriple:
                    return topTripleCoins;
                case DiceCombo.SnakeEyes:
                    return snakeEyesCoins;
                default:
                    return 0;
            }
        }

        protected override bool IsTriggered(DiceOutcome outcome, SkillPerformance performance)
        {
            return CoinsFor(outcome.Combo) != 0;
        }

        protected override void ApplyEffect(in SkillEffectContext context, DiceOutcome outcome)
        {
            SlotMachineState.Of(context.Self)?.AddCoins(CoinsFor(outcome.Combo));
        }
    }
}
