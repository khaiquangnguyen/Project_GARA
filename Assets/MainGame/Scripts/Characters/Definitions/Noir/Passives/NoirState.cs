using System.Collections.Generic;

namespace GARA.Characters.Noir
{
    // Clues stacked on each opponent, times each was named a Suspect, and the
    // Case File of Suspects named.
    public sealed class NoirState : PassiveRuntimeState
    {
        private readonly Dictionary<ICombatTarget, int> _cluesByTarget = new Dictionary<ICombatTarget, int>();
        private readonly Dictionary<ICombatTarget, int> _suspicionsByTarget = new Dictionary<ICombatTarget, int>();

        public int CaseFile { get; private set; }

        // Who each card was last played on (its first target). A follow-up
        // card must pick its first face's.
        private readonly Dictionary<SkillCardDefinition, ICombatTarget> _lastTargets = new Dictionary<SkillCardDefinition, ICombatTarget>();

        public ICombatTarget LastTargetOf(SkillCardDefinition card)
        {
            return card != null && _lastTargets.TryGetValue(card, out var target) ? target : null;
        }

        public void SetLastTarget(SkillCardDefinition card, ICombatTarget target)
        {
            _lastTargets[card] = target;
        }

        public void ClearLastTarget(SkillCardDefinition card)
        {
            _lastTargets.Remove(card);
        }

        public int CluesOn(ICombatTarget target)
        {
            return _cluesByTarget.TryGetValue(target, out var clues) ? clues : 0;
        }

        public int AddClues(ICombatTarget target, int amount)
        {
            var clues = CluesOn(target) + amount;
            _cluesByTarget[target] = clues;
            return clues;
        }

        // Drops every clue on target, and with them its Suspect count.
        public int TakeClues(ICombatTarget target)
        {
            var clues = CluesOn(target);
            _cluesByTarget.Remove(target);
            _suspicionsByTarget.Remove(target);
            return clues;
        }

        public int TimesSuspected(ICombatTarget target)
        {
            return _suspicionsByTarget.TryGetValue(target, out var times) ? times : 0;
        }

        public void MarkSuspected(ICombatTarget target)
        {
            _suspicionsByTarget[target] = TimesSuspected(target) + 1;
        }

        public void AddToCaseFile(int amount)
        {
            CaseFile += amount;
        }

        public void CloseCaseFile()
        {
            CaseFile = 0;
        }

        public override void Reset()
        {
            _cluesByTarget.Clear();
            _suspicionsByTarget.Clear();
            CaseFile = 0;
            _lastTargets.Clear();
        }
    }
}
