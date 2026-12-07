using System.Collections.Generic;

namespace GARA.Characters
{
    // A card laid out for a copy played by QTE (SkillCardDefinition.
    // PerfectSteps): one QTE per step, each hit playing that step as if
    // performed perfectly (a null step plays nothing); the finale plays only
    // if every QTE is hit (null when there's none).
    public sealed class QteSteps
    {
        public readonly IReadOnlyList<SkillStep?> steps;
        public readonly SkillStep? finale;

        public QteSteps(IReadOnlyList<SkillStep?> steps, SkillStep? finale)
        {
            this.steps = steps;
            this.finale = finale;
        }
    }
}
