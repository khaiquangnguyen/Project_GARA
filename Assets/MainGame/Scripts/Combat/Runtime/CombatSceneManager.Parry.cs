using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GARA.Characters;
using GARA.Input;
using GARA.InputSets;
using GARA.Rhythm;
using MoreMountains.Feedbacks;
using MoreMountains.Tools;
using Spine.Unity;
using Unity.Cinemachine;
using UnityEngine;

namespace GARA.Combat
{
    // Parry reaction to an AI-controlled swing: WindowLeadSeconds of game
    // time before its hit (or from the swing's start, or at its hit) time
    // slows almost to a stop and a player-controlled target gets a reaction
    // minigame for its class, with the attack's fixed code. Each correct
    // input plays the swing on by a step, the last one up to the hit. Success
    // cancels the swing and staggers the attacker; failure lets every hit
    // land. Tuning lives on ParrySpec.
    public partial class CombatSceneManager
    {
        private enum ParryAttemptState
        {
            NotRolled,
            Declined,
            Pending,
            Failed,
            Succeeded
        }

        // One swing's parry: rolled once, then gates every impact of it.
        private sealed class ParryAttempt
        {
            public CombatParticipant attacker;
            public AttackExecutor executor;
            public SkillCardDefinition card;
            public AttackAnimationSpec move;
            public IReadOnlyList<ICombatTarget> targets;
            public CombatParticipant reactor;

            // Game-time seconds from the window opening to the swing's hit;
            // -1 when unknown (rolled at the hit itself).
            public float secondsToHit = -1f;

            // Real seconds time takes to ease down to the slow (0 = instant).
            public float slowRampSeconds;

            // Game-time seconds each correct input plays the swing on by.
            public float inputStepSeconds;
            public ParryAttemptState state;

            // Whether the trigger chance lets this swing open its reaction.
            public bool triggers;
            public Action onParried;
            public readonly List<Action> deferredImpacts = new();
        }

        private bool _aiActionInProgress;

        // The AI card in play while _aiActionInProgress.
        private SkillCardDefinition _aiActionCard;

        // Per defender hit by the AI card in play: whether it parried every
        // hit so far.
        private readonly Dictionary<CombatParticipant, bool> _parriedEveryHit = new();

        private ParryAttempt _pendingParryAttempt;
        private ParryReaction _parryReaction;

        // The note bar is on screen ahead of a sequence's lead-in.
        private bool _parryBarShown;

        // True while a parry reaction takes input (its own sounds play).
        public static bool IsParryReactionOpen { get; private set; }
        private Coroutine _parryReactionRoutine;
        private Coroutine _parryHitstopZoomRoutine;
        private CinemachineCamera _parryZoomCamera;
        private LensSettings _parryZoomOriginalLens;
        private Vector3 _parryZoomOriginalPosition;

        // Camera offset at full zoom that centers the parry.
        private Vector3 _parryZoomPan;

        // True while a parry reaction is open (time slowed).
        private bool IsParryReactionActive => _pendingParryAttempt != null;

        private void EnableParry()
        {
            // Static, so it outlives a play session without a domain reload.
            IsParryReactionOpen = false;
            CombatParticipant.HitNotParried += OnHitNotParried;
        }

        private void DisableParry()
        {
            CombatParticipant.HitNotParried -= OnHitNotParried;
            AbortParryReaction();
            EndParryHitstopZoom();
        }

        // Living player-controlled characters on the side the AI actor
        // opposes.
        private List<CombatParticipant> PlayerControlledDefenders()
        {
            return LivingEnemiesOf(_actor).Where(member => member.IsPlayerControlled).ToList();
        }

        // A parry for one AI swing of move at targets, or null when none of
        // them can parry it. onParried runs if it's parried.
        private ParryAttempt BeginParryAttempt(CombatParticipant attacker, AttackExecutor executor, SkillCardDefinition card, AttackAnimationSpec move, IReadOnlyList<ICombatTarget> targets, Action onParried)
        {
            if (!_aiActionInProgress || parrySpec == null || move == null || attacker == null || executor == null || targets == null)
            {
                return null;
            }

            var attempt = new ParryAttempt
            {
                attacker = attacker,
                executor = executor,
                card = card,
                move = move,
                targets = targets,
                triggers = _debugForceParry || UnityEngine.Random.value < parrySpec.TriggerChance,
                onParried = onParried
            };
            return ParryingDefenders(attempt).Count > 0 ? attempt : null;
        }

        // Where attempt's swing opens its reaction; null for no attempt. A
        // sequence opens early by what its slow ramp plays of the swing, and
        // brings its note bar in before that.
        private ParryWindow ParryWindowOf(ParryAttempt attempt)
        {
            if (attempt == null)
            {
                return null;
            }

            var isSequence = ReactsWithSequence(attempt);
            var lead = parrySpec.WindowLeadSeconds + (isSequence ? parrySpec.SequenceSlowRampGameSeconds() : 0f);
            var barLead = isSequence && attempt.triggers ? parrySpec.SequenceBarLeadSeconds : 0f;
            return new ParryWindow(lead, secondsToHit => OnParryWindow(attempt, secondsToHit), barLead, () => ShowParryBar(attempt));
        }

        private void ShowParryBar(ParryAttempt attempt)
        {
            if (attempt.state != ParryAttemptState.NotRolled || IsParryReactionActive || rhythmVisualDriver == null)
            {
                return;
            }

            _parryBarShown = true;
            rhythmVisualDriver.ShowBackground();
        }

        private void HideParryBar()
        {
            if (!_parryBarShown)
            {
                return;
            }

            _parryBarShown = false;
            if (rhythmVisualDriver != null)
            {
                rhythmVisualDriver.HideBackground();
            }
        }

        // Whether the defender RollParry would pick reacts with a sequence.
        private bool ReactsWithSequence(ParryAttempt attempt)
        {
            foreach (var defender in ParryingDefenders(attempt))
            {
                switch (defender.definition != null ? defender.definition.ParryInputStyle : ParryInputStyle.None)
                {
                    case ParryInputStyle.InputSequence when HasCode(attempt.move.ParrySequence):
                        return true;
                    case ParryInputStyle.InputSet or ParryInputStyle.Qte when HasCode(attempt.move.ParrySet):
                        return false;
                }
            }

            return false;
        }

        // The swing's parry window: rolls the attempt if no hit has yet.
        private void OnParryWindow(ParryAttempt attempt, float secondsToHit)
        {
            if (attempt != null && attempt.state == ParryAttemptState.NotRolled)
            {
                attempt.secondsToHit = secondsToHit;
                RollParry(attempt);
            }
        }

        // Call on each impact of the swing: true when the parry holds it
        // back (deferred while the reaction is open, dropped once parried).
        private bool InterceptImpact(ParryAttempt attempt, Action impact)
        {
            if (attempt == null)
            {
                return false;
            }

            if (attempt.state == ParryAttemptState.NotRolled)
            {
                RollParry(attempt);
            }

            switch (attempt.state)
            {
                case ParryAttemptState.Pending:
                    attempt.deferredImpacts.Add(impact);
                    return true;
                case ParryAttemptState.Succeeded:
                    return true;
                default:
                    return false;
            }
        }

        // Living player-controlled targets of the swing on the side its
        // attacker opposes.
        private List<CombatParticipant> ParryingDefenders(ParryAttempt attempt)
        {
            var opponents = LivingEnemiesOf(attempt.attacker);
            return attempt.targets
                .OfType<CombatParticipant>()
                .Where(target => !target.IsDefeated && target.IsPlayerControlled && opponents.Contains(target))
                .Distinct()
                .ToList();
        }

        private void RollParry(ParryAttempt attempt)
        {
            attempt.state = ParryAttemptState.Declined;
            if (IsParryReactionActive)
            {
                return;
            }

            ParryReaction reaction = null;
            foreach (var defender in ParryingDefenders(attempt))
            {
                var bonusSeconds = defender.Passives.ParryWindowBonus(defender, attempt.card);
                reaction = CreateParryReaction(defender, attempt.move, bonusSeconds);
                if (reaction != null)
                {
                    attempt.reactor = defender;
                    attempt.slowRampSeconds = reaction is InputSequenceParryReaction
                        ? parrySpec.FittedSlowRampSeconds(parrySpec.SequenceSlowRampSeconds, attempt.secondsToHit)
                        : 0f;
                    attempt.inputStepSeconds = parrySpec.InputStepGameSeconds(attempt.secondsToHit, reaction.InputCount, reaction.MaxSeconds, attempt.slowRampSeconds);
                    break;
                }
            }

            if (reaction == null || !attempt.triggers)
            {
                HideParryBar();
                return;
            }

            // A sequence takes the bar over as it begins.
            if (reaction is InputSequenceParryReaction)
            {
                _parryBarShown = false;
            }
            else
            {
                HideParryBar();
            }

            attempt.state = ParryAttemptState.Pending;
            reaction.AutoPlay = _debugForceParry ? _debugParryAutoPlay : AutoPlayMode.Off;
            _pendingParryAttempt = attempt;
            _parryReaction = reaction;
            IsParryReactionOpen = true;
            _parryReactionRoutine = StartCoroutine(RunParryReaction(attempt, reaction));
        }

        // The reaction for defender's class, built from move's fixed code
        // cut to the inputs its parry window fits; null when the class
        // can't parry or the code is empty. bonusSeconds (passives) lengthens a set's timer or a
        // sequence's lead-in.
        private ParryReaction CreateParryReaction(CombatParticipant defender, AttackAnimationSpec move, float bonusSeconds)
        {
            var style = defender.definition != null ? defender.definition.ParryInputStyle : ParryInputStyle.None;
            switch (style)
            {
                case ParryInputStyle.InputSequence:
                {
                    var count = parrySpec.SequenceInputsThatFit(move.ParryWindowSeconds);
                    WarnIfCodeShort(move, "sequence", move.ParrySequence, count);
                    return HasCode(move.ParrySequence)
                        ? new InputSequenceParryReaction(rhythmVisualDriver, skillCardInputHost.GetDriver<RhythmSequencePlayer>(), move.ParrySequence.Take(count).ToList(), parrySpec, parrySpec.SequenceLeadInSeconds(bonusSeconds))
                        : null;
                }
                case ParryInputStyle.InputSet:
                // TODO(parry-qte): a real QTE reaction replaces the input set.
                case ParryInputStyle.Qte:
                {
                    var count = parrySpec.SetInputsThatFit(move.ParryWindowSeconds);
                    WarnIfCodeShort(move, "set", move.ParrySet, count);
                    return HasCode(move.ParrySet)
                        ? new InputSetParryReaction(inputSetVisualDriver, skillCardInputHost.GetDriver<InputSetCollectionPlayer>(), move.ParrySet.Take(count).ToList(), parrySpec.SetStartSeconds + bonusSeconds, parrySpec.SetSecondsPerInput)
                        : null;
                }
                default:
                    return null;
            }
        }

        // The window asks for more inputs than move's code holds: the
        // reaction falls short of the window.
        private static void WarnIfCodeShort(AttackAnimationSpec move, string kind, IReadOnlyList<InputToken> code, int count)
        {
            if (HasCode(code) && code.Count < count)
            {
                Debug.LogWarning($"{move.name}: parry window {move.ParryWindowSeconds}s fits {count} {kind} inputs but its parry {kind} has only {code.Count}.", move);
            }
        }

        private static bool HasCode(IReadOnlyList<InputToken> code)
        {
            return code != null && code.Count > 0;
        }

        // Real time, since the reaction slows the game itself.
        private IEnumerator RunParryReaction(ParryAttempt attempt, ParryReaction reaction)
        {
            // The lead-in starts here: a bell warns the parry is coming.
            parrySpec.LeadInSound.Play();
            // Slowed for as long as it's open (eased down over a sequence's
            // lead-in); its impacts are held back meanwhile, and each correct
            // input plays the swing on a step.
            if (attempt.slowRampSeconds > 0f)
            {
                MMTimeScaleEvent.Trigger(MMTimeScaleMethods.For, parrySpec.SlowTimeScale, 0f, true, 0f, true, MMTimeScaleLerpModes.Duration, parrySpec.SequenceSlowRampEase, attempt.slowRampSeconds);
            }
            else
            {
                MMTimeScaleEvent.Trigger(MMTimeScaleMethods.For, parrySpec.SlowTimeScale, 0f, false, 0f, true);
            }
            // Each correct input plays the same hit, louder and higher toward
            // the last: a lead-in to the clang.
            var inputsCleared = 0;
            void PlayInputStep()
            {
                var progress = reaction.InputCount > 1 ? Mathf.Clamp01((float)inputsCleared / (reaction.InputCount - 1)) : 1f;
                parrySpec.InputSound.Play(1f + parrySpec.InputPitchStep * inputsCleared, Mathf.Lerp(parrySpec.InputStartVolume, 1f, progress));
                inputsCleared++;
                PlayParryInputStep(attempt.inputStepSeconds);
            }

            parrySpec.OpenSound.Play();
            reaction.InputCleared += PlayInputStep;
            var maxSeconds = reaction.MaxSeconds;
            var elapsed = 0f;
            reaction.Begin();
            while (!reaction.IsResolved && elapsed < maxSeconds)
            {
                yield return null;
                elapsed += Time.unscaledDeltaTime;
                reaction.Tick(Time.unscaledDeltaTime);
            }

            reaction.InputCleared -= PlayInputStep;
            if (!reaction.IsResolved)
            {
                reaction.Abort();
            }

            var succeeded = reaction.Succeeded;
            _parryReactionRoutine = null;
            EndParryReaction();
            if (succeeded)
            {
                parrySpec.SuccessSound.Play();
                parrySpec.SuccessRingSound.Play();
                ResolveParrySuccess(attempt);
            }
            else
            {
                parrySpec.FailSound.Play();
                ResolveParryFailure(attempt);
            }
        }

        // Plays the slowed swing on by gameSeconds: a short burst at the
        // step time scale on top of the slow, which pops itself after.
        private void PlayParryInputStep(float gameSeconds)
        {
            if (gameSeconds <= 0f)
            {
                return;
            }

            var stepScale = parrySpec.InputStepTimeScale;
            MMTimeScaleEvent.Trigger(MMTimeScaleMethods.For, stepScale, gameSeconds / stepScale, false, 0f, false);
        }

        // Restores time and hides the reaction.
        private void EndParryReaction()
        {
            MMTimeScaleEvent.Reset();
            _parryReaction?.End();
            _parryReaction = null;
            IsParryReactionOpen = false;
            _pendingParryAttempt = null;
        }

        // Safety rail (phase or component ending mid-reaction): time back to
        // normal, the attempt failed without landing its held-back hits.
        private void AbortParryReaction()
        {
            HideParryBar();
            if (_pendingParryAttempt == null)
            {
                return;
            }

            if (_parryReactionRoutine != null)
            {
                StopCoroutine(_parryReactionRoutine);
                _parryReactionRoutine = null;
            }

            var attempt = _pendingParryAttempt;
            _parryReaction?.Abort();
            EndParryReaction();
            attempt.state = ParryAttemptState.Failed;
            attempt.deferredImpacts.Clear();
        }

        // The reactor still swings its parry once its input is done, then
        // the held-back hits land, in order.
        private void ResolveParryFailure(ParryAttempt attempt)
        {
            attempt.state = ParryAttemptState.Failed;
            if (attempt.reactor != null && _executors.TryGetValue(attempt.reactor, out var reactorExecutor))
            {
                reactorExecutor.PlayParry();
            }

            var impacts = attempt.deferredImpacts.ToList();
            attempt.deferredImpacts.Clear();
            foreach (var impact in impacts)
            {
                impact();
            }
        }

        // Every player-controlled target of the swing is credited; the
        // attacker's swing is cancelled and it staggers back.
        private void ResolveParrySuccess(ParryAttempt attempt)
        {
            attempt.state = ParryAttemptState.Succeeded;
            attempt.deferredImpacts.Clear();
            PlayParryHitstop(attempt.reactor, attempt.executor.Participant);
            foreach (var defender in ParryingDefenders(attempt))
            {
                if (_aiActionInProgress && !_parriedEveryHit.ContainsKey(defender))
                {
                    _parriedEveryHit[defender] = true;
                }

                defender.NotifyParrySucceeded(attempt.attacker);
                if (_executors.TryGetValue(defender, out var defenderExecutor))
                {
                    defenderExecutor.PlayParry();
                }

                if (parrySpec.SuccessVfx != null && defender.SceneRoot != null)
                {
                    PlayTargetVfx(parrySpec.SuccessVfx, defender);
                }
            }

            var performer = attempt.executor.Participant;
            if (performer != null && performer.SceneRoot != null)
            {
                MMEventManager.TriggerEvent(new ParriedStateEvent(performer.SceneRoot));
            }

            attempt.onParried?.Invoke();

            var away = 1f;
            if (performer != null && performer.SceneTransform != null && attempt.reactor != null && attempt.reactor.SceneTransform != null)
            {
                away = Mathf.Sign(performer.SceneTransform.position.x - attempt.reactor.SceneTransform.position.x);
            }

            attempt.executor.PlayParryStagger(away, parrySpec);
        }

        // Freezes time with the camera zoomed in on the parry, then zooms back
        // out once time resumes.
        private void PlayParryHitstop(CombatParticipant reactor, CombatParticipant attacker)
        {
            var seconds = parrySpec.SuccessHitstopSeconds;
            if (seconds <= 0f)
            {
                return;
            }

            EndParryHitstopZoom();
            _parryHitstopZoomRoutine = StartCoroutine(RunParryHitstop(seconds, parrySpec.SuccessHitstopZoom, reactor, attacker));
        }

        // Real time, since the hitstop freezes the game.
        private IEnumerator RunParryHitstop(float seconds, float zoom, CombatParticipant reactor, CombatParticipant attacker)
        {
            var brain = Camera.main != null ? Camera.main.GetComponent<CinemachineBrain>() : null;
            _parryZoomCamera = zoom > 1f && brain != null ? brain.ActiveVirtualCamera as CinemachineCamera : null;
            if (_parryZoomCamera != null)
            {
                _parryZoomOriginalLens = _parryZoomCamera.Lens;
                _parryZoomOriginalPosition = _parryZoomCamera.transform.position;
                _parryZoomPan = ParryZoomPan(zoom, reactor, attacker);
            }

            SetParryZoom(zoom, 1f);
            MMFreezeFrameEvent.Trigger(seconds, 0f);
            yield return new WaitForSecondsRealtime(seconds);

            var zoomOut = parrySpec.SuccessHitstopZoomOutSeconds;
            for (var elapsed = 0f; elapsed < zoomOut; elapsed += Time.unscaledDeltaTime)
            {
                var t = elapsed / zoomOut;
                SetParryZoom(zoom, 1f - t * t * (3f - 2f * t));
                yield return null;
            }

            _parryHitstopZoomRoutine = null;
            EndParryHitstopZoom();
        }

        // Lens at amount (0-1) of the way to zoom.
        private void SetParryZoom(float zoom, float amount)
        {
            if (_parryZoomCamera == null)
            {
                return;
            }

            var scale = Mathf.Lerp(1f, zoom, amount);
            var lens = _parryZoomOriginalLens;
            lens.OrthographicSize /= scale;
            lens.FieldOfView /= scale;
            _parryZoomCamera.Lens = lens;
            _parryZoomCamera.transform.position = _parryZoomOriginalPosition + _parryZoomPan * amount;
        }

        // Pan toward the midpoint of reactor and attacker, kept so the
        // zoomed view stays inside the unzoomed one (orthographic only).
        private Vector3 ParryZoomPan(float zoom, CombatParticipant reactor, CombatParticipant attacker)
        {
            var outputCamera = Camera.main;
            if (outputCamera == null || !outputCamera.orthographic)
            {
                return Vector3.zero;
            }

            var bounds = new Bounds();
            var hasBounds = false;
            foreach (var participant in new[] { reactor, attacker })
            {
                if (participant == null || participant.SceneRoot == null)
                {
                    continue;
                }

                var skeleton = participant.SceneRoot.GetComponentInChildren<SkeletonRenderer>();
                var meshRenderer = skeleton != null ? skeleton.GetComponent<MeshRenderer>() : null;
                var participantBounds = meshRenderer != null ? meshRenderer.bounds : new Bounds(participant.SceneTransform.position, Vector3.zero);
                if (hasBounds)
                {
                    bounds.Encapsulate(participantBounds);
                }
                else
                {
                    bounds = participantBounds;
                    hasBounds = true;
                }
            }

            if (!hasBounds)
            {
                return Vector3.zero;
            }

            var halfHeight = _parryZoomOriginalLens.OrthographicSize;
            var spareY = halfHeight - halfHeight / zoom;
            var spareX = spareY * outputCamera.aspect;
            var offset = bounds.center - _parryZoomOriginalPosition;
            return new Vector3(Mathf.Clamp(offset.x, -spareX, spareX), Mathf.Clamp(offset.y, -spareY, spareY), 0f);
        }

        // Puts the camera's lens back, cutting any running zoom short.
        private void EndParryHitstopZoom()
        {
            if (_parryHitstopZoomRoutine != null)
            {
                StopCoroutine(_parryHitstopZoomRoutine);
                _parryHitstopZoomRoutine = null;
            }

            if (_parryZoomCamera != null)
            {
                _parryZoomCamera.Lens = _parryZoomOriginalLens;
                _parryZoomCamera.transform.position = _parryZoomOriginalPosition;
                _parryZoomCamera = null;
            }
        }

        private void OnHitNotParried(CombatParticipant participant)
        {
            if (_aiActionInProgress)
            {
                _parriedEveryHit[participant] = false;
                participant.Passives.NotifySkillHitNotParried(participant, _actor, _aiActionCard);
            }
        }

        // Once attacker's card has resolved: tells every defender that
        // parried all of its hits (see Show by Example), and returns them.
        private List<CombatParticipant> NotifyPerfectParries(CombatParticipant attacker, SkillCardDefinition card)
        {
            var parriers = new List<CombatParticipant>();
            foreach (var entry in _parriedEveryHit)
            {
                if (entry.Value && !entry.Key.IsDefeated)
                {
                    parriers.Add(entry.Key);
                    entry.Key.Passives.NotifySkillPerfectlyParried(entry.Key, attacker, card);
                }
            }

            _parriedEveryHit.Clear();
            return parriers;
        }
    }
}
