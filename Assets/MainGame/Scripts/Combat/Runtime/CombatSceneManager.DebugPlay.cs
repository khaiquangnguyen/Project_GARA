using System.Collections.Generic;
using System.Linq;
using GARA.Characters;
using GARA.Input;
using UnityEngine;

namespace GARA.Combat
{
    // Dev tool hook (Character Test window): plays any card for any
    // character right now, skipping turn order, costs, loadout and side
    // checks, with targets picked from the card's usual pool. The card
    // borrows the actor slot; the turn's own actor is handed back once it
    // resolves.
    public partial class CombatSceneManager
    {
        private bool _debugPlaying;

        // AutoPlayMode.NoInput: no input phase, the moves play all perfect.
        private bool _debugSkipInput;

        // Set by a parry test play: the card counts as an AI action and its
        // parry always opens, whatever ParrySpec's chance.
        private bool _debugForceParry;

        // How a parry test's reaction plays: Off waits for real input,
        // Perfect succeeds, RandomFail fails (see ParryReaction.AutoPlay).
        private AutoPlayMode _debugParryAutoPlay;
        private CombatParticipant _debugSavedActor;
        private AttackExecutor _debugSavedExecutor;

        public IReadOnlyList<CombatParticipant> DebugParticipants =>
            _battle != null ? _battle.AllParticipants.ToList() : new List<CombatParticipant>();

        // Why a card can't be test-played right now, or null when it can.
        public string DebugPlayBlocker
        {
            get
            {
                if (_battle == null)
                {
                    return "No battle running.";
                }

                if (_phaseActionState == PhaseActionState.SkillCardInput || _phaseActionState == PhaseActionState.SkillCardResolving || _debugPlaying)
                {
                    return "A card is still playing.";
                }

                if (_aiActionInProgress || (_actor != null && !_actor.IsPlayerControlled))
                {
                    return "Wait for a player-controlled turn (an AI turn would start its own card).";
                }

                return null;
            }
        }

        // forcedTarget: null picks targets the card's usual way (taunt,
        // card-forced targets, random); otherwise every primary hit goes to it.
        public bool DebugPlaySkillCard(CombatParticipant performer, SkillCardDefinition card, AutoPlayMode mode, CombatParticipant forcedTarget, out string error)
        {
            return DebugPlay(performer, card, mode, false, forcedTarget, out error);
        }

        // Plays card as an AI attack at a target that can parry it, with
        // the parry reaction guaranteed to open. parryMode decides the
        // defender's input: Off = real input, Perfect = success,
        // RandomFail = failure.
        public bool DebugPlayParryTest(CombatParticipant performer, SkillCardDefinition card, AutoPlayMode parryMode, CombatParticipant forcedTarget, out string error)
        {
            _debugParryAutoPlay = parryMode;
            return DebugPlay(performer, card, AutoPlayMode.Off, true, forcedTarget, out error);
        }

        private bool DebugPlay(CombatParticipant performer, SkillCardDefinition card, AutoPlayMode mode, bool forceParry, CombatParticipant forcedTarget, out string error)
        {
            error = DebugPlayBlocker;
            if (error != null)
            {
                return false;
            }

            if (performer == null || card == null || !_executors.TryGetValue(performer, out var executor))
            {
                error = "Pick a character and a card.";
                return false;
            }

            if (performer.IsDefeated)
            {
                error = $"{performer.definition.displayName} is defeated.";
                return false;
            }

            if (performer.definition.FindSkillCardState(card) == null && !(card is FormReplaySkillCard))
            {
                error = $"{performer.definition.displayName} has no state that plays {card.name}.";
                return false;
            }

            var pool = LivingPoolFor(performer, card, out var allowRepeats);
            if (forceParry)
            {
                if (performer.IsPlayerControlled)
                {
                    error = $"{performer.definition.displayName} is player-controlled: only AI attacks can be parried.";
                    return false;
                }

                if (forcedTarget != null && !CanParryReact(forcedTarget))
                {
                    error = $"{forcedTarget.definition.displayName} can't parry: pick a player-controlled target with a parry reaction.";
                    return false;
                }

                if (forcedTarget == null && !pool.Any(CanParryReact))
                {
                    error = $"No player-controlled target of {card.displayName} has a parry reaction.";
                    return false;
                }
            }

            if (forcedTarget != null && forcedTarget.IsDefeated)
            {
                error = $"{forcedTarget.definition.displayName} is defeated.";
                return false;
            }

            var targets = card.TargetModeFor(performer).IsSingle()
                ? pool.OrderBy(_ => Random.value).Take(1).ToList()
                : card.TargetModeFor(performer).PickRandomTargets(pool, card.multiTargetCount, allowRepeats);

            // Hard force: the usual picks are swapped for the chosen target,
            // one per pick (once for hit-everyone cards).
            if (forcedTarget != null)
            {
                var count = card.TargetModeFor(performer).IsAll() ? 1 : Mathf.Max(1, targets.Count);
                targets = Enumerable.Repeat(forcedTarget, count).ToList();
            }
            if (targets.Count > 0)
            {
                targets.AddRange(RandomSecondTargets(performer, card));
            }

            if (targets.Count == 0)
            {
                error = $"No living targets for {card.displayName} ({card.TargetModeFor(performer)}).";
                return false;
            }

            // The parry reactor is the first target that can parry.
            if (forceParry && forcedTarget == null && !targets.Any(CanParryReact))
            {
                var reactor = pool.Where(CanParryReact).OrderBy(_ => Random.value).First();
                if (card.TargetModeFor(performer).IsSingle())
                {
                    targets[0] = reactor;
                }
                else
                {
                    targets.Insert(0, reactor);
                }
            }

            // Drop any half-picked card the player had open.
            if (_phaseActionState == PhaseActionState.SkillCardTargeting)
            {
                ClearTargetPicking();
                _phaseActionState = PhaseActionState.Regular;
            }

            _debugPlaying = true;
            _debugSavedActor = _actor;
            _debugSavedExecutor = _actorExecutor;
            _actor = performer;
            _actorExecutor = executor;
            if (forceParry)
            {
                _debugForceParry = true;
                _aiActionInProgress = true;
                _aiActionCard = card;
                _parriedEveryHit.Clear();
            }

            skillCardInputHost.SetAutoPlay(mode);
            _debugSkipInput = mode == AutoPlayMode.NoInput;

            var label = forceParry ? $"parry test, {_debugParryAutoPlay}" : mode.ToString();
            Debug.Log($"[{nameof(CombatSceneManager)}] Test-playing {card.displayName} as {performer.definition.displayName} ({label}) on {string.Join(", ", targets.Select(t => t.definition.displayName))}.");
            StartSkillCard(card, targets.Cast<ICombatTarget>().ToList());
            return true;
        }

        private static bool CanParryReact(CombatParticipant target)
        {
            return target.IsPlayerControlled && target.definition.ParryInputStyle != ParryInputStyle.None;
        }

        // Hands the actor slot back to the turn's own actor after a test play.
        private void EndDebugPlay()
        {
            if (!_debugPlaying)
            {
                return;
            }

            _debugPlaying = false;
            skillCardInputHost.SetAutoPlay(AutoPlayMode.Off);
            _debugSkipInput = false;
            if (_debugForceParry)
            {
                _debugForceParry = false;
                _debugParryAutoPlay = AutoPlayMode.Off;
                _aiActionInProgress = false;
                _aiActionCard = null;
                _parriedEveryHit.Clear();
            }

            var performer = _actor;
            _actor = _debugSavedActor;
            _actorExecutor = _debugSavedExecutor;
            ResetSortingOrder(performer);
            if (_actor != null)
            {
                ResetSortingOrder(_actor);
            }

            _debugSavedActor = null;
            _debugSavedExecutor = null;
            if (_actor != null)
            {
                AnnounceActiveActor(_actor, true);
                RefreshHand();
            }

            RefreshStatusBarVisibility();
        }
    }
}
