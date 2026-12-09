using System;
using GARA.InputSets;
using GARA.SkillCards.InputSets;

namespace GARA.Characters.Bard
{
    // Base of the Bard's mood-independent effects. On a step it fires when
    // that step's code is cleared; on the finale, when every code is.
    [Serializable]
    public abstract class BardEffect : InputSetStepEffect
    {
        public override bool IsTriggered(InputSetCompletionReport report)
        {
            return report.TotalSets > 0 && report.ClearedSets == report.TotalSets;
        }
    }
}
