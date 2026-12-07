using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

namespace GARA.Characters.Gambler
{
    // Each press tosses one more coin.
    [Serializable]
    public class CoinTossGame : GamblingGame<CoinTossOutcome>, IPerPressGame
    {
        [FormerlySerializedAs("baseHeadsChance")]
        [Range(0, 1)]
        public float headsChance = 0.5f;

        public int MaxPresses => 0;

        public bool RollPress(IReadOnlyList<bool> landed, IGambleRandom rng)
        {
            return rng.Value01() < headsChance;
        }

        public GambleOutcome OutcomeOf(IReadOnlyList<bool> landed)
        {
            return new CoinTossOutcome(landed);
        }
    }
}
