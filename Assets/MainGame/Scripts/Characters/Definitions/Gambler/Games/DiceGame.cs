using System;
using UnityEngine;

namespace GARA.Characters.Gambler
{
    // Rolls count dice; each press rerolls them all, up to maxRerolls. The
    // last roll stands, good or bad.
    [Serializable]
    public class DiceGame : GamblingGame<DiceOutcome>, IHandGame
    {
        [Min(1)]
        public int count = 3;

        [Min(2)]
        public int sides = 6;

        [Min(0)]
        public int maxRerolls = 2;

        [Tooltip("The AI rerolls a roll with no combo below this total (and always snake eyes).")]
        public int aiRerollBelow = 11;

        public GambleOutcome Deal(IGambleRandom rng)
        {
            return Roll(0, rng);
        }

        public GambleOutcome Press(GambleOutcome hand, IGambleRandom rng)
        {
            return Roll(((DiceOutcome)hand).Rerolls + 1, rng);
        }

        public bool CanPress(GambleOutcome hand)
        {
            return hand is DiceOutcome dice && dice.Rerolls < maxRerolls;
        }

        public bool AiPresses(GambleOutcome hand)
        {
            var dice = (DiceOutcome)hand;
            return dice.Combo == DiceCombo.SnakeEyes || (dice.Combo == DiceCombo.None && dice.Total < aiRerollBelow);
        }

        private DiceOutcome Roll(int rerolls, IGambleRandom rng)
        {
            var faces = new int[count];
            for (var i = 0; i < faces.Length; i++)
            {
                faces[i] = rng.Range(1, sides + 1);
            }

            return new DiceOutcome(faces, sides, rerolls);
        }
    }
}
