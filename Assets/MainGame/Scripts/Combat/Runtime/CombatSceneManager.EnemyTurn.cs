using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GARA.Characters;
using UnityEngine;

namespace GARA.Combat
{
    // Placeholder AI for any AI-controlled character, on either side: waits
    // briefly, plays a random loadout card that has a valid target (random
    // picks for the "one"/Multi* modes, costs ignored) the same way a
    // player's card plays, then ends the turn once it's resolved.
    public partial class CombatSceneManager
    {
        [Header("Enemy Turn")]
        [Tooltip("Seconds an enemy waits at the start of its turn before acting.")]
        [SerializeField] private float enemyTurnDelaySeconds = 2f;

        [Tooltip("Seconds a defeated actor's turn waits, letting its death reaction start, before the turn passes on.")]
        [SerializeField] private float defeatedTurnEndDelaySeconds = 1f;

        private IEnumerator PerformAiTurn(CombatParticipant actor, AttackExecutor actorExecutor)
        {
            yield return new WaitForSeconds(enemyTurnDelaySeconds);

            // Defensive guard: BeginPhaseForCurrentActor already routes a
            // stunned (food-coma'd) actor to SkipStunnedTurn instead, but
            // don't rely solely on that — never let a stunned actor act.
            if (actor.IsStunned)
            {
                EndCombatPhase();
                yield break;
            }

            if (!TryPickForcedSkillCard(actor, out var card, out var targets)
                && !TryPickEnemySkillCard(actor, out card, out targets))
            {
                Debug.LogWarning($"[{nameof(CombatSceneManager)}] {actor.definition.displayName} has no usable skill card this turn — ending turn.", this);
                EndCombatPhase();
                yield break;
            }

            // Same path as a player's card, minus the cost.
            _aiActionInProgress = true;
            _aiActionCard = card;
            _parriedEveryHit.Clear();
            StartSkillCard(card, targets);
            yield return new WaitUntil(() => _phaseActionState == PhaseActionState.Regular);
            var parriers = NotifyPerfectParries(actor, card);
            yield return PlayShowByExampleCounters(actor, card, parriers);
            yield return PlayReenactment(actor, card, targets, parriers);
            EndCombatPhase();
        }

        // An Act Again status (see StatusEffectInstance.ActAgain) makes the
        // actor replay its card with the forced target among the picks,
        // whoever else taunts. Used up either way.
        private bool TryPickForcedSkillCard(CombatParticipant actor, out SkillCardDefinition card, out IReadOnlyList<ICombatTarget> targets)
        {
            card = null;
            targets = null;
            var forced = actor.TakeStatuses(status => status.forcedCard != null).LastOrDefault();
            if (forced == null || !(forced.forcedTarget is CombatParticipant forcedTarget) || forcedTarget.IsDefeated)
            {
                return false;
            }

            card = forced.forcedCard;
            targets = PicksIncluding(actor, card, forcedTarget);
            return true;
        }

        // actor's usual picks for card, with target always among them
        // (the only one for a single-target card), taunts or not.
        private List<ICombatTarget> PicksIncluding(CombatParticipant actor, SkillCardDefinition card, CombatParticipant target)
        {
            if (card.TargetModeFor(actor).IsSingle())
            {
                return new List<ICombatTarget> { target };
            }

            var picks = TryResolveEnemyTargets(actor, card, out var resolved) ? resolved.ToList() : new List<ICombatTarget>();
            if (!picks.Contains(target))
            {
                if (picks.Count > 0 && !card.TargetModeFor(actor).IsAll())
                {
                    picks[0] = target;
                }
                else
                {
                    picks.Insert(0, target);
                }
            }

            return picks;
        }

        // Collects every loadout card that has at least one valid target
        // right now and returns one at random, along with its targets.
        private bool TryPickEnemySkillCard(CombatParticipant actor, out SkillCardDefinition card, out IReadOnlyList<ICombatTarget> targets)
        {
            var candidates = new List<(SkillCardDefinition card, IReadOnlyList<ICombatTarget> targets)>();
            foreach (var candidate in actor.SkillCards)
            {
                if (candidate != null && candidate.CanUse(actor) && TryResolveEnemyTargets(actor, candidate, out var candidateTargets))
                {
                    candidates.Add((candidate, candidateTargets));
                }
            }

            if (candidates.Count == 0)
            {
                card = null;
                targets = null;
                return false;
            }

            (card, targets) = candidates[Random.Range(0, candidates.Count)];
            return true;
        }

        private bool TryResolveEnemyTargets(CombatParticipant actor, SkillCardDefinition card, out IReadOnlyList<ICombatTarget> targets)
        {
            var pool = LivingPoolFor(actor, card, out var allowRepeats);
            var picks = card.TargetModeFor(actor).PickRandomTargets(pool, card.multiTargetCount, allowRepeats);
            if (picks.Count > 0)
            {
                picks.AddRange(RandomSecondTargets(actor, card));
            }

            targets = picks.Cast<ICombatTarget>().ToArray();
            return targets.Count > 0;
        }
    }
}
