using System;
using System.Collections;
using GARA.Input;
using NaughtyAttributes;
using UnityEngine;

namespace GARA.InputSets
{
    /// <summary>
    /// MonoBehaviour driver that polls an <see cref="InputTokenMap"/> and feeds presses into
    /// an <see cref="InputSetCollectionRunner"/>.
    /// </summary>
    public class InputSetCollectionPlayer : MonoBehaviour, IAutoPlayable
    {
        [SerializeField]
        [Expandable]
        private InputTokenMap inputMap;

        [Tooltip("Seconds from the last set finishing to the result reaching the card (its action): the bar's hold before hiding plus the pause after.")]
        [SerializeField]
        [Min(0)]
        private float completionDelay = 0.6f;

        [Tooltip("Seconds from the bar showing to the first set appearing (and input / timers starting), so the bar has flown in first.")]
        [SerializeField]
        [Min(0)]
        private float startDelay = 0.4f;

        [Tooltip("Seconds a wrong input holds the set before it resets: timers frozen, input ignored, the bar shakes.")]
        [SerializeField]
        [Min(0)]
        private float missPause = 0.2f;

        /// <summary>Seconds a wrong input holds the set and shakes its bar.</summary>
        public float MissPause => missPause;

        private InputTokenPoller _poller;
        private InputSetCollectionRunner _runner;
        private Action<InputSetCompletionReport> _onCompleted;
        private Coroutine _completionRoutine;
        private Coroutine _startRoutine;
        private InputSetCompletionReport _pendingReport;

        public event Action<InputSetCompletionReport> SetCollectionCompleted;

        /// <summary>Raised by any player when it starts a set collection, so scene-level visuals can present it without referencing the character.</summary>
        public static event Action<InputSetCollectionRunner> AnySetCollectionStarted;

        /// <summary>Raised by any player once its set collection completes or is aborted.</summary>
        public static event Action<InputSetCollectionRunner> AnySetCollectionEnded;

        public bool IsPlaying => _runner != null && _runner.IsRunning;

        public InputSetCollectionRunner CurrentRunner => _runner;

        public InputTokenMap InputMap => inputMap;

        // Dev-only: plays the next collection by itself instead of reading
        // input; back to Off once that collection ends.
        public AutoPlayMode AutoPlay { get; set; }

        private const float AutoPressInterval = 0.12f;
        private const int AutoWrongAttempts = 2;

        private bool[] _autoFailSets;
        private float _autoPressTimer;

        // AutoPlay NoInput: this collection clears itself next frame, unseen.
        private bool _skipping;

        public void Play(InputSetCollectionDefinition definition, Action<InputSetCompletionReport> onCompleted = null)
        {
            Abort();

            _poller = new InputTokenPoller(inputMap);
            _runner = new InputSetCollectionRunner(definition) { MissPauseSeconds = missPause };
            _onCompleted = onCompleted;
            _runner.Completed += HandleCompleted;

            inputMap?.EnableAll();
            PrepareAutoPlay(definition);
            _skipping = AutoPlay == AutoPlayMode.NoInput;
            if (_skipping)
            {
                _runner.Start();
                return;
            }

            // Raised before Start() so visuals are bound when Start() fires the first SetStarted
            // (and, for an empty set collection, Completed — which raises AnySetCollectionEnded in order).
            AnySetCollectionStarted?.Invoke(_runner);
            if (startDelay > 0f && isActiveAndEnabled)
            {
                _startRoutine = StartCoroutine(StartAfterDelay());
                return;
            }

            _runner.Start();
        }

        private IEnumerator StartAfterDelay()
        {
            yield return new WaitForSecondsRealtime(startDelay);
            _startRoutine = null;
            _runner.Start();
        }

        public void Abort()
        {
            // A run still waiting to start starts now, so aborting it reports.
            if (_startRoutine != null)
            {
                StopCoroutine(_startRoutine);
                _startRoutine = null;
                _runner.Start();
            }

            // An ending run already waiting on its delay finishes now.
            FlushPendingCompletion();

            if (_runner == null)
            {
                return;
            }

            if (_runner.IsRunning)
            {
                _runner.Abort();
            }

            _runner.Completed -= HandleCompleted;
            _runner = null;
            _onCompleted = null;
        }

        private void Update()
        {
            if (_runner == null || !_runner.IsRunning)
            {
                return;
            }

            if (_skipping)
            {
                _runner.ClearAll();
                return;
            }

            // Real time: slow-mo and hit-stops never slow the inputs.
            _runner.Tick(Time.unscaledDeltaTime);

            if (!_runner.IsRunning)
            {
                return;
            }

            if (AutoPlay == AutoPlayMode.Off)
            {
                _poller.Poll(HandlePressed, null);
                return;
            }

            _autoPressTimer -= Time.unscaledDeltaTime;
            if (_autoPressTimer <= 0f)
            {
                _autoPressTimer = AutoPressInterval;
                AutoPress();
            }
        }

        // RandomFail marks some sets (at least one) to be fumbled.
        private void PrepareAutoPlay(InputSetCollectionDefinition definition)
        {
            var setCount = definition != null ? definition.Sets.Length : 0;
            _autoFailSets = new bool[setCount];
            _autoPressTimer = AutoPressInterval;
            if (AutoPlay != AutoPlayMode.RandomFail || setCount == 0)
            {
                return;
            }

            for (var i = 0; i < setCount; i++)
            {
                _autoFailSets[i] = UnityEngine.Random.value < 0.35f;
            }

            _autoFailSets[UnityEngine.Random.Range(0, setCount)] = true;
        }

        // The expected input, or a wrong one on a fumbled set's first
        // attempts (it clears after that if retries never run out).
        private void AutoPress()
        {
            if (!(_runner.ExpectedInput is InputToken expected))
            {
                return;
            }

            var fumble = _runner.CurrentSetIndex < _autoFailSets.Length
                         && _autoFailSets[_runner.CurrentSetIndex]
                         && _runner.CurrentAttempt <= AutoWrongAttempts;
            _runner.Press(fumble ? WrongInput(expected) : expected);
        }

        private InputToken WrongInput(InputToken expected)
        {
            if (inputMap != null)
            {
                foreach (var entry in inputMap.Entries)
                {
                    if (entry.token != expected)
                    {
                        return entry.token;
                    }
                }
            }

            return new InputToken(expected.Id + 1);
        }

        private void HandlePressed(InputToken token)
        {
            _runner?.Press(token);
        }

        private void HandleCompleted(InputSetCompletionReport report)
        {
            AutoPlay = AutoPlayMode.Off;
            if (!_skipping)
            {
                AnySetCollectionEnded?.Invoke(_runner);
            }

            if (_skipping || report.WasAborted || completionDelay <= 0f || !isActiveAndEnabled)
            {
                RaiseCompleted(_onCompleted, report);
                return;
            }

            _pendingReport = report;
            _completionRoutine = StartCoroutine(CompleteAfterDelay(_onCompleted));
        }

        private IEnumerator CompleteAfterDelay(Action<InputSetCompletionReport> onCompleted)
        {
            yield return new WaitForSeconds(completionDelay);
            _completionRoutine = null;
            RaiseCompleted(onCompleted, _pendingReport);
        }

        private void FlushPendingCompletion()
        {
            if (_completionRoutine == null)
            {
                return;
            }

            StopCoroutine(_completionRoutine);
            _completionRoutine = null;
            RaiseCompleted(_onCompleted, _pendingReport);
        }

        private void RaiseCompleted(Action<InputSetCompletionReport> onCompleted, InputSetCompletionReport report)
        {
            onCompleted?.Invoke(report);
            SetCollectionCompleted?.Invoke(report);
        }

        private void OnDisable()
        {
            Abort();
        }
    }
}
