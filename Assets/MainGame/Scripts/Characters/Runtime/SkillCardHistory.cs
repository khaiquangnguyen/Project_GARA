using System.Collections.Generic;
using System.Linq;

namespace GARA.Characters
{
    // Every card played this battle, in order, by anyone.
    public sealed class SkillCardHistory
    {
        public readonly struct Entry
        {
            public readonly ICombatTarget player;
            public readonly SkillCardDefinition card;
            public readonly IReadOnlyList<ICombatTarget> targets;

            public Entry(ICombatTarget player, SkillCardDefinition card, IReadOnlyList<ICombatTarget> targets)
            {
                this.player = player;
                this.card = card;
                this.targets = targets;
            }
        }

        private readonly List<Entry> _entries = new List<Entry>();

        public IReadOnlyList<Entry> Entries => _entries;

        public void Record(ICombatTarget player, SkillCardDefinition card, IReadOnlyList<ICombatTarget> targets)
        {
            _entries.Add(new Entry(player, card, new List<ICombatTarget>(targets)));
        }

        // The last card player aimed at target, or null.
        public SkillCardDefinition LastCardOn(ICombatTarget player, ICombatTarget target)
        {
            for (var i = _entries.Count - 1; i >= 0; i--)
            {
                if (_entries[i].player == player && _entries[i].targets.Contains(target))
                {
                    return _entries[i].card;
                }
            }

            return null;
        }

        // The card player played before its latest one, or null.
        public SkillCardDefinition PreviousCardOf(ICombatTarget player)
        {
            var seenLatest = false;
            for (var i = _entries.Count - 1; i >= 0; i--)
            {
                if (_entries[i].player != player)
                {
                    continue;
                }

                if (seenLatest)
                {
                    return _entries[i].card;
                }

                seenLatest = true;
            }

            return null;
        }
    }
}
