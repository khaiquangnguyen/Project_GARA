using System;
using System.Collections;
using System.Collections.Generic;
using GARA.Characters;
using MoreMountains.Feedbacks;
using MoreMountains.Tools;
using Spine.Unity;
using UnityEngine;
using UnityEngine.Serialization;

namespace GARA.Combat
{
    public class AttackExecutor : MonoBehaviour
    {
        [FormerlySerializedAs("_stateMachine")]
        [SerializeField]
        private CharacterStateMachine stateMachine;

        [Tooltip("Pause after reaching the target (MoveInFrontOfEnemy) before the attack state actually plays, so the swing doesn't fire the instant the dash-in finishes.")]
        [SerializeField]
        private float timeBetweenMoveAndAction = 0.2f;

        [Tooltip("Seconds the character fades out over once its death animation finishes; its GameObject is deactivated after.")]
        [Min(0f)]
        [SerializeField]
        private float deathFadeSeconds = 0.5f;

        // If the actor is already standing within this distance of where
        // MoveInFrontOfEnemy would send it, the whole move-forward step
        // (its curveY hop included, and the pause above) is skipped
        // entirely — there's nothing to dash for.
        private const float AlreadyAtDestinationDistance = 0.01f;

        private CombatParticipant _participant;

        // Turned away from its usual facing (see FaceTowards).
        private bool _mirrored;
        private IBattleQuery _battleQuery;
        private MoveForwardState _moveForwardState;
        private MoveBackwardState _moveBackwardState;
        private HitState _hitState;
        private ParryState _parryState;
        private ParryStaggeredState _parryStaggeredState;
        private JumpState _jumpState;
        private DeathState _deathState;
        private Vector3 _standardPosition;
        private Coroutine _knockBack;
        private Coroutine _stagger;
        // How far a knockback has the character from where it swings from.
        private float _knockBackOffset;

        // A knockback tumble lifts, rolls and squashes the skeleton only
        // (not the root, so the UI riding on it stays put). Built on the
        // first tumble: skeleton's parent > _rollSquash (at the feet: lifts,
        // and squashes against the ground) > _rollPivot (at the body's
        // center: rolls) > skeleton.
        private Coroutine _roll;
        private Transform _rollPivot;
        private MMSpringSquashAndStretch _rollSquash;
        private Transform _rollSkeleton;
        private Vector3 _rollSquashLocalPosition;

        private CharacterState _activeState;
        private Action _activeStateFinishedHandler;
        private bool _isBusy;

        private CharacterState _pendingAttackState;
        private IReadOnlyList<ICombatTarget> _pendingTargets;
        private Action _pendingOnImpact;
        private ParryWindow _pendingParryWindow;
        private Func<float> _pendingBeforeAttack;

        private readonly Dictionary<GameObject, IAttackHitFeedback> _hitFeedbacks = new();

        private Spine.TrackEntry _emote;

        // Whether the playing emote holds its last frame instead of idling.
        private bool _emoteHoldsPose;

        // An emote that ended holding its last frame; ReleaseHeldPose idles
        // it if nothing has played since.
        private Spine.TrackEntry _heldPose;

        public bool IsBusy => _isBusy;
        public CombatParticipant Participant => _participant;
        public Vector3 StandardPosition => _standardPosition;

        // Once dead, the death state is final: no hit/parry/jump reaction,
        // idle or reposition may replace it.
        private bool IsDead => _participant != null && _participant.IsDefeated;

        public event Action ActionFinished;

        public void Initialize(CombatParticipant participant, IBattleQuery battleQuery)
        {
            _participant = participant;
            _battleQuery = battleQuery;
            _moveForwardState = _participant.SceneRoot.GetComponentInChildren<MoveForwardState>(true);
            _moveBackwardState = _participant.SceneRoot.GetComponentInChildren<MoveBackwardState>(true);
            _hitState = _participant.SceneRoot.GetComponentInChildren<HitState>(true);
            _parryState = _participant.SceneRoot.GetComponentInChildren<ParryState>(true);
            _parryStaggeredState = _participant.SceneRoot.GetComponentInChildren<ParryStaggeredState>(true);
            _jumpState = _participant.SceneRoot.GetComponentInChildren<JumpState>(true);
            _deathState = _participant.SceneRoot.GetComponentInChildren<DeathState>(true);
            _standardPosition = _participant.SceneTransform.position;
            EnterDefaultState();
        }

        private void EnterDefaultState()
        {
            if (IsDead)
            {
                return;
            }

            var defaultState = _participant.ResolveLiveState(_participant.definition.defaultState);
            if (defaultState != null)
            {
                stateMachine.ChangeState(defaultState, new CharacterStateContext(_battleQuery, _participant));
            }
        }

        // Plays one swing (a basic attack, a combo finisher, or a special)
        // against an explicit target list. positionMode is absolute: it
        // first dashes to the first target (MoveInFrontOfEnemy) or back to
        // the standard spot (StayAtOriginalPosition). Does not move the actor
        // back — a Combat Phase "Action" (a special, or the whole chained
        // basic-attack sequence) may be made of several of these calls, so
        // the caller decides when the Action is actually over and calls
        // ReturnToStandardPosition then.
        // onImpact (optional) is threaded through to the primary attack
        // state's CharacterStateContext.OnImpact — never to the move-in/
        // move-out states, since those aren't the "action" itself. Null by
        // default so existing callers are unaffected.
        // spec (optional) plays instead of the state's own spec, this time
        // only. The move-in range comes from whichever spec will play.
        // beforeAttack (optional) runs right before the attack state plays,
        // after any move-in; it returns seconds to hold the attack back.
        // teleport (optional) snaps a MoveInFrontOfEnemy move-in into place
        // and swings at once, for steps too fast to walk between.
        // parryWindow (optional) is where the swing opens its parry.
        public void PlayAction(CharacterState assetSideState, IReadOnlyList<ICombatTarget> targets, ActionPositionMode positionMode, Action onImpact = null, AttackAnimationSpec spec = null, Func<float> beforeAttack = null, bool teleport = false, ParryWindow parryWindow = null)
        {
            var liveState = _participant.ResolveLiveState(assetSideState);
            if (liveState == null)
            {
                return; // misauthored prefab — missing component
            }

            StopKnockBack();
            if (spec != null && liveState is AttackSpecAnimationState attackState)
            {
                attackState.OverrideNextSpec(spec);
            }

            _isBusy = true;
            _pendingAttackState = liveState;
            _pendingTargets = targets;
            _pendingOnImpact = onImpact;
            _pendingParryWindow = parryWindow;
            _pendingBeforeAttack = beforeAttack;

            if (positionMode == ActionPositionMode.MoveInFrontOfEnemy
                && _moveForwardState != null
                && targets.Count > 0
                && targets[0] is CombatParticipant frontTarget)
            {
                var destination = CombatSpacing.PositionInFrontOfEnemy(_standardPosition, frontTarget, RangeOf(liveState));
                if (teleport)
                {
                    _participant.SceneTransform.position = destination;
                    BeginAttackState();
                    return;
                }

                MoveThenAttack(_moveForwardState, destination, targets);
            }
            else if (positionMode == ActionPositionMode.StayAtOriginalPosition && _moveBackwardState != null)
            {
                MoveThenAttack(_moveBackwardState, _standardPosition, targets);
            }
            else
            {
                BeginAttackState();
            }
        }

        private void MoveThenAttack(MoveState moveState, Vector3 destination, IReadOnlyList<ICombatTarget> targets)
        {
            if (Vector3.Distance(_participant.SceneTransform.position, destination) <= AlreadyAtDestinationDistance)
            {
                BeginAttackState();
                return;
            }

            moveState.SetDestination(destination);
            BeginState(moveState, targets, OnMoveForwardFinished);
        }

        // Seconds from an in-place PlayAction of assetSideState to its hit
        // event. False if the state has no hit event to time against.
        public bool TryGetSecondsToImpact(CharacterState assetSideState, out float seconds)
        {
            seconds = 0f;
            return _participant.ResolveLiveState(assetSideState) is AttackSpecAnimationState attackState
                   && attackState.TryGetSecondsToHit(out seconds);
        }

        public void ReturnToIdle()
        {
            EnterDefaultState();
        }

        // Mirrors the skeleton so its front points at target (clips are drawn
        // facing the front). Straight up or at itself: the usual facing.
        public void FaceTowards(ICombatTarget target)
        {
            var self = _participant.SceneTransform;
            var across = self != null && target is CombatParticipant { SceneTransform: { } to } ? to.position.x - self.position.x : 0f;
            SetMirrored(Mathf.Abs(across) > AlreadyAtDestinationDistance && Mathf.Sign(across) != FrontDirection());
        }

        public void FaceFront()
        {
            SetMirrored(false);
        }

        // 1 when its usual facing is right, -1 when left. Art is drawn facing
        // the side its own faction fights.
        private float FrontDirection()
        {
            var front = _participant.definition != null && _participant.definition.faction == FactionTag.Enemy ? -1f : 1f;
            var skeleton = GetComponentInChildren<SkeletonAnimation>();
            if (skeleton == null || skeleton.Skeleton == null)
            {
                return front;
            }

            front *= Mathf.Sign(skeleton.Skeleton.ScaleX) * Mathf.Sign(skeleton.transform.lossyScale.x);
            return _mirrored ? -front : front;
        }

        private void SetMirrored(bool mirrored)
        {
            if (_mirrored == mirrored)
            {
                return;
            }

            var skeleton = GetComponentInChildren<SkeletonAnimation>();
            if (skeleton == null || skeleton.Skeleton == null)
            {
                return;
            }

            _mirrored = mirrored;
            skeleton.Skeleton.ScaleX = -skeleton.Skeleton.ScaleX;
        }

        // Cuts the attack swinging now short: back to idle, and the action
        // finishes at once.
        public void InterruptAction()
        {
            if (!_isBusy || _activeState == null || _activeState != _pendingAttackState)
            {
                return;
            }

            _activeState.Finished -= _activeStateFinishedHandler;
            EnterDefaultState();
            OnAttackStateFinished();
        }

        // Dances once, outside any state, then idles: one of this
        // character's "dance" clips (dance-1, dance-2, ...) at random, or,
        // with none, any clip but death, hit, idle or parry as a stand-in. Busy
        // while it plays.
        public void PlayDance()
        {
            PlayDance(null);
        }

        // Like PlayDance, but picking among this character's clips whose
        // names contain clipKeyword (e.g. "atk") when it has any. Cuts any
        // dance already playing.
        public void PlayDance(string clipKeyword)
        {
            var skeleton = _participant.SceneRoot.GetComponentInChildren<SkeletonAnimation>();
            if (IsDead || skeleton == null || skeleton.Skeleton == null)
            {
                return;
            }

            var clips = new List<string>();
            var standIns = new List<string>();
            foreach (var animation in skeleton.Skeleton.Data.Animations)
            {
                var clip = animation.Name.ToLowerInvariant();
                if (clip.Contains(string.IsNullOrEmpty(clipKeyword) ? "dance" : clipKeyword.ToLowerInvariant()))
                {
                    clips.Add(animation.Name);
                }
                else if (!clip.Contains("death") && !clip.Contains("hit") && !clip.Contains("idle") && !clip.Contains("parry"))
                {
                    standIns.Add(animation.Name);
                }
            }

            if (clips.Count == 0)
            {
                clips = standIns;
            }

            if (clips.Count == 0)
            {
                return;
            }

            StartEmote(skeleton, clips[UnityEngine.Random.Range(0, clips.Count)]);
        }

        // Plays one named clip the way PlayDance does (busy while it plays,
        // idle after, cut by the next). No-op if there's no such clip.
        // holdPose: stays on the clip's last frame after it instead of
        // idling, until ReleaseHeldPose (or anything else plays).
        public void PlayEmote(string clip, bool holdPose = false)
        {
            var skeleton = _participant.SceneRoot.GetComponentInChildren<SkeletonAnimation>();
            if (IsDead || skeleton == null || skeleton.Skeleton == null || string.IsNullOrEmpty(clip) || skeleton.Skeleton.Data.FindAnimation(clip) == null)
            {
                return;
            }

            StartEmote(skeleton, clip, holdPose);
        }

        private void StartEmote(SkeletonAnimation skeleton, string clip, bool holdPose = false)
        {
            if (_emote != null)
            {
                _emote.Complete -= OnEmoteComplete;
                _emote = null;
            }

            _isBusy = true;
            _emoteHoldsPose = holdPose;
            _heldPose = null;
            _emote = skeleton.AnimationState.SetAnimation(0, clip, false);
            _emote.Complete += OnEmoteComplete;
        }

        // True while a PlayDance clip is playing.
        public bool IsEmoting => _emote != null;

        // Cuts a PlayDance short and idles; no-op when none is playing.
        public void StopEmote()
        {
            if (_emote == null)
            {
                return;
            }

            _emoteHoldsPose = false;
            OnEmoteComplete(_emote);
        }

        private void OnEmoteComplete(Spine.TrackEntry entry)
        {
            entry.Complete -= OnEmoteComplete;
            _emote = null;
            _isBusy = false;
            if (_emoteHoldsPose)
            {
                _emoteHoldsPose = false;
                _heldPose = entry;
                return;
            }

            ReturnToIdle();
        }

        // Loops a named clip as a held pose: not busy, so the next emote or
        // action cuts it, and ReleaseHeldPose idles it if nothing has.
        // No-op if there's no such clip.
        public void PlayHeldLoop(string clip)
        {
            var skeleton = _participant.SceneRoot.GetComponentInChildren<SkeletonAnimation>();
            if (IsDead || skeleton == null || skeleton.Skeleton == null || string.IsNullOrEmpty(clip) || skeleton.Skeleton.Data.FindAnimation(clip) == null)
            {
                return;
            }

            if (_emote != null)
            {
                _emote.Complete -= OnEmoteComplete;
                _emote = null;
                _isBusy = false;
            }

            _emoteHoldsPose = false;
            _heldPose = skeleton.AnimationState.SetAnimation(0, clip, true);
        }

        // The clip a PlayHeldLoop (or held emote) still holds on track 0, or
        // null once something else has played.
        public string HeldClip
        {
            get
            {
                var skeleton = _participant != null ? _participant.SceneRoot.GetComponentInChildren<SkeletonAnimation>() : null;
                return _heldPose != null && skeleton != null && skeleton.AnimationState.GetTrack(0) == _heldPose
                    ? _heldPose.Animation.Name
                    : null;
            }
        }

        // Idles a pose a holdPose emote left, unless something else has
        // played since.
        public void ReleaseHeldPose()
        {
            if (_heldPose == null)
            {
                return;
            }

            var held = _heldPose;
            _heldPose = null;
            var skeleton = _participant.SceneRoot.GetComponentInChildren<SkeletonAnimation>();
            if (!IsDead && skeleton != null && skeleton.AnimationState.GetTrack(0) == held)
            {
                ReturnToIdle();
            }
        }

        // Plays a hit-feedback prefab on this character, spawning it under
        // SceneRoot the first time and reusing that instance after.
        public void PlayHitFeedback(GameObject prefab)
        {
            if (prefab == null)
            {
                return;
            }

            if (!_hitFeedbacks.TryGetValue(prefab, out var feedback))
            {
                feedback = Instantiate(prefab, _participant.SceneTransform).GetComponent<IAttackHitFeedback>();
                if (feedback == null)
                {
                    Debug.LogWarning($"[{nameof(AttackExecutor)}] {prefab.name} has no {nameof(IAttackHitFeedback)} at its root.", prefab);
                }

                _hitFeedbacks[prefab] = feedback;
            }

            feedback?.Play();
        }

        private static float RangeOf(CharacterState liveState)
        {
            if (liveState is AttackSpecAnimationState { NextSpec: { } spec })
            {
                return spec.Range;
            }

            Debug.LogWarning($"[{nameof(AttackExecutor)}] {liveState} has no {nameof(AttackAnimationSpec)} — moving in at range 0.", liveState);
            return 0f;
        }

        // Dashes up to target at assetSideState's attack range, or spec's
        // when given (as MoveInFrontOfEnemy does before a swing), idles
        // there, then calls onArrived. Calls straight back if there's nothing to dash for.
        public void MoveInFrontOf(ICombatTarget target, CharacterState assetSideState, Action onArrived, AttackAnimationSpec spec = null, bool teleport = false)
        {
            if (_moveForwardState == null || !(target is CombatParticipant enemy))
            {
                onArrived?.Invoke();
                return;
            }

            StopKnockBack();
            var range = spec != null ? spec.Range : RangeOf(_participant.ResolveLiveState(assetSideState));
            var destination = CombatSpacing.PositionInFrontOfEnemy(_standardPosition, enemy, range);
            if (teleport)
            {
                _participant.SceneTransform.position = destination;
            }

            if (Vector3.Distance(_participant.SceneTransform.position, destination) <= AlreadyAtDestinationDistance)
            {
                onArrived?.Invoke();
                return;
            }

            _isBusy = true;
            _moveForwardState.SetDestination(destination);
            BeginState(_moveForwardState, Array.Empty<ICombatTarget>(), () =>
            {
                OnRepositionFinished();
                onArrived?.Invoke();
            });
        }

        // Briefly plays this character's HitState reaction, then falls
        // back to Idle — called whenever this character actually takes
        // damage (see CombatParticipant.ApplyDamage). Skipped if the
        // character is already busy doing something of its own (e.g. it's
        // the actor currently mid-swing) so a hit reaction never interrupts
        // that character's own action.
        public void PlayHitReaction()
        {
            if (_hitState == null || _isBusy || IsDead)
            {
                return;
            }

            BeginState(_hitState, Array.Empty<ICombatTarget>(), OnHitReactionFinished);
        }

        private void OnHitReactionFinished()
        {
            ReturnToIdle();
        }

        // Played by each defender that parries an attack (and by a Cut).
        public void PlayParry()
        {
            if (_parryState == null || _isBusy || IsDead)
            {
                return;
            }

            BeginState(_parryState, Array.Empty<ICombatTarget>(), OnParryFinished);
        }

        private void OnParryFinished()
        {
            ReturnToIdle();
        }

        // Cancels the attack this character is making (its parried swing):
        // knocked back away (sign of the X direction) per spec — up into
        // the air, rolling, down with a squash and one bounce — staggered
        // for the spec's seconds, then walks back to its standard spot. A
        // cut swing's action finishes once it's there; busy throughout.
        public void PlayParryStagger(float away, ParrySpec spec)
        {
            if (IsDead)
            {
                return;
            }

            // A swing (or the move-in to one) still owes its ActionFinished.
            var wasSwinging = _isBusy && _pendingAttackState != null;
            if (_emote != null)
            {
                _emote.Complete -= OnEmoteComplete;
                _emote = null;
            }

            if (_activeState != null)
            {
                _activeState.Finished -= _activeStateFinishedHandler;
            }

            ClearPendingAttack();
            _isBusy = true;
            // The hit reaction plays once and holds its last frame through
            // the whole knockback; the stagger pose takes over on landing.
            if (_hitState != null)
            {
                BeginState(_hitState, Array.Empty<ICombatTarget>(), OnStaggerAnimationFinished);
                if (_activeState == _hitState)
                {
                    _hitState.HoldAtClipTime(spec.HitHoldClipSeconds);
                }
            }
            else
            {
                BeginStaggerPose();
            }

            var direction = Mathf.Sign(away);
            // The tumble drives the backward slide itself, so it can hold in
            // place on landing; without a rig, the slide runs on its own.
            if (!Tumble(direction, spec))
            {
                KnockBack(direction * spec.KnockbackDistance, spec.KnockbackFlightSeconds, spec.KnockbackEase, 0f, false);
            }
            if (_stagger != null)
            {
                StopCoroutine(_stagger);
            }

            _stagger = StartCoroutine(StaggerThenReturn(spec.KnockbackFlightSeconds, spec.StaggerSeconds, wasSwinging));
        }

        private void BeginStaggerPose()
        {
            if (_parryStaggeredState != null)
            {
                BeginState(_parryStaggeredState, Array.Empty<ICombatTarget>(), OnStaggerAnimationFinished);
            }
            else if (_activeState != _hitState)
            {
                EnterDefaultState();
            }
        }

        // The stagger is held by time, not by its clip.
        private static void OnStaggerAnimationFinished()
        {
        }

        private IEnumerator StaggerThenReturn(float flightSeconds, float staggerSeconds, bool raiseActionFinished)
        {
            yield return new WaitForSeconds(flightSeconds);
            // Landed (bounce included): the hit reaction gives way to the
            // stagger pose, unless something else took over meanwhile.
            if (!IsDead && _activeState == _hitState && _hitState != null)
            {
                BeginStaggerPose();
            }

            yield return new WaitForSeconds(staggerSeconds);
            _stagger = null;
            if (IsDead || _moveBackwardState == null
                || Vector3.Distance(_participant.SceneTransform.position, _standardPosition) <= AlreadyAtDestinationDistance)
            {
                if (!IsDead)
                {
                    _participant.SceneTransform.position = _standardPosition;
                }

                FinishStagger(raiseActionFinished);
                yield break;
            }

            _moveBackwardState.SetDestination(_standardPosition);
            BeginState(_moveBackwardState, Array.Empty<ICombatTarget>(), () => FinishStagger(raiseActionFinished));
        }

        private void FinishStagger(bool raiseActionFinished)
        {
            _isBusy = false;
            ReturnToIdle();
            if (raiseActionFinished)
            {
                ActionFinished?.Invoke();
            }
        }

        // Played on every Jump press, hit or miss.
        public void PlayJump(JumpSpec spec)
        {
            if (_jumpState == null || _isBusy || IsDead)
            {
                return;
            }

            _jumpState.SetSpec(spec);
            BeginState(_jumpState, Array.Empty<ICombatTarget>(), OnJumpFinished);
        }

        private void OnJumpFinished()
        {
            ReturnToIdle();
        }

        // Plays this character's death animation, then — once it's
        // actually done playing — fades the character out over
        // deathFadeSeconds and deactivates its GameObject. Combat drops the
        // defeated from targeting, turn order and displays at once (see
        // CombatSceneManager.OnParticipantDefeated); only the body stays
        // for this. Called once (see
        // CombatParticipant.ApplyDamage) the killing blow lands; takes
        // priority over a hit reaction, and isn't gated by _isBusy — dying
        // always overrides whatever the character was doing.
        public void PlayDeathReaction()
        {
            if (_deathState == null || _activeState == _deathState)
            {
                return;
            }

            StopRoll();
            var wasBusy = _isBusy;
            BeginState(_deathState, Array.Empty<ICombatTarget>(), OnDeathAnimationFinished);

            // Whatever it was doing ends here: anyone waiting on that action
            // (or on this character being free) moves on.
            if (wasBusy)
            {
                _isBusy = false;
                ClearPendingAttack();
                ActionFinished?.Invoke();
            }
        }

        private void OnDeathAnimationFinished()
        {
            StartCoroutine(FadeOutAndDisappear());
        }

        // The Spine body and any sprites on the character fade together.
        private IEnumerator FadeOutAndDisappear()
        {
            var skeleton = GetComponentInChildren<SkeletonAnimation>();
            var sprites = GetComponentsInChildren<SpriteRenderer>();
            var skeletonAlpha = skeleton != null && skeleton.Skeleton != null ? skeleton.Skeleton.GetColor().a : 0f;
            var spriteAlphas = Array.ConvertAll(sprites, sprite => sprite.color.a);
            for (var elapsed = 0f; elapsed < deathFadeSeconds; elapsed += Time.deltaTime)
            {
                SetFade(1f - elapsed / deathFadeSeconds);
                yield return null;
            }

            SetFade(0f);
            gameObject.SetActive(false);

            void SetFade(float fade)
            {
                if (skeleton != null && skeleton.Skeleton != null)
                {
                    var color = skeleton.Skeleton.GetColor();
                    skeleton.Skeleton.SetColor(color.r, color.g, color.b, skeletonAlpha * fade);
                }

                for (var i = 0; i < sprites.Length; i++)
                {
                    if (sprites[i] != null)
                    {
                        var color = sprites[i].color;
                        color.a = spriteAlphas[i] * fade;
                        sprites[i].color = color;
                    }
                }
            }
        }

        // Dashes back to the actor's standard combat position — call once
        // a whole Action (a special, or the entire chained basic-attack
        // sequence including its finisher) is done.
        public void ReturnToStandardPosition()
        {
            if (IsDead)
            {
                return;
            }

            // Already there (e.g. walked back after a parry): no hop in place.
            if (_moveBackwardState == null
                || Vector3.Distance(_participant.SceneTransform.position, _standardPosition) <= AlreadyAtDestinationDistance)
            {
                _isBusy = false;
                ReturnToIdle();
                return;
            }

            _isBusy = true;
            _moveBackwardState.SetDestination(_standardPosition);
            BeginState(_moveBackwardState, Array.Empty<ICombatTarget>(), OnRepositionFinished);
        }

        private void OnRepositionFinished()
        {
            _isBusy = false;
            ReturnToIdle();
        }

        // Steps back to a retreat spot while an action this character isn't
        // targeted by plays out (see CombatSceneManager.Retreat), then idles
        // there. Busy for the duration of the move.
        public void RetreatTo(Vector3 destination)
        {
            MoveTo(_moveBackwardState, destination);
        }

        // Dashes to destination with the move-in (the same move it makes up
        // to a foe before a swing), then idles there. Busy until it arrives.
        public void DashTo(Vector3 destination)
        {
            if (Vector3.Distance(_participant.SceneTransform.position, destination) <= AlreadyAtDestinationDistance)
            {
                return;
            }

            MoveTo(_moveForwardState, destination);
        }

        private static readonly MMTweenType RecoverEase = new(MMTween.MMTweenCurve.EaseInOutQuadratic);

        // Pushes the character distance along X (signed) from the spot it
        // swings from, eased by ease, then (if recover) slides it back there
        // over recoverDuration. Runs on top of the current state; a move or
        // jump taking over ends it.
        public void KnockBack(float distance, float duration, MMTweenType ease, float recoverDuration, bool recover = true)
        {
            if (IsDead || Mathf.Approximately(distance, 0f))
            {
                return;
            }

            if (_knockBack != null)
            {
                StopCoroutine(_knockBack);
            }

            _knockBack = StartCoroutine(KnockBackRoutine(distance, duration, ease, recoverDuration, recover));
        }

        // A new swing or move-in re-anchors from where the character is now.
        private void StopKnockBack()
        {
            if (_knockBack != null)
            {
                StopCoroutine(_knockBack);
                _knockBack = null;
            }

            _knockBackOffset = 0f;
            StopRoll();
        }

        private void ShiftKnockBackTo(float offset)
        {
            _participant.SceneTransform.position += new Vector3(offset - _knockBackOffset, 0f, 0f);
            _knockBackOffset = offset;
        }

        private IEnumerator KnockBackRoutine(float distance, float duration, MMTweenType ease, float recoverDuration, bool recover)
        {
            // A knock mid-recovery pushes from where it is, still to distance.
            var from = _knockBackOffset;
            yield return SlideKnockBack(from, distance, duration, ease);
            if (recover && !IsKnockBackOverridden)
            {
                yield return SlideKnockBack(distance, 0f, recoverDuration, RecoverEase);
            }

            _knockBack = null;
            _knockBackOffset = 0f;
        }

        private bool IsKnockBackOverridden => _activeState is MoveState || _activeState == _jumpState || IsDead;

        private IEnumerator SlideKnockBack(float from, float to, float duration, MMTweenType ease)
        {
            var elapsed = 0f;
            while (true)
            {
                if (IsKnockBackOverridden)
                {
                    yield break;
                }

                elapsed += Time.deltaTime;
                var t = duration <= 0f ? 1f : Mathf.Clamp01(elapsed / duration);
                ShiftKnockBackTo(Mathf.LerpUnclamped(from, to, ease.Evaluate(t)));
                if (t >= 1f)
                {
                    yield break;
                }

                yield return null;
            }
        }

        // The whole parry knockback: knocked up and rolled backward
        // (direction = sign of the slide along X), stretched tall through
        // the fall, stuck in place squashing against the ground, sprung back
        // up into one smaller bounce, then a last squash and recovery, all
        // while sliding back. A move or jump taking over (or death) snaps it
        // all back. False when there's no rig to tumble.
        private bool Tumble(float direction, ParrySpec spec)
        {
            StopRoll();
            if (IsDead || !EnsureRollRig())
            {
                return false;
            }

            // This drives the slide now; an earlier knockback stops here and
            // this one pushes on from where it left off.
            if (_knockBack != null)
            {
                StopCoroutine(_knockBack);
                _knockBack = null;
            }

            // Re-centers the rig on the body as posed now.
            var meshRenderer = _rollSkeleton.GetComponent<MeshRenderer>();
            var skeletonPosition = _rollSkeleton.position;
            var bounds = meshRenderer != null ? meshRenderer.bounds : new Bounds(skeletonPosition, Vector3.zero);
            var squash = _rollSquash.transform;
            squash.position = new Vector3(bounds.center.x, bounds.min.y, squash.position.z);
            _rollPivot.position = new Vector3(bounds.center.x, bounds.center.y, _rollPivot.position.z);
            _rollSkeleton.position = skeletonPosition;
            _rollSquashLocalPosition = squash.localPosition;
            _rollSquash.FloatSpring.Damping = spec.KnockbackSquashDamping;
            _rollSquash.FloatSpring.Frequency = spec.KnockbackSquashFrequency;

            _roll = StartCoroutine(TumbleRoutine(direction, spec));
            return true;
        }

        private IEnumerator TumbleRoutine(float direction, ParrySpec spec)
        {
            // Head away from the parrier: clockwise when sliding to +X.
            var rollDegrees = -direction * 360f * spec.KnockbackRollCount;
            var apex = spec.KnockbackApexFraction;
            var duration = spec.KnockbackDurationSeconds;

            // The backward slide runs over the main arc and the bounce, eased
            // by the spec; the first landing's ground contact stays in place.
            var slides = !Mathf.Approximately(spec.KnockbackDistance, 0f);
            var slideFrom = _knockBackOffset;
            var slideTo = direction * spec.KnockbackDistance;
            var slideSeconds = spec.KnockbackFlightSeconds - spec.KnockbackLandContactSeconds;
            var slideElapsed = 0f;

            void Slide(float seconds)
            {
                if (!slides)
                {
                    return;
                }

                slideElapsed += seconds;
                var s = slideSeconds <= 0f ? 1f : Mathf.Clamp01(slideElapsed / slideSeconds);
                ShiftKnockBackTo(Mathf.LerpUnclamped(slideFrom, slideTo, spec.KnockbackEase.Evaluate(s)));
            }

            // Floaty knock-up, then a heavy, fast fall.
            var elapsed = 0f;
            while (true)
            {
                if (IsKnockBackOverridden)
                {
                    break;
                }

                elapsed += Time.deltaTime;
                Slide(Time.deltaTime);
                var t = Mathf.Clamp01(elapsed / duration);
                if (t >= 1f)
                {
                    break;
                }

                LiftRig(spec.KnockbackHeight * ArcHeight(t, apex, spec.KnockbackRiseEase, spec.KnockbackFallEase));
                PoseRoll(rollDegrees * spec.KnockbackRollEase.Evaluate(t));
                var fall = t <= apex ? 0f : (t - apex) / (1f - apex);
                ScaleRig(Mathf.LerpUnclamped(1f, spec.KnockbackFallStretch, spec.KnockbackFallStretchEase.Evaluate(fall)));
                yield return null;
            }

            // Ground contact: grounded and upright, compressing into the
            // deepest squash before the spring pops it back up, stuck in
            // place: the slide picks up again with the bounce.
            if (!IsKnockBackOverridden)
            {
                LiftRig(0f);
                _rollPivot.localRotation = Quaternion.identity;
                elapsed = 0f;
                while (spec.KnockbackLandContactSeconds > 0f)
                {
                    yield return null;
                    if (IsKnockBackOverridden)
                    {
                        break;
                    }

                    elapsed += Time.deltaTime;
                    var t = Mathf.Clamp01(elapsed / spec.KnockbackLandContactSeconds);
                    ScaleRig(Mathf.LerpUnclamped(spec.KnockbackFallStretch, spec.KnockbackLandSquash, spec.KnockbackLandContactEase.Evaluate(t)));
                    if (t >= 1f)
                    {
                        break;
                    }
                }
            }

            if (!IsKnockBackOverridden)
            {
                LandRig(spec.KnockbackLandSquash);
            }

            if (!IsKnockBackOverridden && spec.KnockbackBounceHeight > 0f)
            {
                elapsed = 0f;
                while (true)
                {
                    yield return null;
                    if (IsKnockBackOverridden)
                    {
                        break;
                    }

                    elapsed += Time.deltaTime;
                    Slide(Time.deltaTime);
                    var t = Mathf.Clamp01(elapsed / spec.KnockbackBounceSeconds);
                    if (t >= 1f)
                    {
                        break;
                    }

                    // The landing squash springs back on its own meanwhile.
                    LiftRig(spec.KnockbackBounceHeight * ArcHeight(t, 0.5f, spec.KnockbackBounceRiseEase, spec.KnockbackBounceFallEase));
                }

                if (!IsKnockBackOverridden)
                {
                    LandRig(spec.KnockbackBounceLandSquash);
                }
            }

            if (IsKnockBackOverridden)
            {
                _roll = null;
                StopRoll();
            }
            else
            {
                if (slides)
                {
                    ShiftKnockBackTo(slideTo);
                }

                _roll = null;
            }

            // Like a knockback with no recovery: it stays where it slid to.
            _knockBackOffset = 0f;
        }

        // 0 → 1 → 0 over t: the rise ease up to apex, the fall ease after.
        private static float ArcHeight(float t, float apex, MMTweenType rise, MMTweenType fall)
        {
            if (t <= apex)
            {
                return rise.Evaluate(t / apex);
            }

            return 1f - fall.Evaluate((t - apex) / (1f - apex));
        }

        private void LiftRig(float height)
        {
            var squash = _rollSquash.transform;
            squash.position = squash.parent.TransformPoint(_rollSquashLocalPosition) + Vector3.up * height;
        }

        // Same shape MMSpringSquashAndStretch (X to Y) gives a value.
        private void ScaleRig(float width)
        {
            _rollSquash.transform.localScale = new Vector3(width, 1f / Mathf.Sqrt(width), 1f);
        }

        // Back on the ground upright, flattened to squash, and handed to
        // the spring to recover.
        private void LandRig(float squash)
        {
            LiftRig(0f);
            _rollPivot.localRotation = Quaternion.identity;
            _rollSquash.MoveToInstant(squash);
            _rollSquash.MoveTo(1f);
        }

        private bool EnsureRollRig()
        {
            if (_rollSquash != null)
            {
                return true;
            }

            var skeleton = _participant.SceneRoot.GetComponentInChildren<SkeletonAnimation>();
            if (skeleton == null)
            {
                return false;
            }

            _rollSkeleton = skeleton.transform;
            var parent = _rollSkeleton.parent;
            var siblingIndex = _rollSkeleton.GetSiblingIndex();

            // Built inactive so the spring's Awake sees its Target.
            var squashObject = new GameObject("KnockbackSquashAndStretch");
            squashObject.SetActive(false);
            squashObject.transform.SetParent(parent, false);
            squashObject.transform.SetSiblingIndex(siblingIndex);
            _rollSquash = squashObject.AddComponent<MMSpringSquashAndStretch>();
            _rollSquash.Target = squashObject.transform;
            _rollSquash.Axis = MMSpringSquashAndStretch.PossibleAxis.XtoY;

            _rollPivot = new GameObject("KnockbackRollPivot").transform;
            _rollPivot.SetParent(squashObject.transform, false);
            _rollSkeleton.SetParent(_rollPivot, true);
            squashObject.SetActive(true);
            _rollSquashLocalPosition = squashObject.transform.localPosition;
            return true;
        }

        // World-space, so a mirrored (flipped) parent rolls the same way.
        private void PoseRoll(float degrees)
        {
            var parentRotation = _rollPivot.parent.rotation;
            _rollPivot.rotation = Quaternion.AngleAxis(degrees, Vector3.forward) * parentRotation;
        }

        // Cuts the tumble short: grounded, upright, full size.
        private void StopRoll()
        {
            if (_roll != null)
            {
                StopCoroutine(_roll);
                _roll = null;
            }

            if (_rollSquash != null)
            {
                _rollSquash.transform.localPosition = _rollSquashLocalPosition;
                _rollPivot.localRotation = Quaternion.identity;
                _rollSquash.MoveToInstant(1f);
                _rollSquash.Finish();
                _rollSquash.enabled = false;
                _rollSquash.transform.localScale = Vector3.one;
            }
        }

        // Walks back from a retreat spot to the standard combat position.
        public void ReturnFromRetreat()
        {
            MoveTo(_moveForwardState, _standardPosition);
        }

        // Safety rail: puts the character straight back at its standard
        // combat position, cutting short any move in progress.
        // Moves the spot this character returns to (e.g. a mirror figure that has
        // jumped out of its mirror).
        public void SetStandardPosition(Vector3 position)
        {
            _standardPosition = position;
        }

        public void SnapToStandardPosition()
        {
            StopRoll();
            _isBusy = false;
            _participant.SceneTransform.position = _standardPosition;
            ReturnToIdle();
        }

        private void MoveTo(MoveState moveState, Vector3 destination)
        {
            if (IsDead)
            {
                return;
            }

            if (moveState == null)
            {
                _participant.SceneTransform.position = destination;
                ReturnToIdle();
                return;
            }

            _isBusy = true;
            moveState.SetDestination(destination);
            BeginState(moveState, Array.Empty<ICombatTarget>(), OnRepositionFinished);
        }

        private void OnMoveForwardFinished()
        {
            StartCoroutine(BeginAttackStateAfterDelay());
        }

        private IEnumerator BeginAttackStateAfterDelay()
        {
            yield return new WaitForSeconds(timeBetweenMoveAndAction);
            BeginAttackState();
        }

        // A hit too close to the swing's start for its parry announcement
        // holds the swing back by what's missing.
        private void BeginAttackState()
        {
            if (_pendingParryWindow != null && _pendingAttackState is AttackSpecAnimationState attackState && attackState.TryGetSecondsToHit(out var secondsToHit))
            {
                var hold = _pendingParryWindow.HoldSeconds(secondsToHit);
                if (hold > 0f)
                {
                    _pendingParryWindow.Announce();
                    StartCoroutine(BeginSwingAfter(hold));
                    return;
                }
            }

            BeginSwing();
        }

        private IEnumerator BeginSwingAfter(float seconds)
        {
            yield return new WaitForSeconds(seconds);
            BeginSwing();
        }

        private void BeginSwing()
        {
            var holdBack = _pendingBeforeAttack?.Invoke() ?? 0f;
            _pendingBeforeAttack = null;
            if (holdBack > 0f)
            {
                StartCoroutine(PlayPendingAttackStateAfter(holdBack));
                return;
            }

            PlayPendingAttackState();
        }

        private IEnumerator PlayPendingAttackStateAfter(float seconds)
        {
            yield return new WaitForSeconds(seconds);
            PlayPendingAttackState();
        }

        private void PlayPendingAttackState()
        {
            // Cancelled (e.g. parried) while it waited.
            if (_pendingAttackState == null)
            {
                return;
            }

            BeginState(_pendingAttackState, _pendingTargets, OnAttackStateFinished, _pendingOnImpact, _pendingParryWindow);
        }

        private void OnAttackStateFinished()
        {
            _isBusy = false;
            ClearPendingAttack();
            ActionFinished?.Invoke();
        }

        private void ClearPendingAttack()
        {
            _pendingAttackState = null;
            _pendingTargets = null;
            _pendingOnImpact = null;
            _pendingParryWindow = null;
            _pendingBeforeAttack = null;
        }

        private void BeginState(CharacterState state, IReadOnlyList<ICombatTarget> targets, Action onFinished, Action onImpact = null, ParryWindow parryWindow = null)
        {
            // Dead: nothing replaces the death clip. A move or swing still
            // queued from before (e.g. an attack after its move-in) counts
            // as finished at once, so whatever waits on it moves on.
            if (IsDead && state != _deathState)
            {
                onFinished?.Invoke();
                return;
            }

            if (_activeState != null)
            {
                _activeState.Finished -= _activeStateFinishedHandler;
            }

            _activeState = state;
            _activeStateFinishedHandler = onFinished;
            _activeState.Finished += _activeStateFinishedHandler;

            stateMachine.ChangeState(_activeState, new CharacterStateContext(_battleQuery, _participant, targets, onImpact, parryWindow));
        }
    }
}
