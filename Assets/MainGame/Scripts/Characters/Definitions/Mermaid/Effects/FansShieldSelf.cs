using System;
using GARA.SkillCards.Rhythm;

namespace GARA.Characters.Mermaid
{
    // Each of the Mermaid's fans (see FanbasePassive) blocks one hit until
    // her next turn; a block spends that fan.
    [Serializable]
    public class FansShieldSelf : GatedRhythmStepEffect
    {
        public override void ApplyEffect(in SkillEffectContext context)
        {
            FanbasePassive.RaiseFanShields(context.Self);
        }
    }
}
