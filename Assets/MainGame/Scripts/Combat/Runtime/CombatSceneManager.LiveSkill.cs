using System.Collections;
using System.Collections.Generic;
using GARA.Characters;
using GARA.Rhythm;
using MoreMountains.Tools;
using Spine.Unity;
using UnityEngine;

namespace GARA.Combat
{
    // Live skill cards (ILiveSkillInputSession): the actor dashes in to the
    // opening move's range before the minigame, then plays each step's
    // attack on the card's own state as the session emits it, resolving the
    // step's effects on its hit. Bar steps play at the card's positionMode;
    // the finale plays animationSpec at finalePositionMode and drops the spec's announcement onto each target so
    // it lands on the finale's hit frame. Each hit plays its spec's
    // feedback prefab on the actor, and flies its projectile (if any) to each
    // target first, the effects landing on arrival.
    public partial class CombatSceneManager
    {
        // Spec projectiles still flying; resolving waits for them.
        private int _projectilesInFlight;

        private void BeginLiveSkillCard(SkillCardDefinition card, IReadOnlyList<ICombatTarget> targets, ILiveSkillInputSession session)
        {
            var battleQuery = _battle.QueryFor(_actor);
            var actor = _actor;
            var executor = _performerExecutor;
            var mirrorSteps = _mirrorReplay ? new List<MirrorStep>() : null;
            var state = PerformerStateOf(card);
            var liveCardState = executor.Participant.ResolveLiveState(state) as SkillCardState;
            var stepsLanded = 0;
            var cut = false;
            // A parried swing cancels the rest of the card.
            var parried = false;
            var finalePending = false;
            var stepPicks = new Dictionary<int, IReadOnlyList<ICombatTarget>>();
            var struck = new List<ICombatTarget>();
            var alliesDancing = false;
            // What the user's throwing hand shows, until it lets go.
            HeldProjectile held = null;
            // The bar whose beats the user is dancing to, or -1.
            var danceBar = -1;
            ICombatTarget pendingMoveTarget = null;
            AttackAnimationSpec pendingMoveSpec = null;
            var pendingMoveIndex = -1;
            // Skipped input emits every step at once, so they have to queue.
            var sequential = session is ISequentialLiveSkillInputSession || _debugSkipInput;
            var queuedSteps = new Queue<SkillStep>();
            var spotlight = ShowSpotlight(card, targets);
            var shadowScreen = ShowShadowScreen(card, _performer ?? actor);
            // The card's performVfx, looping from its first effects landing
            // until the card resolves.
            GameObject performFx = null;

            var cues = session as ILiveSkillInputCues;
            session.StepPerformed += OnStep;
            session.StepStarting += OnStepStarting;
            executor.ActionFinished += OnStepFinished;
            if (cues != null)
            {
                cues.ClipCued += OnClipCued;
            }

            if (shadowScreen != null && shadowScreen.IntroDuration > 0f)
            {
                StartCoroutine(StartAfterIntro(shadowScreen.IntroDuration));
            }
            else
            {
                BeginCard();
            }

            // Lets the shadow screen close and light up before the first move.
            IEnumerator StartAfterIntro(float seconds)
            {
                yield return new WaitForSeconds(seconds);
                BeginCard();
            }

            void BeginCard()
            {
                // The character's start pose for its cards (e.g. the Chef's
                // wait clips), before any dash-in or input.
                var poses = card.StartPosesFor(executor.Participant.definition);
                if (poses != null && poses.Count > 0)
                {
                    executor.PlayHeldLoop(poses[Random.Range(0, poses.Count)]);
                }

                if (card.positionMode == ActionPositionMode.MoveInFrontOfEnemy && targets.Count > 0)
                {
                    executor.MoveInFrontOf(TargetsOf(false, 0)[0], state, BeginSession, session.OpeningMove);
                }
                else
                {
                    BeginSession();
                }
            }

            void BeginSession()
            {
                // The phase may have ended during the dash.
                if (_activeSession != session)
                {
                    Unsubscribe();
                    return;
                }

                var staging = liveCardState != null ? liveCardState.BeforeLiveSession(executor, targets, StrikeDuringStaging) : null;
                if (staging != null)
                {
                    StartCoroutine(BeginSessionAfter(staging));
                    return;
                }

                session.Begin(OnCompleted);
            }

            // The card's staging effects on what its staging strikes (e.g.
            // Field Cooking's cut), before input: ungated, at full marks.
            void StrikeDuringStaging(ICombatTarget target)
            {
                if (target == null || target.IsDefeated)
                {
                    return;
                }

                var struckTargets = new[] { target };
                var full = new SkillPerformance(1f, SkillPerformanceTier.Perfect, false, null);
                CombatParticipant.DamageSource = actor;
                try
                {
                    foreach (var effect in card.StagingEffects)
                    {
                        effect?.ApplyEffect(new SkillEffectContext(battleQuery, actor, struckTargets, full));
                    }
                }
                finally
                {
                    CombatParticipant.DamageSource = null;
                }
            }

            // The card's own staging (e.g. the foe into the Chef's pot) plays
            // out before the input set shows.
            IEnumerator BeginSessionAfter(IEnumerator staging)
            {
                yield return staging;
                if (_activeSession != session)
                {
                    liveCardState.AfterLiveSkillCard();
                    Unsubscribe();
                    yield break;
                }

                session.Begin(OnCompleted);
            }

            void OnStep(SkillStep step)
            {
                // The bar the user danced through is done: its move takes over.
                if (!step.isFinale && step.index == danceBar)
                {
                    danceBar = -1;
                    executor.StopEmote();
                }

                if (step.isFinale)
                {
                    finalePending = true;
                    StartCoroutine(PlayFinaleAfterDelay(step));
                    return;
                }

                var throws = SplitIntoThrows(step);
                if (throws != null)
                {
                    var queueRunning = queuedSteps.Count > 0;
                    foreach (var single in throws)
                    {
                        queuedSteps.Enqueue(single);
                    }

                    if (queueRunning)
                    {
                        return;
                    }

                    if (executor.IsEmoting)
                    {
                        StartCoroutine(PlayQueueAfterEmote());
                    }
                    else if (!executor.IsBusy)
                    {
                        PlayNextQueued();
                    }

                    return;
                }

                if (sequential && (executor.IsBusy || queuedSteps.Count > 0))
                {
                    queuedSteps.Enqueue(step);
                    // A cued clip doesn't raise ActionFinished: start the
                    // queue once it's done.
                    if (executor.IsEmoting && queuedSteps.Count == 1)
                    {
                        StartCoroutine(PlayQueueAfterEmote());
                    }

                    return;
                }

                PlayStep(step);
            }

            // An input cue (e.g. a cooking clip per cleared set): animation
            // only, cutting the last cue, never a move in progress. It holds
            // its last frame while the sets go on; the card's end idles it.
            void OnClipCued(string clip)
            {
                if (executor.IsBusy && !executor.IsEmoting || queuedSteps.Count > 0)
                {
                    return;
                }

                executor.PlayEmote(clip, holdPose: true);
            }

            IEnumerator PlayQueueAfterEmote()
            {
                yield return new WaitUntil(() => !executor.IsEmoting);
                if (!executor.IsBusy)
                {
                    PlayNextQueued();
                }
            }

            // False when nothing queued is left to play. A throw whose target
            // fell before its turn goes to a new random pick, or is dropped
            // when the card throws at everyone anyway.
            bool PlayNextQueued()
            {
                while (queuedSteps.Count > 0)
                {
                    var next = queuedSteps.Dequeue();
                    if (cut && next.target != null)
                    {
                        continue;
                    }

                    if (next.target != null && next.target.IsDefeated)
                    {
                        var picks = card.stepTargeting == StepTargeting.RandomLivingPick ? TargetsOf(false, next.index) : null;
                        if (picks == null || picks.Count == 0 || picks[0].IsDefeated)
                        {
                            continue;
                        }

                        next = ThrowAt(next, picks[0]);
                    }

                    PlayStep(next);
                    return true;
                }

                return false;
            }

            // A thrown projectile (ProjectileThrow) leaves one per swing: the
            // step (or each step of its volley) becomes a throw per target.
            // Null when the step throws nothing.
            List<SkillStep> SplitIntoThrows(SkillStep step)
            {
                var parts = step.volley ?? new[] { step };
                List<SkillStep> throws = null;
                foreach (var part in parts)
                {
                    var move = part.animation != null ? part.animation : card.animationSpec;
                    if (part.whiffs || move == null || move.Projectile == null || !move.Projectile.TryGetComponent<ProjectileThrow>(out _))
                    {
                        return null;
                    }

                    throws ??= new List<SkillStep>();
                    foreach (var target in TargetsOf(part.isFinale, part.index))
                    {
                        throws.Add(ThrowAt(part, target));
                    }
                }

                return throws;
            }

            SkillStep ThrowAt(SkillStep step, ICombatTarget target)
            {
                return new SkillStep(step.animation, step.performance, step.effects, step.isFinale, step.index, target: target);
            }

            // Lets the last step's swing finish, then holds finaleDelay.
            IEnumerator PlayFinaleAfterDelay(SkillStep step)
            {
                yield return new WaitUntil(() => !executor.IsBusy && queuedSteps.Count == 0);
                if (card.finaleDelay > 0f)
                {
                    yield return new WaitForSeconds(card.finaleDelay);
                }

                var throws = SplitIntoThrows(step);
                if (throws != null)
                {
                    foreach (var single in throws)
                    {
                        queuedSteps.Enqueue(single);
                    }

                    PlayNextQueued();
                }
                else
                {
                    PlayStep(step);
                }

                finalePending = false;

                // The finale's curtain call: lights and applause once it's done.
                var finaleMove = (step.animation != null ? step.animation : card.animationSpec) as FinaleAttackAnimationSpec;
                if (finaleMove == null)
                {
                    yield break;
                }

                yield return null;
                yield return new WaitUntil(() => !executor.IsBusy);
                if (!parried && !cut)
                {
                    executor.PlayHitFeedback(finaleMove.LightEffect);
                    finaleMove.CheerSound.Play();
                }
            }

            void PlayStep(SkillStep step)
            {
                if (parried)
                {
                    return;
                }

                stepsLanded++;
                List<PerfectAnnouncementDropEffect> drops = null;
                var swingTime = Time.time;
                var positionMode = step.isFinale ? card.finalePositionMode : card.positionMode;
                var stepTargets = step.target != null ? new[] { step.target } : TargetsOf(step.isFinale, step.index);
                if (pendingMoveIndex == step.index)
                {
                    pendingMoveTarget = null;
                }

                if (step.isFinale && card.alliesJoinFinale && card.allyDanceFromBar < 0)
                {
                    BringAlliesBackToDance(actor, card.allyDanceDuration);
                }

                var teleport = card.teleportBetweenSteps && !step.isFinale;
                var swingMove = step.animation != null ? step.animation : card.animationSpec;
                var parry = step.whiffs ? null : BeginParryAttempt(actor, executor, card, swingMove, stepTargets, OnParried);

                // Which hit of this step's clip lands next (multi-hit clips
                // impact on each, see ImpactOnEveryHit).
                var nextHit = 0;
                executor.PlayAction(state, stepTargets, positionMode, spec: step.animation, beforeAttack: BeforeAttack, teleport: teleport, parryWindow: ParryWindowOf(parry), onImpact: () =>
                {
                    if (step.whiffs || cut)
                    {
                        return;
                    }

                    if (InterceptImpact(parry, Impact))
                    {
                        return;
                    }

                    Impact();
                });

                void Impact()
                {
                    // A deferred hit can land after a later one cut the swing.
                    if (cut)
                    {
                        return;
                    }

                    if (IsHitCut(actor))
                    {
                        cut = true;
                        StartCoroutine(InterruptNextFrame(executor));
                        return;
                    }

                    var move = swingMove;
                    var hit = nextHit++;
                    executor.PlayHitFeedback(move != null ? move.HitFeedback : null);

                    if (step.volley != null)
                    {
                        // Every step of the volley lands on this one swing,
                        // each on its own picks with its own projectile.
                        foreach (var landing in step.volley)
                        {
                            Land(landing, TargetsOf(false, landing.index), landing.animation != null ? landing.animation : move, hit);
                        }
                    }
                    else
                    {
                        Land(step, stepTargets, move, hit);
                    }

                    LandDrops();
                    if (step.isFinale && spotlight != null)
                    {
                        spotlight.Hit();
                    }

                    if (step.isFinale && shadowScreen != null)
                    {
                        shadowScreen.Hit();
                    }
                }

                // The whole card stops: no more steps, and its input ends.
                void OnParried()
                {
                    parried = true;
                    cut = true;
                    queuedSteps.Clear();
                    pendingMoveTarget = null;
                    if (_activeSession == session)
                    {
                        session.Abort();
                    }
                }

                void Land(SkillStep landing, IReadOnlyList<ICombatTarget> landingTargets, AttackAnimationSpec move, int hit)
                {
                    if (landing.isFinale && move is FinaleAttackAnimationSpec finale && finale.StatusCarrier != null)
                    {
                        _projectilesInFlight++;
                        LaunchStatusCarrier(finale.StatusCarrier, actor, landing.effects, landingTargets, () =>
                        {
                            _projectilesInFlight = Mathf.Max(0, _projectilesInFlight - 1);
                            ApplyStepEffects(landing, landingTargets, move, hit);
                        });
                    }
                    else if (move != null && move.Projectile != null)
                    {
                        LaunchProjectiles(landing, landingTargets, move, hit);
                    }
                    else
                    {
                        ApplyStepEffects(landing, landingTargets, move, hit);
                    }
                }

                // One projectile per target; the step's effects land once the
                // last one arrives.
                void LaunchProjectiles(SkillStep landing, IReadOnlyList<ICombatTarget> landingTargets, AttackAnimationSpec move, int hit)
                {
                    var from = executor.Participant.SceneTransform;
                    var userSkeleton = UserSkeleton();
                    var isThrow = move.Projectile.TryGetComponent<ProjectileThrow>(out _);
                    var inFlight = 0;
                    foreach (var target in landingTargets)
                    {
                        if (from == null || !(target is CombatParticipant { SceneTransform: { } to } catcher))
                        {
                            continue;
                        }

                        var lift = Vector3.up * move.ProjectileHeight;
                        inFlight++;
                        _projectilesInFlight++;
                        ProjectileFlight.Launch(move, from.position + lift, to.position + lift, () =>
                        {
                            _projectilesInFlight = Mathf.Max(0, _projectilesInFlight - 1);
                            if (isThrow && catcher.Allegiance == actor.Allegiance)
                            {
                                MMEventManager.TriggerEvent(new ThrowCaughtStateEvent(catcher.SceneRoot));
                            }

                            if (--inFlight == 0)
                            {
                                ApplyStepEffects(landing, landingTargets, move, hit);
                            }
                        }, userSkeleton, held);
                    }

                    DropHeld();
                    if (inFlight == 0)
                    {
                        ApplyStepEffects(landing, landingTargets, move, hit);
                    }
                }

                void ApplyStepEffects(SkillStep landing, IReadOnlyList<ICombatTarget> landingTargets, AttackAnimationSpec move, int hit)
                {
                    ApplyOnStage(AffectedBy(landing, actor, landingTargets), () => ApplyStepEffectsOnStage(landing, landingTargets, move, hit));
                }

                void ApplyStepEffectsOnStage(SkillStep landing, IReadOnlyList<ICombatTarget> landingTargets, AttackAnimationSpec move, int hit)
                {
                    if (landing.isFinale)
                    {
                        PlayFinaleTargetEffect(move, landingTargets);
                    }

                    if (landing.effects == null)
                    {
                        return;
                    }

                    if (!landing.isFinale)
                    {
                        foreach (var target in landingTargets)
                        {
                            if (!struck.Contains(target))
                            {
                                struck.Add(target);
                            }
                        }
                    }

                    // Starts with the first effects to land (e.g. Song of
                    // Vigor's heal) and loops through the finale's.
                    if (performFx == null && card.performVfx != null && executor.Participant != null)
                    {
                        performFx = PlayBehindVfx(card.performVfx, executor.Participant);
                    }

                    CombatParticipant.DamageSource = actor;
                    try
                    {
                        foreach (var effect in landing.effects)
                        {
                            if (effect != null)
                            {
                                effect.ApplyEffect(new SkillEffectContext(battleQuery, actor, landingTargets, landing.performance, hit));
                            }
                        }

                        // The mirror replays the bars only, never the finale.
                        if (!landing.isFinale)
                        {
                            mirrorSteps?.Add(new MirrorStep(landing, landingTargets, positionMode, actor.SceneTransform != null ? actor.SceneTransform.position : (Vector3?)null, swingTime));
                        }

                        SyncMirrorFigures();
                    }
                    finally
                    {
                        CombatParticipant.DamageSource = null;
                    }
                }

                void LandDrops()
                {
                    if (drops == null)
                    {
                        return;
                    }

                    foreach (var drop in drops)
                    {
                        if (drop != null)
                        {
                            drop.Land();
                        }
                    }
                }

                // Runs right before the swing, so the drop is timed from it.
                float BeforeAttack()
                {
                    swingTime = Time.time;
                    if (step.target != null)
                    {
                        executor.FaceTowards(step.target);
                        DropHeld();
                        held = HeldProjectile.Show(UserSkeleton(), swingMove);
                    }

                    if (!step.isFinale)
                    {
                        return 0f;
                    }

                    drops = DropPerfectAnnouncements(card, state, stepTargets, executor, out var leadIn);
                    return leadIn;
                }
            }

            // Moves in front of the starting step's own target, so the
            // performer is already there while its input plays.
            void OnStepStarting(int index, AttackAnimationSpec move)
            {
                // allyDanceFromBar: the allies come back and dance from this
                // bar until the card ends.
                if (card.alliesJoinFinale && index == card.allyDanceFromBar && !alliesDancing)
                {
                    alliesDancing = true;
                    StartCoroutine(BringAlliesAfterDelay());
                }

                // No input to dance or get into position through.
                if (_debugSkipInput)
                {
                    return;
                }

                // A beat clip still playing from the last bar plays out (this
                // bar's first beat cuts it), unless the user has to move in
                // for this bar.
                danceBar = -1;
                if (executor.IsEmoting && card.positionMode == ActionPositionMode.MoveInFrontOfEnemy && move != null)
                {
                    executor.StopEmote();
                }

                // movesOnBeats (and the allies' dance bar): a clip on each of
                // this bar's beats, unless it's one note whose own move
                // already plays on it.
                var barNotes = BarNoteCount(index);
                if ((card.movesOnBeats || (card.alliesJoinFinale && index == card.allyDanceFromBar)) && barNotes > 0 && (barNotes > 1 || move == null))
                {
                    danceBar = index;
                    StartCoroutine(ActorDanceThroughBar(index));
                }

                if (card.positionMode != ActionPositionMode.MoveInFrontOfEnemy || move == null || targets.Count == 0)
                {
                    return;
                }

                pendingMoveTarget = TargetsOf(false, index)[0];
                pendingMoveSpec = move;
                pendingMoveIndex = index;
                if (!executor.IsBusy)
                {
                    MoveToPendingTarget();
                }
            }

            IEnumerator BringAlliesAfterDelay()
            {
                if (card.allyDanceDelayBeats > 0f)
                {
                    yield return new WaitForSeconds(card.allyDanceDelayBeats * SecondsPerBeatOfCurrentSequence());
                }

                if (alliesDancing)
                {
                    BringAlliesBackToDance(actor, () => alliesDancing);
                }
            }

            // The playing rhythm sequence's tempo; a card without one (not
            // a rhythm card) counts beats at the default 120 bpm.
            float SecondsPerBeatOfCurrentSequence()
            {
                var secondsPerBeat = skillCardInputHost.GetDriver<RhythmSequencePlayer>()?.CurrentRunner?.Definition.SecondsPerBeat ?? 0f;
                return secondsPerBeat > 0f ? secondsPerBeat : RhythmSequenceTiming.Default.SecondsPerBeat;
            }

            int BarNoteCount(int barIndex)
            {
                var sequence = skillCardInputHost.GetDriver<RhythmSequencePlayer>()?.CurrentRunner?.Definition;
                return sequence != null && barIndex < sequence.Bars.Count ? sequence.Bars[barIndex].notes.Length : 0;
            }

            // The user dances through a bar: one of its beat clips (random,
            // beatClip) starting on each note's beat by the rhythm clock,
            // whatever the input, each cutting the last. Animation only:
            // the bar's move still lands once it's judged. A beat is skipped
            // while the user is busy with something else (moving in, or an
            // earlier bar's move still swinging).
            IEnumerator ActorDanceThroughBar(int barIndex)
            {
                var runner = skillCardInputHost.GetDriver<RhythmSequencePlayer>()?.CurrentRunner;
                var sequence = runner?.Definition;
                if (sequence == null || barIndex >= sequence.Bars.Count)
                {
                    yield break;
                }

                var keyword = string.IsNullOrEmpty(card.beatClip) ? "atk" : card.beatClip;
                foreach (var note in sequence.Bars[barIndex].notes)
                {
                    var beat = sequence.LeadIn + note.time;
                    yield return new WaitUntil(() => danceBar != barIndex || runner.ElapsedTime >= beat);
                    if (danceBar != barIndex)
                    {
                        yield break;
                    }

                    if (executor.IsBusy && !executor.IsEmoting || queuedSteps.Count > 0)
                    {
                        continue;
                    }

                    executor.PlayDance(keyword);
                }
            }

            void MoveToPendingTarget()
            {
                if (pendingMoveTarget == null || _activeSession != session)
                {
                    return;
                }

                var target = pendingMoveTarget;
                pendingMoveTarget = null;
                executor.MoveInFrontOf(target, state, null, pendingMoveSpec, card.teleportBetweenSteps);
            }

            // A step's picks are decided once, so getting into position and
            // the swing agree; picks that died since are re-decided, so the
            // dead are never swung at while anyone picked is alive.
            IReadOnlyList<ICombatTarget> TargetsOf(bool isFinale, int index)
            {
                if (isFinale && card.finaleTargeting == FinaleTargeting.PicksStruckBySteps)
                {
                    return LivingOrAll(struck);
                }

                if (isFinale || index < 0)
                {
                    return StepTargets(card, actor, targets, isFinale, index);
                }

                if (!stepPicks.TryGetValue(index, out var picks) || AnyDefeated(picks))
                {
                    picks = StepTargets(card, actor, targets, false, index);
                    stepPicks[index] = picks;
                }

                return picks;
            }

            SkeletonAnimation UserSkeleton()
            {
                return executor.Participant.SceneRoot != null ? executor.Participant.SceneRoot.GetComponentInChildren<SkeletonAnimation>() : null;
            }

            void DropHeld()
            {
                held?.Clear();
                held = null;
            }

            void OnStepFinished()
            {
                DropHeld();
                executor.ReturnToIdle();
                if (PlayNextQueued())
                {
                    return;
                }

                executor.FaceFront();
                MoveToPendingTarget();
            }

            void OnCompleted(SkillPerformance performance)
            {
                session.StepPerformed -= OnStep;
                session.StepStarting -= OnStepStarting;
                pendingMoveTarget = null;
                _activeSession = null;
                _phaseActionState = PhaseActionState.SkillCardResolving;
                // The last beat clip plays out; the finale waits for it.
                danceBar = -1;
                if (performance.WasAborted)
                {
                    queuedSteps.Clear();
                }

                skillCardInputHost.RaiseInputPhaseEnded(performance);

                var refunded = performance.WasAborted && card.refundOnAbort && stepsLanded == 0;
                if (refunded)
                {
                    actor.RefundAp(card.costsX ? skillCardInputHost.XAp : card.apCost);
                }

                StartCoroutine(FinishLiveSkillCard(card, targets, performance, !refunded));
            }

            IEnumerator FinishLiveSkillCard(SkillCardDefinition finishedCard, IReadOnlyList<ICombatTarget> finishedTargets, SkillPerformance performance, bool notify)
            {
                yield return new WaitUntil(() => !executor.IsBusy && !finalePending && queuedSteps.Count == 0 && !IsParryReactionActive);
                // A cue still holding its pose (e.g. no move played after
                // it) idles now that the card is done.
                executor.ReleaseHeldPose();
                executor.FaceFront();
                DropHeld();
                StopLoopingVfx(performFx);
                performFx = null;
                if (liveCardState != null)
                {
                    liveCardState.AfterLiveSkillCard();
                }

                alliesDancing = false;
                Unsubscribe();
                if (spotlight != null)
                {
                    spotlight.Hit();
                }

                if (shadowScreen != null)
                {
                    shadowScreen.Hit();
                }

                if (notify)
                {
                    actor.NotifySkillCardResolved(battleQuery, finishedCard, finishedTargets, performance);
                    if (mirrorSteps != null)
                    {
                        yield return PlayMirrorReplay(finishedCard, actor, mirrorSteps);
                    }
                }

                yield return EndSkillCard(actor, executor, notify ? finishedCard.endDelay : 0f);
            }

            void Unsubscribe()
            {
                if (cues != null)
                {
                    cues.ClipCued -= OnClipCued;
                }

                session.StepPerformed -= OnStep;
                session.StepStarting -= OnStepStarting;
                executor.ActionFinished -= OnStepFinished;
            }
        }
    
        // Every pick, unless the card narrows it: a step per stepTargeting,
        // the finale per finaleTargeting (struck picks are tracked by the
        // caller).
        private static IReadOnlyList<ICombatTarget> StepTargets(SkillCardDefinition card, ICombatTarget actor, IReadOnlyList<ICombatTarget> targets, bool isFinale, int index)
        {
            if (targets.Count == 0)
            {
                return targets;
            }

            if (isFinale)
            {
                return card.finaleTargeting == FinaleTargeting.OneRandomPick ? new[] { RandomLivingPick(actor, targets) } : LivingOrAll(targets);
            }

            if (index < 0)
            {
                return targets;
            }

            switch (card.stepTargeting)
            {
                case StepTargeting.TakeTurns:
                    return new[] { TurnPick(targets, index) };
                case StepTargeting.RandomLivingPick:
                    return RandomLivingPicks(actor, targets, card.randomPicksPerStep);
                case StepTargeting.SecondStagePicks:
                    return LivingOrAll(SecondStagePicks(card, actor, targets));
                default:
                    return LivingOrAll(targets);
            }
        }

        // The picks from the second stage's pool (by side, as seen from the
        // user); every pick if none is.
        private static IReadOnlyList<ICombatTarget> SecondStagePicks(SkillCardDefinition card, ICombatTarget actor, IReadOnlyList<ICombatTarget> targets)
        {
            var pool = card.secondTargetMode.GetPool();
            var picks = new List<ICombatTarget>();
            foreach (var target in targets)
            {
                var inPool = pool switch
                {
                    TargetPool.Friendlies => target.Faction == actor.Faction,
                    TargetPool.Enemies => target.Faction != actor.Faction,
                    TargetPool.Self => target == actor,
                    _ => true
                };
                if (inPool)
                {
                    picks.Add(target);
                }
            }

            return picks.Count > 0 ? picks : targets;
        }

        // The pick whose turn it is, or the next living one after it; the
        // dead lose their turns.
        private static ICombatTarget TurnPick(IReadOnlyList<ICombatTarget> targets, int index)
        {
            for (var i = 0; i < targets.Count; i++)
            {
                var pick = targets[(index + i) % targets.Count];
                if (!pick.IsDefeated)
                {
                    return pick;
                }
            }

            return targets[index % targets.Count];
        }

        // The living picks; all of them when none is left alive.
        private static IReadOnlyList<ICombatTarget> LivingOrAll(IReadOnlyList<ICombatTarget> targets)
        {
            if (!AnyDefeated(targets))
            {
                return targets;
            }

            var living = new List<ICombatTarget>();
            foreach (var target in targets)
            {
                if (!target.IsDefeated)
                {
                    living.Add(target);
                }
            }

            return living.Count > 0 ? living : targets;
        }

        // count different picks, each a RandomLivingPick of those left.
        private static IReadOnlyList<ICombatTarget> RandomLivingPicks(ICombatTarget actor, IReadOnlyList<ICombatTarget> targets, int count)
        {
            var left = new List<ICombatTarget>(targets);
            var picks = new List<ICombatTarget>();
            while (picks.Count < Mathf.Max(1, count) && left.Count > 0)
            {
                var pick = RandomLivingPick(actor, left);
                if (pick.IsDefeated && picks.Count > 0)
                {
                    break;
                }

                picks.Add(pick);
                left.Remove(pick);
            }

            return picks;
        }

        private static bool AnyDefeated(IReadOnlyList<ICombatTarget> picks)
        {
            foreach (var pick in picks)
            {
                if (pick.IsDefeated)
                {
                    return true;
                }
            }

            return false;
        }

        // A living taunting opponent of actor's among them, if any (taunt
        // pulls random attacks too); else any living one; else any pick.
        private static ICombatTarget RandomLivingPick(ICombatTarget actor, IReadOnlyList<ICombatTarget> targets)
        {
            var living = new List<ICombatTarget>();
            foreach (var target in targets)
            {
                if (!target.IsDefeated)
                {
                    living.Add(target);
                }
            }

            var taunters = living.FindAll(target => target.IsTaunting && (actor == null || target.Faction != actor.Faction));
            if (taunters.Count > 0)
            {
                living = taunters;
            }

            var pool = living.Count > 0 ? (IReadOnlyList<ICombatTarget>)living : targets;
            return pool[Random.Range(0, pool.Count)];
        }

        // Spawns the finale spec's drop effect at each target, released so it
        // lands on the finale's hit event. leadIn is how long the finale must
        // wait to start when the drop is longer than its time-to-hit. Null
        // when it isn't a FinaleAttackAnimationSpec with one.
        private static List<PerfectAnnouncementDropEffect> DropPerfectAnnouncements(SkillCardDefinition card, CharacterState state, IReadOnlyList<ICombatTarget> targets, AttackExecutor executor, out float leadIn)
        {
            leadIn = 0f;
            // Unity's == null, not a pattern: an unassigned field is a fake
            // null that a pattern match lets through.
            var template = card.animationSpec is FinaleAttackAnimationSpec finale ? finale.PerfectAnnouncementDrop : null;
            if (template == null)
            {
                return null;
            }

            if (!template.TryGetComponent<PerfectAnnouncementDropEffect>(out var templateEffect))
            {
                Debug.LogWarning($"[{nameof(CombatSceneManager)}] {card.name}: perfect announcement drop has no {nameof(PerfectAnnouncementDropEffect)}.", template);
                return null;
            }

            if (!executor.TryGetSecondsToImpact(state, out var secondsToImpact))
            {
                Debug.LogWarning($"[{nameof(CombatSceneManager)}] {card.name}: finale clip has no hit event — announcement lands at its start.", card);
            }

            leadIn = Mathf.Max(0f, templateEffect.Duration - secondsToImpact);
            var releaseDelay = Mathf.Max(0f, secondsToImpact - templateEffect.Duration);
            var drops = new List<PerfectAnnouncementDropEffect>();
            foreach (var target in targets)
            {
                if (target is CombatParticipant participant && participant.SceneTransform != null)
                {
                    var drop = Instantiate(template).GetComponent<PerfectAnnouncementDropEffect>();
                    drop.Drop(CentreOf(participant), releaseDelay);
                    drops.Add(drop);
                }
            }

            return drops;
        }

        // Plays the finale spec's target effect on each target it lands on,
        // parented so it follows the target.
        // Shows the statuses effects will hand over (see ICarriesStatuses)
        // going from the user to the targets; onLanded applies them.
        private void LaunchStatusCarrier(GameObject prefab, CombatParticipant user, IReadOnlyList<ISkillEffect> effects, IReadOnlyList<ICombatTarget> targets, System.Action onLanded)
        {
            if (user.SceneRoot == null)
            {
                onLanded();
                return;
            }

            var kinds = new List<StatusEffectKind>();
            if (effects != null)
            {
                foreach (var effect in effects)
                {
                    if (effect is ICarriesStatuses carried)
                    {
                        carried.CollectCarriedStatuses(user, kinds);
                    }
                }
            }

            var icons = new List<Sprite>();
            foreach (var kind in kinds)
            {
                if (statusIcons != null && statusIcons.TryGet(kind, out var entry) && entry.icon != null)
                {
                    icons.Add(entry.icon);
                }
            }

            var bodies = new List<Bounds>();
            foreach (var target in targets)
            {
                if (target is CombatParticipant participant && participant.SceneRoot != null)
                {
                    bodies.Add(IdleBodyOf(participant));
                }
            }

            var skeleton = user.SceneRoot.GetComponentInChildren<SkeletonAnimation>();
            StatusCarrier.Launch(prefab, IdleBodyOf(user), bodies, icons, onLanded, skeleton);
        }

        private void PlayFinaleTargetEffect(AttackAnimationSpec move, IReadOnlyList<ICombatTarget> targets)
        {
            // Unity's == null, as in DropPerfectAnnouncements.
            var template = move is FinaleAttackAnimationSpec finale ? finale.TargetEffect : null;
            if (template == null)
            {
                return;
            }

            foreach (var target in targets)
            {
                if (target is CombatParticipant participant && participant.SceneRoot != null)
                {
                    PlayTargetVfx(template, participant);
                }
            }
        }

        // Spawns the card's spotlight over the targets, held until the caller
        // reports the hit. Null when the card has none.
        private static EncoreSpotlightEffect ShowSpotlight(SkillCardDefinition card, IReadOnlyList<ICombatTarget> targets)
        {
            // Unity's == null, as in DropPerfectAnnouncements.
            var template = card.spotlight;
            if (template == null)
            {
                return null;
            }

            if (!template.TryGetComponent<EncoreSpotlightEffect>(out _))
            {
                Debug.LogWarning($"[{nameof(CombatSceneManager)}] {card.name}: spotlight has no {nameof(EncoreSpotlightEffect)}.", template);
                return null;
            }

            var anchors = new List<Transform>();
            var aimOffsets = new List<Vector3>();
            foreach (var target in targets)
            {
                if (target is CombatParticipant participant && participant.SceneTransform != null)
                {
                    anchors.Add(participant.SceneTransform);
                    aimOffsets.Add(CentreOf(participant) - participant.SceneTransform.position);
                }
            }

            var spotlight = Instantiate(template).GetComponent<EncoreSpotlightEffect>();
            spotlight.Show(anchors, aimOffsets);
            return spotlight;
        }

        // Spawns the card's shadow screen around the performer, held until
        // the caller reports the hit. Null when the card has none.
        private static ShadowScreenEffect ShowShadowScreen(SkillCardDefinition card, CombatParticipant performer)
        {
            // Unity's == null, as in DropPerfectAnnouncements.
            var template = card.shadowScreen;
            if (template == null || performer.SceneRoot == null)
            {
                return null;
            }

            if (!template.TryGetComponent<ShadowScreenEffect>(out _))
            {
                Debug.LogWarning($"[{nameof(CombatSceneManager)}] {card.name}: shadow screen has no {nameof(ShadowScreenEffect)}.", template);
                return null;
            }

            var shadowScreen = Instantiate(template).GetComponent<ShadowScreenEffect>();
            shadowScreen.Show(performer.SceneRoot, BodyBoundsOf(performer));
            return shadowScreen;
        }

        // Height assumed for a participant without a Spine mesh.
        private const float FallbackBodyHeight = 2f;

        // Centre of the participant's Spine mesh, or its root if it has none.
        private static Vector3 CentreOf(CombatParticipant participant)
        {
            var bounds = BodyBoundsOf(participant);
            return new Vector3(bounds.center.x, bounds.center.y, participant.SceneTransform.position.z);
        }

        // Bounds of the participant's Spine mesh, or a body standing on its
        // root if it has none.
        private static Bounds BodyBoundsOf(CombatParticipant participant)
        {
            var skeleton = participant.SceneRoot.GetComponentInChildren<SkeletonRenderer>();
            if (skeleton != null && skeleton.TryGetComponent<MeshRenderer>(out var meshRenderer))
            {
                return meshRenderer.bounds;
            }

            var root = participant.SceneTransform.position;
            return new Bounds(root + Vector3.up * (FallbackBodyHeight * 0.5f), new Vector3(1f, FallbackBodyHeight, 0f));
        }
    }
}
