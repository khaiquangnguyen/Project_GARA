using System;
using GARA.InputSets;
using GARA.SkillCards.InputSets;
using UnityEngine;

namespace GARA.Characters.Chef
{
    // A round of the hotpot, when every set in the report is cleared: heals
    // each ally target, damages each enemy target.
    [Serializable]
    public class ChineseSpicyHotpot : InputSetStepEffect
    {
        [Min(0)]
        public int allyHeal = 5;

        [Min(0)]
        public int enemyDamage = 5;

        public override bool IsTriggered(InputSetCompletionReport report)
        {
            return report.TotalSets > 0 && report.ClearedSets == report.TotalSets;
        }

        public override void ApplyEffect(in SkillEffectContext context)
        {
            foreach (var target in context.Targets)
            {
                if (context.Self != null && target.Faction == context.Self.Faction)
                {
                    target.Heal(allyHeal);
                }
                else if (enemyDamage > 0)
                {
                    target.ApplyDamage(enemyDamage);
                }
            }
        }
    }
}
