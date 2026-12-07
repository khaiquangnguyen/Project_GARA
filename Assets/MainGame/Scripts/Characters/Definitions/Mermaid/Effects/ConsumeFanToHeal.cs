using System;
using GARA.SkillCards.Rhythm;
using UnityEngine;

namespace GARA.Characters.Mermaid
{
    // Spends one of the Mermaid's fans (see FanbasePassive) to heal her;
    // nothing without a fan.
    [Serializable]
    public class ConsumeFanToHeal : GatedRhythmStepEffect
    {
        [Min(1)]
        public int heal = 20;

        public override void ApplyEffect(in SkillEffectContext context)
        {
            if (FanbasePassive.TryConsumeFan(context.Self))
            {
                context.Self.Heal(heal);
            }
        }
    }
}
