using System;
using GARA.InputSets;
using GARA.SkillCards.InputSets;

namespace GARA.Characters.Chef
{
    // Base of the Chef's effects. On a step it fires when that step's set is
    // cleared; on the finale, when every set of the card is.
    [Serializable]
    public abstract class ChefEffect : InputSetStepEffect
    {
        public override bool IsTriggered(InputSetCompletionReport report)
        {
            return report.TotalSets > 0 && report.ClearedSets == report.TotalSets;
        }
    }
}
