using System.Collections.Generic;
using GARA.Input;
using GARA.Rhythm;
using UnityEngine;

namespace GARA.Combat
{
    // Parry by playing the attack's fixed note sequence: any miss or stray
    // press fails it at once.
    internal sealed class InputSequenceParryReaction : ParryReaction
    {
        private readonly RhythmVisualDriver _driver;
        private readonly RhythmSequencePlayer _player;
        private readonly InputTokenMap _inputMap;
        private readonly IReadOnlyList<InputToken> _code;
        private readonly ParrySpec _spec;
        private readonly float _leadInSeconds;

        private RhythmSequenceDefinition _definition;
        private RhythmSequenceRunner _runner;
        private InputTokenPoller _poller;
        private bool _missed;
        private bool[] _autoPressed;
        private int _autoFailIndex;

        public InputSequenceParryReaction(RhythmVisualDriver driver, RhythmSequencePlayer player, IReadOnlyList<InputToken> code, ParrySpec spec, float leadInSeconds)
        {
            _driver = driver;
            _player = player;
            _inputMap = player != null ? player.InputMap : null;
            _code = code;
            _spec = spec;
            _leadInSeconds = leadInSeconds;
        }

        public override float MaxSeconds => _leadInSeconds + (_code.Count - 1) * _spec.SequenceNoteInterval + _spec.SequenceWindows.ok + _spec.SequenceTailOut;

        public override int InputCount => _code.Count;

        public override void Begin()
        {
            var notes = new RhythmNote[_code.Count];
            for (var i = 0; i < notes.Length; i++)
            {
                notes[i] = new RhythmNote
                {
                    input = _code[i],
                    kind = RhythmNoteKind.Tap,
                    time = i * _spec.SequenceNoteInterval
                };
            }

            _definition = RhythmSequenceDefinition.CreateRuntime(_leadInSeconds, _spec.SequenceTailOut, _spec.SequenceWindows, notes);
            _runner = new RhythmSequenceRunner(_definition);
            _runner.NoteJudged += HandleNoteJudged;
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

            _autoPressed = new bool[notes.Length];
            _autoFailIndex = PickAutoFailIndex(notes.Length);
            _runner.Start();
        }

        public override void Tick(float deltaSeconds)
        {
            if (IsResolved)
            {
                return;
            }

            if (AutoPlay == AutoPlayMode.Off)
            {
                _poller.Poll(Press, null);
            }

            _runner.Tick(deltaSeconds);
            if (AutoPlay != AutoPlayMode.Off && _runner.IsRunning)
            {
                AutoPress();
            }

            // The first miss or stray press ends it at once.
            if (_missed && _runner.IsRunning)
            {
                _runner.Abort();
            }
        }

        public override void Abort()
        {
            _missed = true;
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
                _runner.NoteJudged -= HandleNoteJudged;
                _runner.Completed -= HandleCompleted;
            }

            if (_driver != null)
            {
                _driver.Hide();
                _driver.UseUnscaledTime = false;
                // An AI rhythm card's own sequence, still playing, shows again.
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

        // Presses each note the moment its time arrives (well inside
        // Perfect), or a wrong input at the auto-fail note.
        private void AutoPress()
        {
            var notes = _definition.Notes;
            var leadIn = _definition.LeadIn;
            for (var i = 0; i < notes.Count && _runner.IsRunning; i++)
            {
                if (_autoPressed[i] || _runner.ElapsedTime < leadIn + notes[i].time)
                {
                    continue;
                }

                _autoPressed[i] = true;
                Press(i == _autoFailIndex ? WrongInput(_inputMap, notes[i].input) : notes[i].input);
            }
        }

        private void Press(InputToken token)
        {
            if (_runner == null)
            {
                return;
            }

            var strayBefore = _runner.StrayPresses;
            _runner.Press(token);
            if (_runner.StrayPresses > strayBefore)
            {
                _missed = true;
            }
        }

        private void HandleNoteJudged(RhythmNoteResult result)
        {
            if (!result.IsHit)
            {
                _missed = true;
                return;
            }

            if (!_missed)
            {
                RaiseInputCleared();
            }
        }

        private void HandleCompleted(RhythmCompletionReport report)
        {
            IsResolved = true;
            Succeeded = !_missed && !report.WasAborted && report.MissCount == 0 && report.StrayPresses == 0;
        }
    }
}
