using System.Collections.Generic;

namespace GARA.Characters
{
    // One live beat of a skill card's input session: an attack for the card's
    // own state to play now (null = its own spec), and the effects its
    // impact resolves.
    public readonly struct SkillStep
    {
        public readonly AttackAnimationSpec animation;
        public readonly SkillPerformance performance;
        public readonly IReadOnlyList<ISkillEffect> effects;
        public readonly bool isFinale;

        // The step's place in its card (bar/set index); -1 when it has none
        // (e.g. the finale).
        public readonly int index;

        // The attack plays but lands nothing: no hit feedback, no effects.
        public readonly bool whiffs;

        // Steps that land together on this one's impact, each on its own
        // targets with its own projectile and effects (e.g. a whole run's
        // throws in one swing). Null for a step that lands on its own; this
        // step's own effects are then unused.
        public readonly IReadOnlyList<SkillStep> volley;

        // The one target this step is for (e.g. one throw of several); null
        // when the card's own targeting decides.
        public readonly ICombatTarget target;

        public SkillStep(AttackAnimationSpec animation, SkillPerformance performance, IReadOnlyList<ISkillEffect> effects, bool isFinale, int index = -1, bool whiffs = false, IReadOnlyList<SkillStep> volley = null, ICombatTarget target = null)
        {
            this.target = target;
            this.volley = volley;
            this.animation = animation;
            this.performance = performance;
            this.effects = effects;
            this.isFinale = isFinale;
            this.index = index;
            this.whiffs = whiffs;
        }
    }
}
