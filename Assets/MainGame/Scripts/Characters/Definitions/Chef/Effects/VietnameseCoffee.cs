using System;
using GARA.InputSets;
using GARA.SkillCards.InputSets;
using UnityEngine;

namespace GARA.Characters.Chef
{
    // Coffee for the picked ally, when every set in the report is cleared:
    // Powered through its next turn, then Weakened through the turn after
    // (the crash follows the rush once it runs out).
    [Serializable]
    public class VietnameseCoffee : InputSetStepEffect
    {
        [Min(0f)]
        public float damageIncrease = 0.5f;

        [Range(0f, 1f)]
        public float crashDamageReduction = 0.5f;

        public override bool IsTriggered(InputSetCompletionReport report)
        {
            return report.TotalSets > 0 && report.ClearedSets == report.TotalSets;
        }

        public override void ApplyEffect(in SkillEffectContext context)
        {
            foreach (var target in context.Targets)
            {
                // 2 turns: statuses tick at turn start, so each covers one turn.
                var crash = new StatusEffectInstance(StatusEffectKind.Weakened, 2, "vietnamese coffee") { outgoingDamageMultiplier = 1f - crashDamageReduction };
                target.ApplyStatus(new StatusEffectInstance(StatusEffectKind.Powered, 2, "vietnamese coffee")
                {
                    outgoingDamageMultiplier = 1f + damageIncrease,
                    thenApplies = crash
                });
            }
        }
    }
}
