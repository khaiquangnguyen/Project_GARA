using System;
using UnityEngine;

namespace GARA.Characters.Gambler
{
    // What a slot machine symbol pays out; scale is the bet's payout
    // multiplier.
    [Serializable]
    public abstract class SlotReward
    {
        public abstract void Apply(in PassiveContext context, float scale);

        protected static int Scaled(int amount, float scale)
        {
            return Mathf.Max(1, Mathf.RoundToInt(amount * scale));
        }
    }
}
