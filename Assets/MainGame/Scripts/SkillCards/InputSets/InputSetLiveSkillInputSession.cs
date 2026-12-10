using System;
using System.Collections.Generic;
using GARA.Characters;
using GARA.InputSets;

namespace GARA.SkillCards.InputSets
{
    // Emits each step's move when its set finishes (or, holding moves, one
    // swing once the run ends on which all of them land), if one of its effects'
    // gates passes on that set (a move with no effects: if the set was
    // cleared); the finale likewise, gated on the whole run.
    internal class InputSetLiveSkillInputSession : ILiveSkillInputCues
    {
        private readonly InputSetCollectionPlayer _player;
        private readonly LiveInputSetSkillCard _card;
        private readonly InputSetStepEffect[] _finaleEffects;
        private readonly SkillPerformanceTiering _tiering;
        private readonly InputSetScoreModel _scoreModel;

        // Hold every set's move until the run ends (all sets done, or the
        // timer out), then play them in order, before the finale.
        private readonly bool _holdMoves;
        private readonly List<SkillStep> _heldSteps = new List<SkillStep>();

        private InputSetCollectionRunner _runner;

        public event Action<SkillStep> StepPerformed;

        public event Action<string> ClipCued;

        // The card's set-cleared clip cued last, so the next differs.
        private string _lastCuedClip;

        public event Action<int, AttackAnimationSpec> StepStarting;

        public AttackAnimationSpec OpeningMove => _card.OpeningMove;

        public InputSetLiveSkillInputSession(InputSetCollectionPlayer player, LiveInputSetSkillCard card, InputSetStepEffect[] finaleEffects, SkillPerformanceTiering tiering, InputSetScoreModel scoreModel, bool holdMoves)
        {
            _holdMoves = holdMoves;
            _player = player;
            _card = card;
            _finaleEffects = finaleEffects;
            _tiering = tiering;
            _scoreModel = scoreModel;
        }

        public void Begin(Action<SkillPerformance> onCompleted)
        {
            if (_player == null || _card.Collection == null)
            {
                onCompleted(SkillPerformance.Failed());
                return;
            }

            _player.Play(_card.Collection, report => Complete(report, onCompleted));
            _runner = _player.CurrentRunner;
            if (_runner != null)
            {
                _runner.SetStarted += OnSetStarted;
                _runner.SetFinished += OnSetFinished;
                // Play() starts the runner, so the first set is already up.
                if (_runner.IsRunning)
                {
                    OnSetStarted(_runner.CurrentSetIndex, _runner.CurrentAttempt);
                }
            }
        }

        private void OnSetStarted(int setIndex, int attempt)
        {
            // Held moves get into position when they play, not while the
            // sets are being input.
            if (attempt == 1 && !_holdMoves)
            {
                StepStarting?.Invoke(setIndex, _card.MoveFor(setIndex));
            }
        }

        public void Abort()
        {
            _player?.Abort();
        }

        private void OnSetFinished(InputSetResult result)
        {
            var step = _card.Steps[result.SetIndex];
            if (result.Outcome == InputSetOutcome.Cleared && _card.CuesClearedClips)
            {
                CueSetClearedClip(step.ClearedClip);
            }

            var move = _card.MoveFor(result.SetIndex);
            if (move == null)
            {
                return;
            }

            var stepReport = InputSetCompletionReport.ForSingleSet(result);
            var triggered = Triggered(step.effects, stepReport);
            if (triggered == null)
            {
                // A move with no effects is just animation: it plays on a
                // cleared set, unless moves are held for the run's end.
                var animationOnly = (step.effects == null || step.effects.Length == 0) && result.Outcome == InputSetOutcome.Cleared;
                if (!animationOnly || _holdMoves)
                {
                    return;
                }

                triggered = new List<ISkillEffect>();
            }

            _card.OnStepTriggered(result.SetIndex, triggered);
            var performed = new SkillStep(move, _card.BuildPerformance(stepReport, _tiering, _scoreModel), triggered, false, result.SetIndex);
            if (_holdMoves)
            {
                _heldSteps.Add(performed);
                return;
            }

            StepPerformed?.Invoke(performed);
        }

        private void Complete(InputSetCompletionReport report, Action<SkillPerformance> onCompleted)
        {
            if (_runner != null)
            {
                _runner.SetStarted -= OnSetStarted;
                _runner.SetFinished -= OnSetFinished;
                _runner = null;
            }

            var performance = _card.BuildPerformance(report, _tiering, _scoreModel);

            // The held moves play as one swing (the first's), every one of
            // them landing on its impact. An aborted run (the phase ended)
            // plays nothing it held.
            if (!report.WasAborted && _heldSteps.Count > 0)
            {
                var first = _heldSteps[0];
                StepPerformed?.Invoke(new SkillStep(first.animation, performance, null, false, first.index, volley: _heldSteps.ToArray()));
            }

            _heldSteps.Clear();
            var triggered = report.WasAborted ? null : Triggered(_finaleEffects, report);
            UnityEngine.Debug.Log($"[{nameof(InputSetLiveSkillInputSession)}] {_card.name}: {report.ClearedSets}/{report.TotalSets} cleared " +
                                  $"({report.FirstTryClears} first try) — {(triggered != null ? "finale" : "no finale")}");
            if (triggered != null)
            {
                StepPerformed?.Invoke(new SkillStep(_card.FinaleMove(), performance, triggered, true));
            }

            onCompleted(performance);
        }

        // The step's own clip if it has one; else one of the card's
        // set-cleared clips at random, never the one cued last (unless it's
        // the only one).
        private void CueSetClearedClip(string stepClip)
        {
            if (stepClip != null)
            {
                _lastCuedClip = stepClip;
                ClipCued?.Invoke(stepClip);
                return;
            }

            var clips = _card.SetClearedClips;
            if (clips == null || clips.Count == 0)
            {
                return;
            }

            var options = new List<string>();
            foreach (var clip in clips)
            {
                if (!string.IsNullOrEmpty(clip) && clip != _lastCuedClip)
                {
                    options.Add(clip);
                }
            }

            if (options.Count == 0)
            {
                options.Add(clips[0]);
            }

            _lastCuedClip = options[UnityEngine.Random.Range(0, options.Count)];
            ClipCued?.Invoke(_lastCuedClip);
        }

        // Null when none pass.
        private static List<ISkillEffect> Triggered(InputSetStepEffect[] effects, InputSetCompletionReport report)
        {
            if (effects == null)
            {
                return null;
            }

            List<ISkillEffect> triggered = null;
            foreach (var effect in effects)
            {
                if (effect != null && effect.IsTriggered(report))
                {
                    triggered ??= new List<ISkillEffect>();
                    triggered.Add(effect);
                }
            }

            return triggered;
        }
    }

    // Each step's move waits for the last one's to finish instead of
    // cutting it off.
    internal sealed class SequentialInputSetLiveSkillInputSession : InputSetLiveSkillInputSession, ISequentialLiveSkillInputSession
    {
        public SequentialInputSetLiveSkillInputSession(InputSetCollectionPlayer player, LiveInputSetSkillCard card, InputSetStepEffect[] finaleEffects, SkillPerformanceTiering tiering, InputSetScoreModel scoreModel, bool holdMoves)
            : base(player, card, finaleEffects, tiering, scoreModel, holdMoves)
        {
        }
    }
}
