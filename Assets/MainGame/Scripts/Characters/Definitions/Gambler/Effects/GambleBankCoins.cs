using System;
using GARA.Characters;

namespace GARA.Characters.Gambler
{
    // Banks Slot Machine coins on every strike; on a per-press card, on
    // every press that lands (e.g. each shot that fires).
    [Serializable]
    public class GambleBankCoins : GambleEffect
    {
        public int coins = 1;

        public override bool IsTriggered(GambleOutcome outcome, SkillPerformance performance)
        {
            return outcome != null && coins != 0;
        }

        public override void ApplyEffect(in SkillEffectContext context)
        {
            SlotMachineState.Of(context.Self)?.AddCoins(coins);
        }
    }
}
