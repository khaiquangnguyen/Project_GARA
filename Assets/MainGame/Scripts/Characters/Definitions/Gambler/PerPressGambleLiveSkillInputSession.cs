using System;
using System.Collections.Generic;
using GARA.Characters;

namespace GARA.Characters.Gambler
{
    // Runs the decision; each press plays the card's move on the spot with
    // one press of its IPerPressGame, landing the roll effects if it landed
    // and whiffing if not. Coins come out of the purse per the card
    // (spendsSlotCoins, coinsPerWhiff).
    internal sealed class PerPressGambleLiveSkillInputSession : ISequentialLiveSkillInputSession
    {
        private static readonly IGambleRandom Rng = new UnityGambleRandom();

        private readonly GambleDecision _decision;
        private readonly PerPressGambleSkillCard _card;
        private readonly IPerPressGame _game;
        private readonly SkillPerformanceTiering _tiering;
        private readonly SlotMachineState _purse;
        private readonly List<bool> _landed = new List<bool>();

        private Action<SkillPerformance> _onCompleted;

        public event Action<SkillStep> StepPerformed;

        // Every press plays from where the first one did.
        public event Action<int, AttackAnimationSpec> StepStarting
        {
            add { }
            remove { }
        }

        public AttackAnimationSpec OpeningMove => _card.animationSpec;

        public PerPressGambleLiveSkillInputSession(GambleDecision decision, PerPressGambleSkillCard card, SkillPerformanceTiering tiering, SlotMachineState purse)
        {
            _decision = decision;
            _card = card;
            _game = card.game as IPerPressGame;
            _tiering = tiering;
            _purse = purse;
        }

        public void Begin(Action<SkillPerformance> onCompleted)
        {
            _onCompleted = onCompleted;
            if (_game == null || _decision.Runner == null)
            {
                Complete(SkillPerformance.Failed());
                return;
            }

            _decision.Run(CanPress, () => UnityEngine.Random.value < _decision.Input.aiPressChance, TakePress, Stop);
        }

        public void Abort()
        {
            _decision.Stop();
            Complete(SkillPerformance.Failed(new GambleReport(OutcomeSoFar())));
        }

        private bool CanPress()
        {
            if (!UnderCap())
            {
                return false;
            }

            if (_card.stopsOnLanded && _landed.Count > 0 && _landed[_landed.Count - 1])
            {
                return false;
            }

            return !_card.spendsSlotCoins || (_purse != null && _purse.Coins > 0);
        }

        private bool UnderCap()
        {
            var max = _card.MaxPressesFor(_game);
            return max <= 0 || _landed.Count < max;
        }

        // One press fires the card's burst; each shot strikes on its own.
        private void TakePress()
        {
            if (_card.spendsSlotCoins)
            {
                _purse?.AddCoins(-1);
            }

            for (var shot = 0; shot < _card.burst && UnderCap(); shot++)
            {
                Shoot();
                if (_card.stopsOnLanded && _landed[_landed.Count - 1])
                {
                    break;
                }
            }
        }

        private void Shoot()
        {
            _landed.Add(_game.RollPress(_landed, Rng));
            var press = _landed.Count - 1;
            if (!_landed[press] && _card.coinsPerWhiff > 0)
            {
                _purse?.AddCoins(-_card.coinsPerWhiff);
            }

            var outcome = OutcomeSoFar();
            GambleEvents.RaiseRolled(_card, outcome);
            var performance = PerformanceFor(outcome);
            var effects = PressEffects(outcome, performance, press, _landed[press]);
            StepPerformed?.Invoke(new SkillStep(_card.animationSpec, performance, effects, false, press, effects.Count == 0));
        }

        private void Stop()
        {
            var outcome = OutcomeSoFar();
            GambleEvents.RaiseRolled(_card, outcome);
            Complete(PerformanceFor(outcome));
        }

        private List<ISkillEffect> PressEffects(GambleOutcome outcome, SkillPerformance performance, int press, bool landed)
        {
            var effects = new List<ISkillEffect>();
            foreach (var effect in _card.rollEffects)
            {
                var pressEffect = effect != null && effect.IsTriggered(outcome, performance) ? effect.ForPress(press, landed) : null;
                if (pressEffect != null)
                {
                    effects.Add(pressEffect);
                }
            }

            return effects;
        }

        private GambleOutcome OutcomeSoFar()
        {
            return _game.OutcomeOf(_landed.ToArray());
        }

        private SkillPerformance PerformanceFor(GambleOutcome outcome)
        {
            var score = outcome.Significance;
            return new SkillPerformance(score, _tiering.Evaluate(score), false, new GambleReport(outcome));
        }

        private void Complete(SkillPerformance performance)
        {
            var onCompleted = _onCompleted;
            _onCompleted = null;
            onCompleted?.Invoke(performance);
        }
    }
}
