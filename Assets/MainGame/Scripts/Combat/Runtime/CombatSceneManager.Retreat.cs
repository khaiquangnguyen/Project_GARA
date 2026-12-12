using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GARA.Characters;
using MoreMountains.Tools;
using UnityEngine;

namespace GARA.Combat
{
    // "Retreat if not targeted" (see retreatIfNotTargeted): while an action
    // plays, every living character not involved in it (neither the actor
    // nor a target, on either side) steps back to one of its side's retreat
    // slots, and walks back once the action is over. A side can have all 3
    // members uninvolved, so each side has 3 slots, handed out in formation
    // order so retreating characters never cross paths. Each slot's own
    // sorting order applies while someone stands there.
    public partial class CombatSceneManager
    {
        [Header("Retreat")]
        [Tooltip("Exactly 3 slots for the left (player) side — slot 0 goes to whichever retreating character stands nearest the front of the formation.")]
        [SerializeField] private RetreatSlot[] leftRetreatSlots = new RetreatSlot[BattleParty.Size];

        [Tooltip("Exactly 3 slots for the right (enemy) side — slot 0 goes to whichever retreating character stands nearest the front of the formation.")]
        [SerializeField] private RetreatSlot[] rightRetreatSlots = new RetreatSlot[BattleParty.Size];

        [Tooltip("Seconds from when characters start jumping back to when the attack starts. No wait when no one jumps back.")]
        [Min(0f)]
        [SerializeField] private float attackDelayAfterRetreat = 1f;

        private readonly List<CombatParticipant> _retreated = new();

        // The attack waiting out attackDelayAfterRetreat, if any.
        private Coroutine _attackAfterRetreat;

        // Allies still in an alliesJoinFinale finale's dance window;
        // resolving waits for them.
        private int _finaleDancersPending;

        // Effects held back until a stepped-back character they land on is
        // back on stage; resolving waits for them.
        private int _effectsAwaitingReturn;

        private void RetreatUninvolved(CombatParticipant actor, IReadOnlyList<ICombatTarget> targets)
        {
            if (!retreatIfNotTargeted)
            {
                return;
            }

            var uninvolved = LivingUninvolvedIn(actor, targets);
            RetreatSide(uninvolved, _battle.playerParty, leftRetreatSlots);
            RetreatSide(uninvolved, _battle.enemyParty, rightRetreatSlots);
        }

        private IEnumerator BeginAttackAfterRetreat(SkillCardDefinition card, IReadOnlyList<ICombatTarget> targets)
        {
            yield return new WaitForSeconds(attackDelayAfterRetreat);
            _attackAfterRetreat = null;
            BeginAttack(card, targets);
        }

        private void CancelAttackAfterRetreat()
        {
            if (_attackAfterRetreat != null)
            {
                StopCoroutine(_attackAfterRetreat);
                _attackAfterRetreat = null;
            }
        }

        // Slot each retreated character was sent to, so a re-layout only
        // moves those whose slot changed.
        private readonly Dictionary<CombatParticipant, int> _retreatSlotOf = new();

        // Adds this side's uninvolved members to the retreated, then lays out
        // everyone retreated on the side again: lower retreatPriority nearer
        // the front, higher further out (Chef leftmost), ties in formation
        // order. A character already back there whose slot shifted walks over.
        private void RetreatSide(List<CombatParticipant> uninvolved, BattleParty party, RetreatSlot[] slots)
        {
            var formation = party.Slots.Select(slot => slot.occupant).ToList();
            foreach (var participant in formation)
            {
                if (participant != null && uninvolved.Contains(participant)
                    && _executors.ContainsKey(participant) && !_retreated.Contains(participant))
                {
                    _retreated.Add(participant);
                }
            }

            var onSide = _retreated
                .Where(participant => formation.Contains(participant) && !participant.IsDefeated)
                .OrderBy(participant => participant.definition.retreatPriority)
                .ThenBy(participant => formation.IndexOf(participant))
                .ToList();
            for (var slotIndex = 0; slotIndex < onSide.Count; slotIndex++)
            {
                var participant = onSide[slotIndex];
                if (slotIndex >= slots.Length || slots[slotIndex].anchor == null)
                {
                    Debug.LogWarning($"[{nameof(CombatSceneManager)}] No retreat slot {slotIndex} assigned for {participant.definition.displayName}'s side — they stay in formation.", this);
                    _retreated.Remove(participant);
                    _retreatSlotOf.Remove(participant);
                    continue;
                }

                if (_retreatSlotOf.TryGetValue(participant, out var current) && current == slotIndex)
                {
                    continue;
                }

                var slot = slots[slotIndex];
                _retreatSlotOf[participant] = slotIndex;
                SetSortingOrder(participant, slot.sortingOrder);
                _executors[participant].RetreatTo(slot.anchor.position);
            }
        }

        // alliesJoinFinale: the actor's allies leave the stage for the card,
        // faded like anyone uninvolved even when they're its targets.
        private void RetreatAlliesForFinale(CombatParticipant actor, SkillCardDefinition card)
        {
            if (!card.alliesJoinFinale)
            {
                return;
            }

            var allies = LivingAlliesOf(actor).Where(ally => ally != actor && !_retreated.Contains(ally)).ToList();
            var onPlayerSide = actor.faction == FactionTag.Player;
            RetreatSide(allies, onPlayerSide ? _battle.playerParty : _battle.enemyParty, onPlayerSide ? leftRetreatSlots : rightRetreatSlots);
            foreach (var ally in allies)
            {
                MMEventManager.TriggerEvent(new TargetedStateEvent(ally.SceneRoot, false));
            }
        }

        // alliesJoinFinale: the allies walk back in, unfaded, and dance along
        // until allyDanceDuration (from now) runs out.
        private void BringAlliesBackToDance(CombatParticipant actor, float duration)
        {
            var endTime = Time.time + duration;
            BringAlliesBackToDance(actor, () => Time.time < endTime);
        }

        // The allies walk back in, unfaded, and dance (a random dance clip
        // each time one ends) for as long as keepDancing holds.
        private void BringAlliesBackToDance(CombatParticipant actor, System.Func<bool> keepDancing)
        {
            var allies = _retreated.Where(ally => ally != actor && ally.faction == actor.faction && !ally.IsDefeated).ToList();
            foreach (var ally in allies)
            {
                _retreated.Remove(ally);
                _retreatSlotOf.Remove(ally);
                SetSortingOrder(ally, RestingOrderOf(ally));
                MMEventManager.TriggerEvent(new TargetedStateEvent(ally.SceneRoot, true));
                var executor = _executors[ally];
                executor.ReturnFromRetreat();
                _finaleDancersPending++;
                StartCoroutine(DanceWhile(executor, keepDancing));
            }
        }

        // Dance clips back to back once arrived, cut off when keepDancing
        // stops holding.
        private IEnumerator DanceWhile(AttackExecutor executor, System.Func<bool> keepDancing)
        {
            yield return new WaitUntil(() => !executor.IsBusy || !keepDancing());
            while (keepDancing() && !executor.Participant.IsDefeated)
            {
                executor.PlayDance();
                if (!executor.IsBusy)
                {
                    break;
                }

                yield return new WaitUntil(() => !executor.IsBusy || !keepDancing());
            }

            executor.StopEmote();
            _finaleDancersPending = Mathf.Max(0, _finaleDancersPending - 1);
        }

        // Walks everyone still retreated back into formation and waits until
        // they've all arrived. Anyone defeated while retreated stays where
        // they fell — their death reaction already takes them off screen.
        private IEnumerator ReturnRetreated()
        {
            var returning = _retreated.Where(participant => !participant.IsDefeated).ToList();
            foreach (var participant in returning)
            {
                _executors[participant].ReturnFromRetreat();
            }

            yield return new WaitUntil(() => returning.All(participant => participant.IsDefeated || !_executors[participant].IsBusy));

            foreach (var participant in returning)
            {
                ResetSortingOrder(participant);
            }

            _retreated.Clear();

            _retreatSlotOf.Clear();
        }

        // Who a step's effects land on: its targets, or just the user when
        // none of them reaches further (e.g. Flash Mob's self-heal bars).
        private static IEnumerable<ICombatTarget> AffectedBy(SkillStep step, ICombatTarget user, IEnumerable<ICombatTarget> targets)
        {
            var onlyUser = !step.isFinale && step.effects != null && step.effects.All(effect => effect == null || effect.AffectsOnlyUser);
            return onlyUser ? new[] { user } : targets;
        }

        // Effects never land on someone standing at the back: any of these
        // affected characters still retreated walks back to its spot on
        // stage first (unfaded), and apply runs once they've all arrived.
        // With no one to bring back, apply runs right away.
        private void ApplyOnStage(IEnumerable<ICombatTarget> affected, System.Action apply)
        {
            var returning = affected.OfType<CombatParticipant>()
                .Where(participant => _retreated.Contains(participant) && !participant.IsDefeated)
                .Distinct()
                .ToList();
            if (returning.Count == 0)
            {
                apply();
                return;
            }

            _effectsAwaitingReturn++;
            StartCoroutine(ReturnThenApply(returning, apply));
        }

        private IEnumerator ReturnThenApply(List<CombatParticipant> returning, System.Action apply)
        {
            foreach (var participant in returning)
            {
                _retreated.Remove(participant);
                _retreatSlotOf.Remove(participant);
                MMEventManager.TriggerEvent(new TargetedStateEvent(participant.SceneRoot, true));
                _executors[participant].ReturnFromRetreat();
            }

            yield return new WaitUntil(() => returning.All(participant => participant.IsDefeated || !_executors[participant].IsBusy));
            foreach (var participant in returning)
            {
                ResetSortingOrder(participant);
            }

            try
            {
                apply();
            }
            finally
            {
                _effectsAwaitingReturn = Mathf.Max(0, _effectsAwaitingReturn - 1);
            }
        }

        // Safety rail for an aborted card: puts everyone retreated straight
        // back into formation rather than leaving them stranded.
        private void SnapRetreatedBack()
        {
            foreach (var participant in _retreated)
            {
                if (!participant.IsDefeated)
                {
                    _executors[participant].SnapToStandardPosition();
                }

                ResetSortingOrder(participant);
            }

            _retreated.Clear();

            _retreatSlotOf.Clear();
            _effectsAwaitingReturn = 0;
        }
    }
}
