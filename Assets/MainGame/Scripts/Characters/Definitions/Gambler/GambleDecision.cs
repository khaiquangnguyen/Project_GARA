using System;
using System.Collections;
using UnityEngine;

namespace GARA.Characters.Gambler
{
    // One Gambler decision: a timer bar drains while the player takes presses
    // (more) until they stand, it runs out, or nothing more can be taken.
    // It holds while the card's moves are playing. Alternating left/right
    // puts time back, up to full. The AI decides on
    // its own, one press per think.
    internal sealed class GambleDecision
    {
        private readonly GambleDecisionInput _input;
        private readonly MonoBehaviour _runner;
        private readonly bool _isPlayerControlled;
        private readonly GamblerSkillCard _card;
        private readonly Func<bool> _isPerforming;

        private Coroutine _loop;

        public GambleDecision(GambleDecisionInput input, MonoBehaviour runner, bool isPlayerControlled, GamblerSkillCard card, Func<bool> isPerforming)
        {
            _input = input;
            _runner = runner;
            _isPlayerControlled = isPlayerControlled;
            _card = card;
            _isPerforming = isPerforming;
        }

        public MonoBehaviour Runner => _runner;

        public GambleDecisionInput Input => _input;

        // Calls press per press taken, then stood once it's over.
        public void Run(Func<bool> canPress, Func<bool> aiPresses, Action press, Action stood)
        {
            Stop();
            _loop = _runner.StartCoroutine(Loop(canPress, aiPresses, press, stood));
        }

        // Ends the decision without calling stood.
        public void Stop()
        {
            if (_loop == null)
            {
                return;
            }

            _runner.StopCoroutine(_loop);
            _loop = null;
            End();
        }

        private IEnumerator Loop(Func<bool> canPress, Func<bool> aiPresses, Action press, Action stood)
        {
            var secondsLeft = _card.decisionSeconds;
            var lastSide = 0;
            var aiWait = _input.aiThinkSeconds;
            if (_isPlayerControlled)
            {
                _input.Enable();

                // Skips the frame of the press that played the card.
                yield return null;
            }

            while (canPress())
            {
                GambleEvents.RaiseDecisionChanged(_card, secondsLeft / _card.decisionSeconds, _isPlayerControlled);
                yield return null;
                if (!_isPlayerControlled)
                {
                    aiWait -= Time.deltaTime;
                    if (aiWait > 0f)
                    {
                        continue;
                    }

                    if (!aiPresses())
                    {
                        break;
                    }

                    press();
                    aiWait = _input.aiThinkSeconds;
                    continue;
                }

                if (_input.stand.WasPressedThisFrame())
                {
                    break;
                }

                if (_input.more.WasPressedThisFrame())
                {
                    press();
                    if (_card.refillTimerOnPress)
                    {
                        secondsLeft = _card.decisionSeconds;
                    }

                    continue;
                }

                var side = _input.left.WasPressedThisFrame() ? -1 : _input.right.WasPressedThisFrame() ? 1 : 0;
                if (side != 0 && side != lastSide)
                {
                    if (lastSide != 0)
                    {
                        secondsLeft = Mathf.Min(_card.decisionSeconds, secondsLeft + _input.secondsPerSwitch);
                    }

                    lastSide = side;
                }

                // Holds while the last press's moves play out.
                if (!_isPerforming())
                {
                    secondsLeft -= Time.deltaTime;
                }

                if (secondsLeft <= 0f)
                {
                    break;
                }
            }

            _loop = null;
            End();
            stood();
        }

        private void End()
        {
            if (_isPlayerControlled)
            {
                _input.Disable();
            }

            GambleEvents.RaiseDecisionEnded(_card);
        }
    }
}
