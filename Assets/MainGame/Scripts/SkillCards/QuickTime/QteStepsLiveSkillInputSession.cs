using System;
using GARA.Characters;

namespace GARA.SkillCards.QuickTime
{
    // Plays a card's QteSteps: one QTE per step; a hit plays that step on the
    // spot, a miss plays nothing; the finale plays only if every QTE hits.
    // Scored by the share of QTEs hit.
    public sealed class QteStepsLiveSkillInputSession : ISequentialLiveSkillInputSession
    {
        private readonly QtePlayer _player;
        private readonly Qte _qte;
        private readonly bool _isPlayerControlled;
        private readonly QteSteps _steps;

        private Action<SkillPerformance> _onCompleted;
        private QteRunner _runner;

        public event Action<SkillStep> StepPerformed;

        // Every step plays from where the first one did.
        public event Action<int, AttackAnimationSpec> StepStarting
        {
            add { }
            remove { }
        }

        public AttackAnimationSpec OpeningMove
        {
            get
            {
                foreach (var step in _steps.steps)
                {
                    if (step.HasValue && step.Value.animation != null)
                    {
                        return step.Value.animation;
                    }
                }

                return null;
            }
        }

        public QteStepsLiveSkillInputSession(QtePlayer player, Qte qte, bool isPlayerControlled, QteSteps steps)
        {
            _player = player;
            _qte = qte;
            _isPlayerControlled = isPlayerControlled;
            _steps = steps;
        }

        public void Begin(Action<SkillPerformance> onCompleted)
        {
            _onCompleted = onCompleted;
            if (_player == null || _steps.steps.Count == 0)
            {
                Complete(SkillPerformance.Failed());
                return;
            }

            _player.Play(_qte, _steps.steps.Count, _isPlayerControlled, OnInputEnded);
            _runner = _player.CurrentRunner;
            _runner.PromptResolved += OnPromptResolved;
        }

        public void Abort()
        {
            // Fires OnInputEnded with an aborted report.
            _player?.Abort();
        }

        private void OnPromptResolved(QtePrompt prompt)
        {
            if (prompt.Hit && prompt.Index < _steps.steps.Count && _steps.steps[prompt.Index] is { } step)
            {
                StepPerformed?.Invoke(step);
            }
        }

        private void OnInputEnded(QteReport report)
        {
            if (_runner != null)
            {
                _runner.PromptResolved -= OnPromptResolved;
                _runner = null;
            }

            if (report.WasAborted)
            {
                Complete(SkillPerformance.Failed(report));
                return;
            }

            if (report.AllHit && _steps.finale is { } finale)
            {
                StepPerformed?.Invoke(finale);
            }

            var score = (float)report.Hits / report.Count;
            Complete(new SkillPerformance(score, SkillPerformanceTiering.Default.Evaluate(score), false, report));
        }

        private void Complete(SkillPerformance performance)
        {
            var onCompleted = _onCompleted;
            _onCompleted = null;
            onCompleted?.Invoke(performance);
        }
    }
}
