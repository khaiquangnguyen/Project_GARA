using System;
using UnityEngine;

namespace GARA.Characters.Gambler
{
    // How well an all-in spin pays for a pot of at least minCoins.
    [Serializable]
    public class SlotBetTier
    {
        [Min(1)]
        public int minCoins = 1;

        [Tooltip("Scales every reward the spin pays.")]
        [Min(0f)]
        public float payoutMultiplier = 1f;

        [Tooltip("Chance each reel after the first copies the first, on top of its own roll; raises jackpot odds.")]
        [Range(0f, 1f)]
        public float matchChance;
    }
}
