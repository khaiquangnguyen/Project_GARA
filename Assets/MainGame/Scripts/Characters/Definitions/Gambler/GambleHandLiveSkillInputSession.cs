using System;
using System.Collections;
using System.Collections.Generic;
using GARA.Characters;
using UnityEngine;

namespace GARA.Characters.Gambler
{
    // Deals the card's hand, then runs the decision: each press changes the
    // hand until the player stands. The card's move then plays once per
    // strike (GamblerSkillCard.StrikesFor) with the effects the final hand
    // triggered.
    internal sealed class GambleHandLiveSkillInputSession : ISequentialLiveSkillInputSession
    {
        private static readonly IGambleRandom Rng = new UnityGambleRandom();

        private readonly GambleDecision _decision;
        private readonly GamblerSkillCard _card;
        private readonly IHandGame _game;
        private readonly SkillPerformanceTiering _tiering;
        private readonly float _revealSeconds;

        private Action<SkillPerformance> _onCompleted;
        private Coroutine _strikes;
        private MonoBehaviour _runner;
        private GambleOutcome _hand;
        private SkillPerformance _performance;

        public event Action<SkillStep> StepPerformed;

        // Every strike plays from where the first one did.
        public event Action<int, AttackAnimationSpec> StepStarting
        {
            add { }
            remove { }
        }

        public AttackAnimationSpec OpeningMove => _card.animationSpec;

        public GambleHandLiveSkillInputSession(GambleDecision decision, GamblerSkillCard card, SkillPerformanceTiering tiering, float revealSeconds)
        {
            _decision = decision;
            _card = card;
            _game = card.game as IHandGame;
            _tiering = tiering;
            _revealSeconds = card.showOutcome ? revealSeconds : 0f;
        }

        public void Begin(Action<SkillPerformance> onCompleted)
        {
            _onCompleted = onCompleted;
            _runner = _decision.Runner;
            if (_game == null || _runner == null)
            {
                Complete(SkillPerformance.Failed());
                return;
            }

            _hand = _game.Deal(Rng);
            GambleEvents.RaiseRolled(_card, _hand);
            _decision.Run(() => _game.CanPress(_hand), () => _game.AiPresses(_hand), TakePress, Stand);
        }

        public void Abort()
        {
            _decision.Stop();
            if (_strikes != null)
            {
                _runner.StopCoroutine(_strikes);
                _strikes = null;
            }

            Complete(SkillPerformance.Failed(new GambleReport(_hand)));
        }

        private void TakePress()
        {
            _hand = _game.Press(_hand, Rng);
            GambleEvents.RaiseRolled(_card, _hand);
        }

        private void Stand()
        {
            var score = _hand.Significance;
            _performance = new SkillPerformance(score, _tiering.Evaluate(score), false, new GambleReport(_hand));
            var triggered = Triggered(_hand, _performance);
            var strikes = triggered != null ? _card.StrikesFor(_hand) : 0;
            Debug.Log($"[{nameof(GambleHandLiveSkillInputSession)}] {_card.name}: {_hand} — {strikes} strike(s)");
            if (strikes <= 1 && _revealSeconds <= 0f)
            {
                if (strikes == 1)
                {
                    Strike(triggered, 0);
                }

                Complete(_performance);
                return;
            }

            _strikes = _runner.StartCoroutine(StrikeRepeatedly(triggered, strikes));
        }

        // Shows the final hand first, then strikes.
        private IEnumerator StrikeRepeatedly(IReadOnlyList<ISkillEffect> triggered, int strikes)
        {
            if (_revealSeconds > 0f)
            {
                yield return new WaitForSeconds(_revealSeconds);
            }

            for (var index = 0; index < strikes; index++)
            {
                if (index > 0)
                {
                    yield return new WaitForSeconds(_card.SecondsBetweenStrikes);
                }

                Strike(triggered, index);
            }

            _strikes = null;
            Complete(_performance);
        }

        private void Strike(IReadOnlyList<ISkillEffect> triggered, int index)
        {
            var effects = new List<ISkillEffect>(triggered.Count);
            foreach (var effect in triggered)
            {
                effects.Add(effect is GambleEffect gamble ? gamble.ForStrike(index) : effect);
            }

            StepPerformed?.Invoke(new SkillStep(_card.animationSpec, _performance, effects, false, index));
        }

        private void Complete(SkillPerformance performance)
        {
            var onCompleted = _onCompleted;
            _onCompleted = null;
            onCompleted?.Invoke(performance);
        }

        // Null when none pass.
        private List<ISkillEffect> Triggered(GambleOutcome outcome, SkillPerformance performance)
        {
            List<ISkillEffect> triggered = null;
            foreach (var effect in _card.rollEffects)
            {
                if (effect != null && effect.IsTriggered(outcome, performance))
                {
                    triggered ??= new List<ISkillEffect>();
                    triggered.Add(effect);
                }
            }

            return triggered;
        }
    }
}
