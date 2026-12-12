using System;
using GARA.Input;
using UnityEngine;

namespace GARA.InputSets
{
    /// <summary>
    /// Drives a class-agnostic ordered-input-set minigame: press the right token, in order,
    /// within each set's time limit; a wrong press or timeout resets only that set.
    /// </summary>
    public sealed class InputSetCollectionRunner
    {
        private readonly InputSetCollectionDefinition _definition;
        private readonly InputSetDefinition[] _sets;
        private readonly InputSetResult[] _results;

        private bool _isRunning;
        private float _elapsedTime;
        private int _currentSetIndex;
        private int _currentInputIndex;
        private int _currentAttempt;
        private int _bestProgressThisSet;
        private float _setEnterElapsed;
        private float _attemptStartElapsed;
        private float _timerBaseElapsed;
        private bool _completedRaised;
        private bool _timedOut;
        private float _totalTimeRemaining;

        // Between sets: counts down to the next set starting, during which
        // nothing is expected and the set timer holds where it stopped.
        private bool _inGap;
        private float _gapRemaining;
        private float _gapSetTimeRemaining;

        // After a wrong input: timers frozen and input ignored until the
        // retry (or exhaust) goes ahead.
        private bool _inMissPause;
        private float _missPauseRemaining;

        public event Action<int, int> SetStarted;
        public event Action<int, int> InputAccepted;
        public event Action<InputSetFailure> SetFailed;
        public event Action<InputSetResult> SetFinished;
        public event Action<InputSetCompletionReport> Completed;

        public InputSetCollectionRunner(InputSetCollectionDefinition definition)
        {
            _definition = definition;
            _sets = definition != null ? definition.Sets : Array.Empty<InputSetDefinition>();
            _results = new InputSetResult[_sets.Length];
        }

        public bool IsRunning => _isRunning;

        /// <summary>Seconds a wrong input holds the set (timers frozen, input ignored) before it resets. 0 resets at once.</summary>
        public float MissPauseSeconds { get; set; }

        public bool IsInMissPause => _inMissPause;

        public float ElapsedTime => _elapsedTime;

        /// <summary>Time left on the total time limit, after refills; infinite without one.</summary>
        public float TotalTimeRemaining => _definition != null && _definition.TotalTimeLimit > 0f ? Mathf.Max(0f, _totalTimeRemaining) : float.PositiveInfinity;

        public InputSetCollectionDefinition Definition => _definition;

        /// <summary>True once the set collection has ended because its total time limit ran out.</summary>
        public bool TimedOut => _timedOut;

        public int CurrentSetIndex => _currentSetIndex;

        public int CurrentInputIndex => _currentInputIndex;

        public int CurrentAttempt => _currentAttempt;

        /// <summary>True during the pause between one set finishing and the next starting.</summary>
        public bool IsBetweenSets => _inGap;

        public float CurrentSetTimeRemaining
        {
            get
            {
                if (!_isRunning || _currentSetIndex >= _sets.Length)
                {
                    return float.PositiveInfinity;
                }

                var timeLimit = _sets[_currentSetIndex].timeLimit;
                if (timeLimit <= 0f)
                {
                    return float.PositiveInfinity;
                }

                if (_inGap)
                {
                    return _gapSetTimeRemaining;
                }

                return Mathf.Max(0f, timeLimit - (_elapsedTime - _timerBaseElapsed));
            }
        }

        public InputToken? ExpectedInput
        {
            get
            {
                if (!_isRunning || _inGap || _inMissPause || _currentSetIndex >= _sets.Length)
                {
                    return null;
                }

                var inputs = _sets[_currentSetIndex].inputs;
                if (inputs == null || _currentInputIndex >= inputs.Length)
                {
                    return null;
                }

                return inputs[_currentInputIndex];
            }
        }

        public void Start()
        {
            _isRunning = true;
            _elapsedTime = 0f;
            _totalTimeRemaining = _definition != null ? _definition.TotalTimeLimit : 0f;
            _completedRaised = false;
            _timedOut = false;
            _inGap = false;
            _inMissPause = false;
            Array.Clear(_results, 0, _results.Length);

            if (_sets.Length == 0)
            {
                FinishSetCollection(false, false);
                return;
            }

            BeginNewSet(0);
        }

        public void Tick(float deltaSeconds)
        {
            if (!_isRunning)
            {
                return;
            }

            if (_inMissPause)
            {
                _missPauseRemaining -= deltaSeconds;
                if (_missPauseRemaining <= 0f)
                {
                    _inMissPause = false;
                    ContinueAfterFailedAttempt();
                }

                return;
            }

            _elapsedTime += deltaSeconds;
            _totalTimeRemaining -= deltaSeconds;

            if (_definition.TotalTimeLimit > 0f && _totalTimeRemaining <= 0f)
            {
                TimeOutSetCollection();
                return;
            }

            if (_inGap)
            {
                _gapRemaining -= deltaSeconds;
                if (_gapRemaining <= 0f)
                {
                    _inGap = false;
                    BeginNewSet(_currentSetIndex + 1);
                }

                return;
            }

            if (_currentSetIndex >= _sets.Length)
            {
                return;
            }

            var timeLimit = _sets[_currentSetIndex].timeLimit;
            if (timeLimit > 0f && CurrentSetTimeRemaining <= 0f)
            {
                var expected = ExpectedInput ?? default;
                FailAttempt(InputSetFailureReason.SetTimedOut, expected, default);
            }
        }

        public void Press(InputToken token)
        {
            if (!_isRunning || _inGap || _inMissPause || _currentSetIndex >= _sets.Length)
            {
                return;
            }

            var set = _sets[_currentSetIndex];
            var inputs = set.inputs ?? Array.Empty<InputToken>();

            if (_currentInputIndex < inputs.Length && inputs[_currentInputIndex].Equals(token))
            {
                _currentInputIndex++;
                _bestProgressThisSet = Math.Max(_bestProgressThisSet, _currentInputIndex);
                InputAccepted?.Invoke(_currentSetIndex, _currentInputIndex - 1);

                if (_currentInputIndex >= inputs.Length)
                {
                    ClearCurrentSet();
                }

                return;
            }

            var expectedToken = _currentInputIndex < inputs.Length ? inputs[_currentInputIndex] : default;
            FailAttempt(InputSetFailureReason.WrongInput, expectedToken, token);
        }

        // Dev-only: clears every remaining set at once, first try.
        public void ClearAll()
        {
            while (_isRunning)
            {
                _inMissPause = false;
                if (_inGap)
                {
                    _inGap = false;
                    BeginNewSet(_currentSetIndex + 1);
                }
                else if (ExpectedInput is InputToken expected)
                {
                    Press(expected);
                }
                else
                {
                    ClearCurrentSet();
                }
            }
        }

        // Adds seconds to the collection timer; it may exceed TotalTimeLimit.
        public void AddTotalTime(float seconds)
        {
            if (_isRunning && _definition.TotalTimeLimit > 0f)
            {
                _totalTimeRemaining += seconds;
            }
        }

        public void Abort()
        {
            if (!_isRunning)
            {
                return;
            }

            for (var i = 0; i < _results.Length; i++)
            {
                if (_results[i].Outcome == InputSetOutcome.Pending)
                {
                    _results[i] = new InputSetResult(
                        i,
                        InputSetOutcome.Failed,
                        _results[i].Attempts,
                        false,
                        float.NaN,
                        _results[i].TimeInSet,
                        InputSetFailureReason.Aborted,
                        _results[i].BestProgress);
                }
            }

            FinishSetCollection(true, false);
        }

        private void BeginNewSet(int setIndex)
        {
            _setEnterElapsed = _elapsedTime;
            _bestProgressThisSet = 0;
            EnterSet(setIndex, 1, true);
        }

        private void RetrySet(int setIndex, int attempt)
        {
            EnterSet(setIndex, attempt, _definition.RetryPolicy.resetTimerOnRetry);
        }

        private void EnterSet(int setIndex, int attempt, bool resetSetTimer)
        {
            _currentSetIndex = setIndex;
            _currentInputIndex = 0;
            _currentAttempt = attempt;
            _attemptStartElapsed = _elapsedTime;

            if (resetSetTimer)
            {
                _timerBaseElapsed = _elapsedTime;
            }

            SetStarted?.Invoke(setIndex, attempt);
        }

        private void ClearCurrentSet()
        {
            var timeToClear = _elapsedTime - _attemptStartElapsed;
            var timeInSet = _elapsedTime - _setEnterElapsed;
            var result = new InputSetResult(
                _currentSetIndex,
                InputSetOutcome.Cleared,
                _currentAttempt,
                _currentAttempt == 1,
                timeToClear,
                timeInSet,
                InputSetFailureReason.None,
                _bestProgressThisSet);

            _results[_currentSetIndex] = result;
            var totalTimeLimit = _definition.TotalTimeLimit;
            if (totalTimeLimit > 0f)
            {
                _totalTimeRemaining = Mathf.Min(totalTimeLimit, _totalTimeRemaining + totalTimeLimit * _definition.SetClearedTimeRefill);
            }

            SetFinished?.Invoke(result);

            AdvanceAfterSetFinished();
        }

        private void AdvanceAfterSetFinished()
        {
            var nextIndex = _currentSetIndex + 1;
            if (nextIndex >= _sets.Length)
            {
                FinishSetCollection(false, false);
                return;
            }

            if (_definition.SetGap > 0f)
            {
                _gapSetTimeRemaining = CurrentSetTimeRemaining;
                _gapRemaining = _definition.SetGap;
                _inGap = true;
                return;
            }

            BeginNewSet(nextIndex);
        }

        private void FailAttempt(InputSetFailureReason reason, InputToken expected, InputToken received)
        {
            var failure = new InputSetFailure(_currentSetIndex, _currentAttempt, _currentInputIndex, expected, received, reason);
            // Entered before SetFailed so listeners can see the pause.
            var pauses = reason == InputSetFailureReason.WrongInput && MissPauseSeconds > 0f;
            if (pauses)
            {
                _inMissPause = true;
                _missPauseRemaining = MissPauseSeconds;
            }

            SetFailed?.Invoke(failure);
            if (!pauses)
            {
                ContinueAfterFailedAttempt();
            }
        }

        private void ContinueAfterFailedAttempt()
        {
            var maxAttempts = _definition.RetryPolicy.maxAttemptsPerSet;
            var nextAttempt = _currentAttempt + 1;

            if (maxAttempts > 0 && nextAttempt > maxAttempts)
            {
                ExhaustSet();
                return;
            }

            RetrySet(_currentSetIndex, nextAttempt);
        }

        private void ExhaustSet()
        {
            var timeInSet = _elapsedTime - _setEnterElapsed;
            var result = new InputSetResult(
                _currentSetIndex,
                InputSetOutcome.Failed,
                _currentAttempt,
                false,
                float.NaN,
                timeInSet,
                InputSetFailureReason.AttemptsExhausted,
                _bestProgressThisSet);

            _results[_currentSetIndex] = result;
            SetFinished?.Invoke(result);

            if (_definition.RetryPolicy.onExhausted == ExhaustedSetBehaviour.EndSetCollection)
            {
                FinishSetCollection(false, false);
                return;
            }

            AdvanceAfterSetFinished();
        }

        private void TimeOutSetCollection()
        {
            for (var i = 0; i < _results.Length; i++)
            {
                if (_results[i].Outcome != InputSetOutcome.Cleared)
                {
                    var timeInSet = i == _currentSetIndex ? _elapsedTime - _setEnterElapsed : _results[i].TimeInSet;
                    _results[i] = new InputSetResult(
                        i,
                        InputSetOutcome.Failed,
                        _results[i].Attempts,
                        false,
                        float.NaN,
                        timeInSet,
                        InputSetFailureReason.SetCollectionTimedOut,
                        _results[i].BestProgress);
                }
            }

            FinishSetCollection(false, true);
        }

        private void FinishSetCollection(bool wasAborted, bool setCollectionTimedOut)
        {
            if (_completedRaised)
            {
                return;
            }

            _isRunning = false;
            _inGap = false;
            _inMissPause = false;
            _completedRaised = true;
            _timedOut = setCollectionTimedOut;

            var report = BuildReport(wasAborted, setCollectionTimedOut);
            Completed?.Invoke(report);
        }

        private InputSetCompletionReport BuildReport(bool wasAborted, bool setCollectionTimedOut)
        {
            var totalSets = _sets.Length;
            var clearedSets = 0;
            var firstTryClears = 0;
            var totalAttempts = 0;

            foreach (var result in _results)
            {
                if (result.Outcome == InputSetOutcome.Cleared)
                {
                    clearedSets++;
                    if (result.ClearedFirstTry)
                    {
                        firstTryClears++;
                    }
                }

                if (result.Outcome != InputSetOutcome.Pending)
                {
                    totalAttempts += result.Attempts;
                }
            }

            return new InputSetCompletionReport
            {
                TotalSets = totalSets,
                ClearedSets = clearedSets,
                FirstTryClears = firstTryClears,
                TotalAttempts = totalAttempts,
                CompletionRate = totalSets > 0 ? (float)clearedSets / totalSets : 0f,
                FirstTryRate = totalSets > 0 ? (float)firstTryClears / totalSets : 0f,
                AttemptEfficiency = totalAttempts > 0 ? (float)totalSets / totalAttempts : 0f,
                TotalElapsed = _elapsedTime,
                WasAborted = wasAborted,
                SetCollectionTimedOut = setCollectionTimedOut,
                SetResults = (InputSetResult[])_results.Clone()
            };
        }
    }
}
