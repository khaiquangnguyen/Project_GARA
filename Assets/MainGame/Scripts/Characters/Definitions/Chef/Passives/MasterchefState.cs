using System.Collections.Generic;

namespace GARA.Characters.Chef
{
    // Satiety built up on each character the Chef feeds, and the Chef's
    // Proficiency (one per feeding).
    public sealed class MasterchefState : PassiveRuntimeState
    {
        private readonly Dictionary<ICombatTarget, int> _satietyByTarget = new Dictionary<ICombatTarget, int>();

        public int Proficiency { get; private set; }

        public int SatietyOf(ICombatTarget target)
        {
            return _satietyByTarget.TryGetValue(target, out var satiety) ? satiety : 0;
        }

        public int AddSatiety(ICombatTarget target, int amount)
        {
            var satiety = SatietyOf(target) + amount;
            _satietyByTarget[target] = satiety;
            return satiety;
        }

        // Empties target's Satiety and counts the feeding.
        public void Feed(ICombatTarget target)
        {
            _satietyByTarget.Remove(target);
            Proficiency++;
        }

        public override void Reset()
        {
            _satietyByTarget.Clear();
            Proficiency = 0;
        }
    }
}
