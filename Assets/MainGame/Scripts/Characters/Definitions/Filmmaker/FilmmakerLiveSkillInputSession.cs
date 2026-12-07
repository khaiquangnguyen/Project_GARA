using System;
using System.Collections.Generic;
using GARA.SkillCards.QuickTime;

namespace GARA.Characters.Filmmaker
{
    // Runs one QTE per take; a hit plays that take on the spot, a miss
    // plays nothing. Scored by the share of QTEs hit.
    internal sealed class FilmmakerLiveSkillInputSession : ISequentialLiveSkillInputSession
    {
        private readonly QtePlayer _player;
        private readonly Qte _qte;
        private readonly bool _isPlayerControlled;
        private readonly FilmmakerSkillCard _card;
        private readonly SkillPerformanceTiering _tiering;

        private Action<SkillPerformance> _onCompleted;
        private QteRunner _runner;
        private int _hits;

        public event Action<SkillStep> StepPerformed;

        // Every take plays from where the first one did.
        public event Action<int, AttackAnimationSpec> StepStarting
        {
            add { }
            remove { }
        }

        public AttackAnimationSpec OpeningMove => _card.takes.Length > 0 && _card.takes[0].move != null ? _card.takes[0].move : _card.animationSpec;

        public FilmmakerLiveSkillInputSession(QtePlayer player, Qte qte, bool isPlayerControlled, FilmmakerSkillCard card, SkillPerformanceTiering tiering)
        {
            _player = player;
            _qte = qte;
            _isPlayerControlled = isPlayerControlled;
            _card = card;
            _tiering = tiering;
        }

        public void Begin(Action<SkillPerformance> onCompleted)
        {
            _onCompleted = onCompleted;
            if (_player == null || _card.takes.Length == 0)
            {
                Complete(SkillPerformance.Failed());
                return;
            }

            _player.Play(_qte, _card.takes.Length, _isPlayerControlled, OnInputEnded);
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
            if (!prompt.Hit || prompt.Index >= _card.takes.Length)
            {
                return;
            }

            _hits++;
            var take = _card.takes[prompt.Index];
            var effects = new List<ISkillEffect>();
            foreach (var effect in take.effects)
            {
                if (effect != null)
                {
                    effects.Add(effect);
                }
            }

            var move = take.move != null ? take.move : _card.animationSpec;
            StepPerformed?.Invoke(new SkillStep(move, PerformanceFor(null), effects, false, prompt.Index));
        }

        private void OnInputEnded(QteReport report)
        {
            if (_runner != null)
            {
                _runner.PromptResolved -= OnPromptResolved;
                _runner = null;
            }

            Complete(report.WasAborted ? SkillPerformance.Failed(report) : PerformanceFor(report));
        }

        private SkillPerformance PerformanceFor(QteReport report)
        {
            var score = (float)_hits / _card.takes.Length;
            return new SkillPerformance(score, _tiering.Evaluate(score), false, report);
        }

        private void Complete(SkillPerformance performance)
        {
            var onCompleted = _onCompleted;
            _onCompleted = null;
            onCompleted?.Invoke(performance);
        }
    }
}
