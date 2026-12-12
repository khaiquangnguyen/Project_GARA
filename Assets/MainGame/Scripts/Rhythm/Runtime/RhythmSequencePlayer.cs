using System;
using System.Collections;
using GARA.Input;
using NaughtyAttributes;
using UnityEngine;

namespace GARA.Rhythm
{
    /// <summary>MonoBehaviour host that drives a <see cref="RhythmSequenceRunner"/> from Update().</summary>
    public class RhythmSequencePlayer : MonoBehaviour, IAutoPlayable
    {
        [SerializeField]
        [Expandable]
        private InputTokenMap inputMap;

        [Tooltip("Seconds from the bar showing to the sequence starting (notes, input, timer), so the bar has flown in first.")]
        [SerializeField]
        [Min(0)]
        private float startDelay = 0.4f;

        private InputTokenPoller _poller;
        private RhythmSequenceRunner _currentRunner;
        private Action<InputToken> _onTokenPressed;
        private Action<InputToken> _onTokenReleased;
        private Action<RhythmCompletionReport> _onCompletedCallback;
        private Coroutine _startRoutine;

        public bool IsPlaying => _currentRunner != null && _currentRunner.IsRunning;

        // Dev-only: plays the next sequence by itself instead of reading
        // input; back to Off once that sequence ends.
        public AutoPlayMode AutoPlay { get; set; }

        private bool[] _autoHandled;

        // AutoPlay NoInput: this sequence completes itself next frame, unseen.
        private bool _skipping;

        public RhythmSequenceRunner CurrentRunner => _currentRunner;

        public InputTokenMap InputMap => inputMap;

        public event Action<RhythmCompletionReport> SequenceCompleted;

        /// <summary>Raised by any player when it starts a sequence, so scene-level visuals can present it without referencing the character.</summary>
        public static event Action<RhythmSequenceRunner> AnySequenceStarted;

        /// <summary>Raised by any player once its sequence completes or is aborted.</summary>
        public static event Action<RhythmSequenceRunner> AnySequenceEnded;

        public void Play(RhythmSequenceDefinition definition)
        {
            Play(definition, null);
        }

        public void Play(RhythmSequenceDefinition definition, Action<RhythmCompletionReport> onCompleted)
        {
            if (definition == null)
            {
                return;
            }

            CancelPendingStart();
            if (_currentRunner != null)
            {
                _currentRunner.Completed -= HandleCompleted;
            }

            if (_poller == null)
            {
                _poller = new InputTokenPoller(inputMap);
            }

            _currentRunner = new RhythmSequenceRunner(definition);
            _onCompletedCallback = onCompleted;
            _currentRunner.Completed += HandleCompleted;

            inputMap?.EnableAll();
            PrepareAutoPlay(definition);
            _skipping = AutoPlay == AutoPlayMode.NoInput;
            if (_skipping)
            {
                _currentRunner.Start();
                return;
            }

            AnySequenceStarted?.Invoke(_currentRunner);
            if (startDelay > 0f && isActiveAndEnabled)
            {
                _startRoutine = StartCoroutine(StartAfterDelay());
                return;
            }

            _currentRunner.Start();
        }

        private IEnumerator StartAfterDelay()
        {
            yield return new WaitForSecondsRealtime(startDelay);
            _startRoutine = null;
            _currentRunner.Start();
        }

        // Starts a run still waiting on its delay, so aborting it reports.
        private void StartPendingNow()
        {
            if (_startRoutine == null)
            {
                return;
            }

            CancelPendingStart();
            _currentRunner.Start();
        }

        private void CancelPendingStart()
        {
            if (_startRoutine != null)
            {
                StopCoroutine(_startRoutine);
                _startRoutine = null;
            }
        }

        // RandomFail marks some notes (at least one) to be left unplayed.
        private void PrepareAutoPlay(RhythmSequenceDefinition definition)
        {
            var notes = definition.Notes;
            _autoHandled = new bool[notes.Count];
            if (AutoPlay != AutoPlayMode.RandomFail || notes.Count == 0)
            {
                return;
            }

            for (var i = 0; i < notes.Count; i++)
            {
                _autoHandled[i] = UnityEngine.Random.value < 0.35f;
            }

            _autoHandled[UnityEngine.Random.Range(0, notes.Count)] = true;
        }

        // Presses each note the moment its time arrives — well inside Perfect.
        private void AutoPress()
        {
            var notes = _currentRunner.Definition.Notes;
            var leadIn = _currentRunner.Definition.LeadIn;
            for (var i = 0; i < notes.Count && IsPlaying; i++)
            {
                if (_autoHandled[i] || _currentRunner.ElapsedTime < leadIn + notes[i].time)
                {
                    continue;
                }

                _autoHandled[i] = true;
                _currentRunner.Press(notes[i].input);
            }
        }

        public void Abort()
        {
            StartPendingNow();
            _currentRunner?.Abort();
        }

        private void Awake()
        {
            _onTokenPressed = HandleTokenPressed;
            _onTokenReleased = HandleTokenReleased;
        }

        private void Update()
        {
            if (!IsPlaying)
            {
                return;
            }

            if (_skipping)
            {
                _currentRunner.CompletePerfect();
                return;
            }

            if (AutoPlay == AutoPlayMode.Off)
            {
                _poller.Poll(_onTokenPressed, _onTokenReleased);
            }

            // Real time: slow-mo and hit-stops never slow the notes.
            _currentRunner.Tick(Time.unscaledDeltaTime);
            if (AutoPlay != AutoPlayMode.Off && IsPlaying)
            {
                AutoPress();
            }
        }

        private void OnDisable()
        {
            StartPendingNow();
            if (IsPlaying)
            {
                _currentRunner.Abort();
            }
        }

        private void HandleTokenPressed(InputToken token)
        {
            _currentRunner?.Press(token);
        }

        private void HandleTokenReleased(InputToken token)
        {
            _currentRunner?.Release(token);
        }

        private void HandleCompleted(RhythmCompletionReport report)
        {
            AutoPlay = AutoPlayMode.Off;
            _currentRunner.Completed -= HandleCompleted;
            if (!_skipping)
            {
                AnySequenceEnded?.Invoke(_currentRunner);
            }

            SequenceCompleted?.Invoke(report);
            _onCompletedCallback?.Invoke(report);
            _onCompletedCallback = null;
        }
    }
}
