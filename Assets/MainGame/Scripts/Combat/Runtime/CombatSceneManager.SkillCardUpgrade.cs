using System;
using System.Collections.Generic;
using GARA.Characters;

namespace GARA.Combat
{
    // Level-up picks (see SkillCardMastery), made as a player's turn opens:
    // A/D move between the hand's upgradable cards, Enter levels the
    // highlighted one up, Esc keeps the picks for a later turn. The AI
    // levels its lowest card at once.
    public partial class CombatSceneManager
    {
        // The highlighted card, its level now, and the picks still owed.
        public static event Action<SkillCardDefinition, int, int> SkillCardUpgradeChoiceChanged;

        public static event Action SkillCardUpgradeEnded;

        // Hand slots of the cards a pick can level up.
        private readonly List<int> _upgradeSlots = new();
        private int _upgradeChoiceIndex;
        private bool _upgradesDeferredThisTurn;

        public bool IsPickingSkillCardUpgrade => _phaseActionState == PhaseActionState.SkillCardUpgrade;

        public bool MoveSkillCardUpgradeChoice(int step)
        {
            if (!IsPickingSkillCardUpgrade)
            {
                return false;
            }

            var count = _upgradeSlots.Count;
            _upgradeChoiceIndex = ((_upgradeChoiceIndex + step) % count + count) % count;
            ShowUpgradeChoice();
            return true;
        }

        public bool ConfirmSkillCardUpgrade()
        {
            if (!IsPickingSkillCardUpgrade)
            {
                return false;
            }

            _actor.TryGetSkillCard(_upgradeSlots[_upgradeChoiceIndex], out var card);
            EndSkillCardUpgrade();
            _actor.CardMastery.Upgrade(card);
            RefreshHand();

            if (!TryStartSkillCardUpgrade())
            {
                ResetCardHighlight();
            }

            return true;
        }

        public bool DeferSkillCardUpgrade()
        {
            if (!IsPickingSkillCardUpgrade)
            {
                return false;
            }

            _upgradesDeferredThisTurn = true;
            EndSkillCardUpgrade();
            ResetCardHighlight();
            return true;
        }

        private bool TryStartSkillCardUpgrade()
        {
            if (_upgradesDeferredThisTurn || _actor.CardMastery.pendingPicks <= 0)
            {
                return false;
            }

            CollectUpgradeSlots();
            if (_upgradeSlots.Count == 0)
            {
                return false;
            }

            _upgradeChoiceIndex = 0;
            _phaseActionState = PhaseActionState.SkillCardUpgrade;
            ShowUpgradeChoice();
            return true;
        }

        // Each upgradable card once, by its first hand slot.
        private void CollectUpgradeSlots()
        {
            _upgradeSlots.Clear();
            var seen = new HashSet<SkillCardDefinition>();
            for (var i = 0; i < CombatParticipant.HandSlotCount; i++)
            {
                if (_actor.TryGetSkillCard(i, out var card) && seen.Add(card) && _actor.CardMastery.CanUpgrade(card))
                {
                    _upgradeSlots.Add(i);
                }
            }
        }

        private void ShowUpgradeChoice()
        {
            var slot = _upgradeSlots[_upgradeChoiceIndex];
            _actor.TryGetSkillCard(slot, out var card);
            HighlightSkillCardSlot(slot);
            var mastery = _actor.CardMastery;
            SkillCardUpgradeChoiceChanged?.Invoke(card, mastery.LevelOf(card), mastery.pendingPicks);
        }

        private void EndSkillCardUpgrade()
        {
            if (!IsPickingSkillCardUpgrade)
            {
                return;
            }

            _upgradeSlots.Clear();
            _phaseActionState = PhaseActionState.Regular;
            SkillCardUpgradeEnded?.Invoke();
        }

        private void ResolveAiSkillCardUpgrades()
        {
            var mastery = _actor.CardMastery;
            while (mastery.pendingPicks > 0)
            {
                CollectUpgradeSlots();
                SkillCardDefinition lowest = null;
                foreach (var slot in _upgradeSlots)
                {
                    _actor.TryGetSkillCard(slot, out var card);
                    if (lowest == null || mastery.LevelOf(card) < mastery.LevelOf(lowest))
                    {
                        lowest = card;
                    }
                }

                if (lowest == null || !mastery.Upgrade(lowest))
                {
                    break;
                }
            }

            _upgradeSlots.Clear();
        }
    }
}
