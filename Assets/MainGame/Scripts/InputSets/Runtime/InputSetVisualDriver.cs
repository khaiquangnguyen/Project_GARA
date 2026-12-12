using System;
using System.Collections;
using System.Collections.Generic;
using GARA.Input;
using MoreMountains.Feedbacks;
using MoreMountains.Tools;
using NaughtyAttributes;
using UnityEngine;

namespace GARA.InputSets
{
    /// <summary>
    /// Drives the on-screen presentation of an <see cref="InputSetCollectionRunner"/>: only the
    /// current set is ever shown, as a row of tokens spread evenly around the row anchor. It marks
    /// the next token to press, tints accepted ones, resets the row on a retry, and hands the row
    /// off to its exit feedbacks once the set finishes. Also shows the set and set collection timers, and
    /// plays an optional <see cref="MMF_Player"/> at each key moment. Purely visual — all judging
    /// stays in <see cref="InputSetCollectionRunner"/>; this only reads it. Lives in the scene, not
    /// on a character: whoever owns the scene's visuals calls <see cref="Show"/> and
    /// <see cref="Hide"/> as set collections start and end.
    /// </summary>
    public class InputSetVisualDriver : MonoBehaviour
    {
        [SerializeField]
        [Expandable]
        private InputSetVisualSpec spec;

        [Tooltip("Pool of InputSetTokenView objects (its GameObjectToPool is the token prefab). Tokens return to it by disabling themselves at the end of their exit feedback.")]
        [SerializeField]
        private MMSimpleObjectPooler tokenPool;

        [Tooltip("Center of the current set's row; tokens are spread evenly along its right axis.")]
        [SerializeField]
        private Transform rowAnchor;

        [Tooltip("Optional. Shown only while a set collection is being presented.")]
        [SerializeField]
        private GameObject background;

        [Tooltip("Optional. Time left in the current set; hidden when the set has no time limit.")]
        [SerializeField]
        private InputSetTimerView setTimer;

        [Tooltip("Optional. Time left in the whole set collection; hidden when the set collection has no time limit.")]
        [SerializeField]
        private InputSetTimerView setCollectionTimer;

        [Tooltip("A finished set's tokens vanish at once, skipping their exit feedbacks, so the next set just replaces it.")]
        [SerializeField]
        private bool instantSetExit = true;

        [Tooltip("Seconds the last set stays on screen, fully accepted, before the bar leaves. A set before it stays until the next set replaces it.")]
        [SerializeField]
        [Min(0)]
        private float finishedSetHold = 0.3f;

        [Header("Miss Shake")]
        [Tooltip("Shaken on a wrong input, for the runner's miss pause. Empty = this object.")]
        [SerializeField]
        private Transform missShakeTarget;

        [Tooltip("Peak side-to-side offset, in world units.")]
        [SerializeField]
        [Min(0)]
        private float missShakeStrength = 0.3f;

        [Tooltip("Peak tilt in degrees, around the row anchor.")]
        [SerializeField]
        [Min(0)]
        private float missShakeRotation = 1f;

        [Tooltip("Swings per second.")]
        [SerializeField]
        [Min(0)]
        private float missShakeFrequency = 8f;

        [Tooltip("Shake amount over the pause (0..1 time).")]
        [SerializeField]
        private AnimationCurve missShakeAttenuation = new(new Keyframe(0f, 0f), new Keyframe(0.2f, 1f), new Keyframe(1f, 0f));

        [Header("Feedbacks (optional)")]
        [Tooltip("Played at the row anchor when a set collection starts showing.")]
        [SerializeField]
        private MMF_Player setCollectionStartedFeedback;

        [Tooltip("Played at the row anchor when a set collection finishes or is aborted.")]
        [SerializeField]
        private MMF_Player setCollectionEndedFeedback;

        [Tooltip("Played at the row anchor when a set collection ends because its time limit ran out, in addition to Set Collection Ended.")]
        [SerializeField]
        private MMF_Player setCollectionTimedOutFeedback;

        [Tooltip("Played at the row anchor each time a new set appears (not on retries).")]
        [SerializeField]
        private MMF_Player setStartedFeedback;

        [Tooltip("Played at the row anchor each time a set restarts for a retry.")]
        [SerializeField]
        private MMF_Player setRetriedFeedback;

        [Tooltip("Played at a token when it's pressed correctly.")]
        [SerializeField]
        private MMF_Player inputAcceptedFeedback;

        [Tooltip("Played at the expected token when a wrong token is pressed.")]
        [SerializeField]
        private MMF_Player wrongInputFeedback;

        [Tooltip("Played at the row anchor when the current set's time limit runs out.")]
        [SerializeField]
        private MMF_Player setTimedOutFeedback;

        [Tooltip("Played at the row anchor on any cleared set, in addition to Set Cleared First Try when that applies.")]
        [SerializeField]
        private MMF_Player setClearedFeedback;

        [Tooltip("Played at the row anchor when a set is cleared on its first attempt.")]
        [SerializeField]
        private MMF_Player setClearedFirstTryFeedback;

        [Tooltip("Played at the row anchor when a set runs out of attempts.")]
        [SerializeField]
        private MMF_Player setExhaustedFeedback;

        /// <summary>Raised when the first timer starts showing (true) or the last one starts leaving (false) — e.g. to clear the top of the screen for it.</summary>
        public event Action<bool> TimersShownChanged;

        /// <summary>True while either timer is on screen or appearing.</summary>
        public bool AreTimersShown => _areTimersShown;

        /// <summary>Runs feedbacks, timers and the background on unscaled time (e.g. a parry in slow motion).</summary>
        public bool UseUnscaledTime
        {
            get => _useUnscaledTime;
            set
            {
                _useUnscaledTime = value;
                if (setTimer != null)
                {
                    setTimer.SetUnscaledTime(value);
                }

                if (setCollectionTimer != null)
                {
                    setCollectionTimer.SetUnscaledTime(value);
                }

                if (background != null && background.TryGetComponent<SlideInPanel>(out var panel))
                {
                    panel.UseUnscaledTime = value;
                }
            }
        }

        private bool _areTimersShown;
        private bool _useUnscaledTime;
        private readonly List<InputSetTokenView> _row = new List<InputSetTokenView>();
        private readonly HashSet<int> _warnedUnmappedTokenIds = new HashSet<int>();
        private InputSetCollectionRunner _boundRunner;
        private int _rowSetIndex = -1;
        private int _acceptedCount;
        private bool _isRowFinished;
        private bool _isFinishedRowCleared;
        private Coroutine _hideRoutine;
        private Coroutine _missShakeRoutine;
        private Vector3 _missShakeBasePosition;
        private Quaternion _missShakeBaseRotation;

        private void Awake()
        {
            // Notes and their effects always run on real time, so slow-mo
            // and hit-stops never slow them.
            UseUnscaledTime = true;
            if (spec == null)
            {
                throw new InvalidOperationException($"{nameof(InputSetVisualDriver)} on '{name}' has no visual spec assigned.");
            }

            if (tokenPool == null)
            {
                throw new InvalidOperationException($"{nameof(InputSetVisualDriver)} on '{name}' has no token pool assigned.");
            }

            if (rowAnchor == null)
            {
                throw new InvalidOperationException($"{nameof(InputSetVisualDriver)} on '{name}' has no row anchor assigned.");
            }

            SetTimersVisible(false, true);
            SetBackgroundVisible(false, true);
            if (setTimer != null)
            {
                setTimer.ShownChanged += HandleTimerShownChanged;
            }

            if (setCollectionTimer != null)
            {
                setCollectionTimer.ShownChanged += HandleTimerShownChanged;
            }
        }

        private void OnDisable()
        {
            StopMissShake();
        }

        private void OnDestroy()
        {
            Unbind(true);
            if (setTimer != null)
            {
                setTimer.ShownChanged -= HandleTimerShownChanged;
            }

            if (setCollectionTimer != null)
            {
                setCollectionTimer.ShownChanged -= HandleTimerShownChanged;
            }
        }

        private void HandleTimerShownChanged(bool _)
        {
            var shown = (setTimer != null && setTimer.IsShown) || (setCollectionTimer != null && setCollectionTimer.IsShown);
            if (shown == _areTimersShown)
            {
                return;
            }

            _areTimersShown = shown;
            TimersShownChanged?.Invoke(shown);
        }

        /// <summary>
        /// Starts presenting <paramref name="runner"/>, replacing whatever was shown before. Call it
        /// before or after the runner's Start() — an already-running runner's current set is shown
        /// straight away.
        /// </summary>
        public void Show(InputSetCollectionRunner runner)
        {
            Unbind();

            if (runner == null)
            {
                return;
            }

            _boundRunner = runner;
            SetBackgroundVisible(true);
            _boundRunner.SetStarted += HandleSetStarted;
            _boundRunner.InputAccepted += HandleInputAccepted;
            _boundRunner.SetFailed += HandleSetFailed;
            _boundRunner.SetFinished += HandleSetFinished;
            PlayFeedback(setCollectionStartedFeedback, rowAnchor.position);

            if (_boundRunner.IsRunning)
            {
                BuildRow(_boundRunner.CurrentSetIndex);
                for (var i = 0; i < _boundRunner.CurrentInputIndex && i < _row.Count; i++)
                {
                    SetTokenState(i, InputSetTokenState.Accepted);
                }

                _acceptedCount = _boundRunner.CurrentInputIndex;
                MarkCurrent(_acceptedCount);
            }
        }

        /// <summary>Stops presenting. A set still on screen (set collection timed out or aborted) leaves through its failed exit.</summary>
        public void Hide()
        {
            var runner = _boundRunner;
            if (runner == null)
            {
                Unbind();
                return;
            }

            // Keeps a just-finished set's row up so its last press is seen.
            if (_isRowFinished && finishedSetHold > 0f && isActiveAndEnabled)
            {
                DetachRunner();
                _hideRoutine = StartCoroutine(HideAfterHold(runner));
                return;
            }

            FinishHide(runner);
        }

        private IEnumerator HideAfterHold(InputSetCollectionRunner runner)
        {
            if (_useUnscaledTime)
            {
                yield return new WaitForSecondsRealtime(finishedSetHold);
            }
            else
            {
                yield return new WaitForSeconds(finishedSetHold);
            }

            _hideRoutine = null;
            FinishHide(runner);
        }

        private void FinishHide(InputSetCollectionRunner runner)
        {
            ReleaseRow(_isRowFinished && _isFinishedRowCleared);

            if (runner.TimedOut)
            {
                PlayFeedback(setCollectionTimedOutFeedback, rowAnchor.position);
            }

            PlayFeedback(setCollectionEndedFeedback, rowAnchor.position);
            Unbind();
        }

        private void Update()
        {
            if (_boundRunner == null || !_boundRunner.IsRunning)
            {
                return;
            }

            UpdateTimers(_boundRunner);
        }

        private void DetachRunner()
        {
            if (_boundRunner == null)
            {
                return;
            }

            _boundRunner.SetStarted -= HandleSetStarted;
            _boundRunner.InputAccepted -= HandleInputAccepted;
            _boundRunner.SetFailed -= HandleSetFailed;
            _boundRunner.SetFinished -= HandleSetFinished;
            _boundRunner = null;
        }

        private void Unbind(bool instant = false)
        {
            DetachRunner();
            StopMissShake();
            if (_hideRoutine != null)
            {
                StopCoroutine(_hideRoutine);
                _hideRoutine = null;
            }

            foreach (var view in _row)
            {
                // Null during scene teardown, when the pooled tokens may already be gone.
                if (view != null)
                {
                    view.gameObject.SetActive(false);
                }
            }

            _row.Clear();
            _rowSetIndex = -1;
            _acceptedCount = 0;
            _isRowFinished = false;
            SetTimersVisible(false, instant);
            SetBackgroundVisible(false, instant);
        }

        // Slides in / out through its SlideInPanel when it has one; otherwise just toggles.
        private void SetBackgroundVisible(bool visible, bool instant = false)
        {
            if (background == null)
            {
                return;
            }

            if (background.TryGetComponent<SlideInPanel>(out var panel))
            {
                panel.SetVisible(visible, instant);
            }
            else
            {
                background.SetActive(visible);
            }
        }

        private void HandleSetStarted(int setIndex, int attempt)
        {
            if (attempt > 1 && setIndex == _rowSetIndex)
            {
                RetryRow();
                return;
            }

            // The previous set's row stays up through the gap; the new set replaces it.
            ReleaseRow(_isRowFinished && _isFinishedRowCleared);
            BuildRow(setIndex);
            MarkCurrent(0);
            PlayFeedback(setStartedFeedback, rowAnchor.position);
        }

        private void HandleInputAccepted(int setIndex, int inputIndex)
        {
            if (setIndex != _rowSetIndex || inputIndex >= _row.Count)
            {
                return;
            }

            var view = _row[inputIndex];
            SetTokenState(inputIndex, InputSetTokenState.Accepted);
            view.PlayAccepted();
            PlayFeedback(inputAcceptedFeedback, view.transform.position);

            _acceptedCount = inputIndex + 1;
            MarkCurrent(_acceptedCount);
        }

        private void HandleSetFailed(InputSetFailure failure)
        {
            if (failure.SetIndex != _rowSetIndex)
            {
                return;
            }

            if (failure.Reason == InputSetFailureReason.SetTimedOut)
            {
                PlayFeedback(setTimedOutFeedback, rowAnchor.position);
                return;
            }

            var position = rowAnchor.position;
            if (failure.InputIndex < _row.Count)
            {
                var view = _row[failure.InputIndex];
                view.PlayWrong();
                position = view.transform.position;
            }

            PlayFeedback(wrongInputFeedback, position);
            if (failure.Reason == InputSetFailureReason.WrongInput && _boundRunner.IsInMissPause)
            {
                StartMissShake(_boundRunner.MissPauseSeconds);
            }
        }

        private void HandleSetFinished(InputSetResult result)
        {
            if (result.SetIndex != _rowSetIndex)
            {
                return;
            }

            var cleared = result.Outcome == InputSetOutcome.Cleared;

            // Left fully shown; the next set or Hide (after finishedSetHold) releases it.
            _isRowFinished = true;
            _isFinishedRowCleared = cleared;

            if (cleared)
            {
                PlayFeedback(setClearedFeedback, rowAnchor.position);
                if (result.ClearedFirstTry)
                {
                    PlayFeedback(setClearedFirstTryFeedback, rowAnchor.position);
                }
            }
            else
            {
                PlayFeedback(setExhaustedFeedback, rowAnchor.position);
            }
        }

        private void BuildRow(int setIndex)
        {
            _rowSetIndex = setIndex;
            _acceptedCount = 0;
            _isRowFinished = false;

            var sets = _boundRunner.Definition.Sets;
            var inputs = setIndex >= 0 && setIndex < sets.Length ? sets[setIndex].inputs : null;
            if (inputs == null)
            {
                return;
            }

            var center = rowAnchor.position;
            var axis = rowAnchor.right;
            var halfSpan = (inputs.Length - 1) * 0.5f;

            for (var i = 0; i < inputs.Length; i++)
            {
                var pooled = tokenPool.GetPooledGameObject();
                if (pooled == null)
                {
                    Debug.LogWarning($"{nameof(InputSetVisualDriver)} on '{name}': token pool is exhausted — set {setIndex} shows only {i}/{inputs.Length} tokens. Raise the pool size or let it expand.", this);
                    return;
                }

                pooled.SetActive(true);
                var view = pooled.GetComponent<InputSetTokenView>();
                view.SetUnscaledTime(_useUnscaledTime);
                var sprite = IconFor(inputs[i], out var rotation);
                view.Place(center + axis * ((i - halfSpan) * spec.TokenSpacing), sprite, rotation);
                view.SetState(InputSetTokenState.Pending, spec.ColorFor(InputSetTokenState.Pending), spec.SpriteFor(InputSetTokenState.Pending));
                _row.Add(view);
            }
        }

        private void RetryRow()
        {
            for (var i = 0; i < _row.Count; i++)
            {
                if (i < _acceptedCount)
                {
                    _row[i].PlayReset();
                }

                SetTokenState(i, InputSetTokenState.Pending);
            }

            _acceptedCount = 0;
            MarkCurrent(0);
            PlayFeedback(setRetriedFeedback, rowAnchor.position);
        }

        /// <summary>Hands every token of the row to its exit feedback (or straight back to the pool with Instant Set Exit on).</summary>
        private void ReleaseRow(bool cleared)
        {
            foreach (var view in _row)
            {
                if (view == null)
                {
                    continue;
                }

                if (instantSetExit)
                {
                    view.Vanish();
                }
                else if (cleared)
                {
                    view.PlayClearedExit();
                }
                else
                {
                    view.PlayFailedExit();
                }
            }

            _row.Clear();
            _rowSetIndex = -1;
            _acceptedCount = 0;
            _isRowFinished = false;
        }

        private void MarkCurrent(int inputIndex)
        {
            if (inputIndex < _row.Count)
            {
                SetTokenState(inputIndex, InputSetTokenState.Current);
            }
        }

        private void SetTokenState(int inputIndex, InputSetTokenState state)
        {
            _row[inputIndex].SetState(state, spec.ColorFor(state), spec.SpriteFor(state));
        }

        private void UpdateTimers(InputSetCollectionRunner runner)
        {
            if (setTimer != null)
            {
                var sets = runner.Definition.Sets;
                var setIndex = runner.CurrentSetIndex;
                var timeLimit = setIndex < sets.Length ? sets[setIndex].timeLimit : 0f;
                UpdateTimer(setTimer, timeLimit, runner.CurrentSetTimeRemaining);
            }

            if (setCollectionTimer != null)
            {
                var timeLimit = runner.Definition.TotalTimeLimit;
                UpdateTimer(setCollectionTimer, timeLimit, runner.TotalTimeRemaining);
            }
        }

        private void UpdateTimer(InputSetTimerView timer, float timeLimit, float remaining)
        {
            var hasLimit = timeLimit > 0f;
            timer.SetVisible(hasLimit);
            if (!hasLimit)
            {
                return;
            }

            var normalized = Mathf.Clamp01(remaining / timeLimit);
            timer.SetFill(normalized, spec.TimerColorAt(normalized));
        }

        private void SetTimersVisible(bool visible, bool instant = false)
        {
            if (setTimer != null)
            {
                setTimer.SetVisible(visible, instant);
            }

            if (setCollectionTimer != null)
            {
                setCollectionTimer.SetVisible(visible, instant);
            }
        }

        private Sprite IconFor(InputToken token, out Quaternion rotation)
        {
            if (!spec.TryGetIcon(token, out var sprite, out rotation) && _warnedUnmappedTokenIds.Add(token.Id))
            {
                Debug.LogWarning($"{nameof(InputSetVisualDriver)} on '{name}': {token} has no icon in the visual spec — its tokens keep the prefab's sprite.", this);
            }

            return sprite;
        }

        /// <summary>The miss shake at <paramref name="elapsed"/> of <paramref name="duration"/> seconds: x = sideways offset in world units, y = tilt in degrees. For anything that shakes the same way.</summary>
        public Vector2 MissShakeAt(float elapsed, float duration)
        {
            var amount = missShakeAttenuation.Evaluate(elapsed / duration);
            var phase = elapsed * missShakeFrequency * 2f * Mathf.PI;

            // The tilt runs off-phase so the two don't move in lockstep.
            return new Vector2(Mathf.Sin(phase) * missShakeStrength, Mathf.Sin(phase + 1.3f) * missShakeRotation) * amount;
        }

        private void StartMissShake(float duration)
        {
            StopMissShake();
            if ((missShakeStrength <= 0f && missShakeRotation <= 0f) || duration <= 0f || !isActiveAndEnabled)
            {
                return;
            }

            var target = missShakeTarget != null ? missShakeTarget : transform;
            _missShakeBasePosition = target.localPosition;
            _missShakeBaseRotation = target.localRotation;
            _missShakeRoutine = StartCoroutine(MissShake(target, duration));
        }

        private IEnumerator MissShake(Transform target, float duration)
        {
            var elapsed = 0f;
            while (elapsed < duration)
            {
                RestoreMissShakeTarget(target);
                var shake = MissShakeAt(elapsed, duration);

                // Tilt around the row's center, then slide along the row.
                target.RotateAround(rowAnchor.position, rowAnchor.forward, shake.y);
                target.position += rowAnchor.right * shake.x;

                yield return null;
                elapsed += _useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
            }

            RestoreMissShakeTarget(target);
            _missShakeRoutine = null;
        }

        private void StopMissShake()
        {
            if (_missShakeRoutine == null)
            {
                return;
            }

            StopCoroutine(_missShakeRoutine);
            _missShakeRoutine = null;
            RestoreMissShakeTarget(missShakeTarget != null ? missShakeTarget : transform);
        }

        private void RestoreMissShakeTarget(Transform target)
        {
            target.localPosition = _missShakeBasePosition;
            target.localRotation = _missShakeBaseRotation;
        }

        private void PlayFeedback(MMF_Player feedback, Vector3 position)
        {
            if (feedback != null)
            {
                feedback.ForceTimescaleMode = _useUnscaledTime;
                feedback.ForcedTimescaleMode = TimescaleModes.Unscaled;
                feedback.PlayFeedbacks(position);
            }
        }
    }
}
