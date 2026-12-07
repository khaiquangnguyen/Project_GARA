using System;
using System.Collections.Generic;

namespace GARA.Characters
{
    // A character's card progression: xp from its passive (e.g. Masterchef
    // stacks), levels, and the card levels each level-up lets it pick.
    // Kept on ManagedCharacter, so it outlives the battle.
    [Serializable]
    public class SkillCardMastery
    {
        [Serializable]
        public struct CardLevel
        {
            public string cardId;
            public int level;
        }

        public int level = 1;

        public int xp;

        // Level-ups whose card pick hasn't been made yet.
        public int pendingPicks;

        public List<CardLevel> cardLevels = new();

        public event Action Changed;

        // Adds xp, levelling up while it reaches xpToNext(level); each
        // level-up owes one card pick. Returns how many levels were gained.
        public int AddXp(int amount, Func<int, int> xpToNext)
        {
            if (amount <= 0)
            {
                return 0;
            }

            xp += amount;
            var gained = 0;
            for (var needed = xpToNext(level); needed > 0 && xp >= needed; needed = xpToNext(level))
            {
                xp -= needed;
                level++;
                pendingPicks++;
                gained++;
            }

            Changed?.Invoke();
            return gained;
        }

        // 1 for a card never upgraded.
        public int LevelOf(SkillCardDefinition card)
        {
            if (card == null)
            {
                return 1;
            }

            foreach (var entry in cardLevels)
            {
                if (entry.cardId == card.cardId)
                {
                    return entry.level;
                }
            }

            return 1;
        }

        public bool CanUpgrade(SkillCardDefinition card)
        {
            return card != null && LevelOf(card) < card.MaxLevel;
        }

        // Spends one pending pick on card.
        public bool Upgrade(SkillCardDefinition card)
        {
            if (pendingPicks <= 0 || !CanUpgrade(card))
            {
                return false;
            }

            var next = LevelOf(card) + 1;
            var index = cardLevels.FindIndex(entry => entry.cardId == card.cardId);
            var entry = new CardLevel { cardId = card.cardId, level = next };
            if (index >= 0)
            {
                cardLevels[index] = entry;
            }
            else
            {
                cardLevels.Add(entry);
            }

            pendingPicks--;
            Changed?.Invoke();
            return true;
        }
    }
}
