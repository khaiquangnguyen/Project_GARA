using System;
using System.Collections.Generic;
using UnityEngine;

namespace GARA.Characters.Gambler
{
    // Each press pulls the trigger. Spun: each pull is its own
    // loaded/chambers roll. Unspun: pulls work through the cylinder, so a
    // full cylinder's worth fires every loaded bullet, then it reloads.
    [Serializable]
    public class RouletteBarrageGame : GamblingGame<RouletteBarrageOutcome>, IPerPressGame
    {
        [Tooltip("Most pulls; 0 = no cap.")]
        [Min(0)]
        public int shots = 6;

        [Min(1)]
        public int chambers = 6;

        [Min(0)]
        public int loaded = 1;

        [Tooltip("Spin the cylinder before every pull. Off: a chamber once pulled is spent, so chambers pulls always fire every loaded bullet.")]
        public bool spinEachPull = true;

        public int MaxPresses => shots;

        public int LoadedCount => Mathf.Min(loaded, chambers);

        public bool RollPress(IReadOnlyList<bool> landed, IGambleRandom rng)
        {
            if (spinEachPull)
            {
                return rng.Value01() < LoadedCount / (float)chambers;
            }

            // Only the current cylinder's pulls count; it reloads when spent.
            var cylinderStart = landed.Count - landed.Count % chambers;
            var spentBullets = 0;
            for (var i = cylinderStart; i < landed.Count; i++)
            {
                if (landed[i])
                {
                    spentBullets++;
                }
            }

            var chambersLeft = chambers - (landed.Count - cylinderStart);
            return rng.Value01() < (LoadedCount - spentBullets) / (float)chambersLeft;
        }

        public GambleOutcome OutcomeOf(IReadOnlyList<bool> landed)
        {
            return new RouletteBarrageOutcome(landed, chambers, LoadedCount);
        }
    }
}
