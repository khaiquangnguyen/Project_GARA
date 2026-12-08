using System;
using System.Collections;
using GARA.Characters;
using GARA.InputSets;
using UnityEngine;

namespace GARA.SkillCards.InputSets
{
    // Adapts one InputSetCollectionPlayer run to ISkillInputSession. Begin/
    // Abort just forward to the player; InputSetCollectionPlayer.Abort()
    // already delivers a real (WasAborted = true) InputSetCompletionReport
    // through the same onCompleted callback Play() was given, so no
    // separate SkillPerformance.Failed() synthesis is needed here.
    // A finished (not aborted) run holds for ActionDelay before reporting,
    // so the action doesn't start the instant the last input lands.
    public sealed class InputSetSkillInputSession : ISkillInputSession
    {
        private const float ActionDelay = 0.3f;

        private readonly InputSetSkillCard _card;
        private readonly InputSetCollectionPlayer _player;
        private Coroutine _pendingCompletion;
        private Action _deliverPending;

        public InputSetSkillInputSession(InputSetSkillCard card, InputSetCollectionPlayer player)
        {
            _card = card;
            _player = player;
        }

        public void Begin(Action<SkillPerformance> onCompleted)
        {
            if (_player == null)
            {
                onCompleted?.Invoke(SkillPerformance.Failed());
                return;
            }

            _player.Play(_card.SetCollection, report =>
            {
                var performance = _card.BuildPerformance(report);
                if (report.WasAborted || !_player.isActiveAndEnabled)
                {
                    onCompleted?.Invoke(performance);
                    return;
                }

                _pendingCompletion = _player.StartCoroutine(CompleteAfterDelay(performance, onCompleted));
            });
        }

        // Aborted during the delay, the run already finished: report it now
        // instead of dropping it, as it would have been reported without the delay.
        public void Abort()
        {
            if (_pendingCompletion != null)
            {
                _player.StopCoroutine(_pendingCompletion);
                _pendingCompletion = null;
                var deliver = _deliverPending;
                _deliverPending = null;
                deliver?.Invoke();
                return;
            }

            _player?.Abort();
        }

        private IEnumerator CompleteAfterDelay(SkillPerformance performance, Action<SkillPerformance> onCompleted)
        {
            _deliverPending = () => onCompleted?.Invoke(performance);
            yield return new WaitForSeconds(ActionDelay);
            _pendingCompletion = null;
            var deliver = _deliverPending;
            _deliverPending = null;
            deliver?.Invoke();
        }
    }
}
