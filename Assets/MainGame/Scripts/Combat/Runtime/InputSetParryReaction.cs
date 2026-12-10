using System.Collections.Generic;
using System.Linq;
using GARA.Input;
using GARA.InputSets;
using UnityEngine;

namespace GARA.Combat
{
    // Parry by entering the attack's fixed input set once, with no retry:
    // a short timer that each correct input extends.
    internal sealed class InputSetParryReaction : ParryReaction
    {
        // Real seconds between auto-played presses.
        private const float AutoPressInterval = 0.12f;

        private readonly InputSetVisualDriver _driver;
        private readonly InputSetCollectionPlayer _player;
        private readonly InputTokenMap _inputMap;
        private readonly InputToken[] _code;
        private readonly float _startSeconds;
        private readonly float _secondsPerInput;

        private InputSetCollectionDefinition _definition;
        private InputSetCollectionRunner _runner;
        private InputTokenPoller _poller;
        private int _autoFailIndex;
        private int _autoPressCount;
        private float _autoPressTimer;

        public InputSetParryReaction(InputSetVisualDriver driver, InputSetCollectionPlayer player, IReadOnlyList<InputToken> code, float startSeconds, float secondsPerInput)
        {
            _driver = driver;
            _player = player;
            _inputMap = player != null ? player.InputMap : null;
            _code = code.ToArray();
            _startSeconds = startSeconds;
            _secondsPerInput = secondsPerInput;
        }

        public override float MaxSeconds => _startSeconds + _code.Length * _secondsPerInput;

        public override int InputCount => _code.Length;

        public override void Begin()
        {
            var sets = new[] { new InputSetDefinition { inputs = _code, timeLimit = 0f } };
            var retryPolicy = new InputSetRetryPolicy
            {
                resetTimerOnRetry = false,
                maxAttemptsPerSet = 1,
                onExhausted = ExhaustedSetBehaviour.EndSetCollection
            };
            _definition = InputSetCollectionDefinition.CreateRuntime(sets, _startSeconds, retryPolicy);
            _runner = new InputSetCollectionRunner(_definition);
            _runner.InputAccepted += HandleInputAccepted;
            _runner.Completed += HandleCompleted;
            _poller = new InputTokenPoller(_inputMap);
            if (_inputMap != null)
            {
                _inputMap.EnableAll();
            }

            if (_driver != null)
            {
                _driver.UseUnscaledTime = true;
                _driver.Show(_runner);
            }

            _autoFailIndex = PickAutoFailIndex(_code.Length);
            _autoPressCount = 0;
            _autoPressTimer = AutoPressInterval;
            _runner.Start();
        }

        public override void Tick(float deltaSeconds)
        {
            if (IsResolved)
            {
                return;
            }

            _runner.Tick(deltaSeconds);
            if (!_runner.IsRunning)
            {
                return;
            }

            if (AutoPlay == AutoPlayMode.Off)
            {
                _poller.Poll(Press, null);
                return;
            }

            _autoPressTimer -= deltaSeconds;
            if (_autoPressTimer <= 0f)
            {
                _autoPressTimer = AutoPressInterval;
                AutoPress();
            }
        }

        public override void Abort()
        {
            if (_runner != null && _runner.IsRunning)
            {
                _runner.Abort();
            }

            IsResolved = true;
        }

        public override void End()
        {
            if (_runner != null)
            {
                _runner.InputAccepted -= HandleInputAccepted;
                _runner.Completed -= HandleCompleted;
            }

            if (_driver != null)
            {
                _driver.Hide();
                _driver.UseUnscaledTime = false;
                // An AI card's own collection, still playing, shows again.
                if (_player != null && _player.IsPlaying)
                {
                    _driver.Show(_player.CurrentRunner);
                }
            }

            if (_definition != null)
            {
                Object.Destroy(_definition);
                _definition = null;
            }
        }

        // The expected input, or a wrong one at the auto-fail point.
        private void AutoPress()
        {
            if (!(_runner.ExpectedInput is InputToken expected))
            {
                return;
            }

            Press(_autoPressCount == _autoFailIndex ? WrongInput(_inputMap, expected) : expected);
            _autoPressCount++;
        }

        private void Press(InputToken token)
        {
            _runner?.Press(token);
        }

        private void HandleInputAccepted(int setIndex, int inputIndex)
        {
            _runner.AddTotalTime(_secondsPerInput);
            RaiseInputCleared();
        }

        private void HandleCompleted(InputSetCompletionReport report)
        {
            IsResolved = true;
            Succeeded = !report.WasAborted && report.ClearedSets == report.TotalSets && report.TotalSets > 0;
        }
    }
}
