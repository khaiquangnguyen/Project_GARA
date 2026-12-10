using System;
using MoreMountains.Feedbacks;
using UnityEngine;

namespace GARA.InputSets
{
    /// <summary>
    /// A bar showing how much of a time limit is left: shrinks its fill along local X and tints it.
    /// The fill should pivot on the edge the bar drains toward — either through its sprite's pivot or
    /// by making it a parent placed on that edge with the sprite as its child. An optional edge marker
    /// rides the fill's moving end. Colors come from the driver's <see cref="InputSetVisualSpec"/>.
    /// Optional appear / disappear feedbacks animate it in and out (e.g. an MMF_Position on a child
    /// holding the visuals); the view stays active until the disappear feedback has finished.
    /// </summary>
    public class InputSetTimerView : MonoBehaviour
    {
        [Tooltip("Child scaled along X from 0 (out of time) to its authored scale (full).")]
        [SerializeField]
        private Transform fill;

        [Tooltip("Tinted with the timer color. Defaults to the first SpriteRenderer on the fill or its children.")]
        [SerializeField]
        private SpriteRenderer fillRenderer;

        [Tooltip("Optional. Sibling of the fill, authored where the fill's moving end sits when full; slides to the fill's pivot as time runs out.")]
        [SerializeField]
        private Transform edge;

        [Tooltip("Optional. Played each time the timer turns visible. Should animate a child, not this object, so the hidden / shown positions stay put.")]
        [SerializeField]
        private MMF_Player appearFeedback;

        [Tooltip("Optional. Played when the timer is hidden; the timer is disabled once it finishes. Without it the timer disappears at once.")]
        [SerializeField]
        private MMF_Player disappearFeedback;

        private Vector3 _fullScale;
        private Vector3 _edgeFullPosition;
        private bool _isDisappearing;

        /// <summary>Raised as the timer starts showing (true) or starts leaving (false).</summary>
        public event Action<bool> ShownChanged;

        /// <summary>On screen or appearing; false once it has started to disappear.</summary>
        public bool IsShown => gameObject.activeSelf && !_isDisappearing;

        private void Awake()
        {
            if (fill == null)
            {
                throw new InvalidOperationException($"{nameof(InputSetTimerView)} on '{name}' has no fill assigned.");
            }

            if (fillRenderer == null)
            {
                fillRenderer = fill.GetComponentInChildren<SpriteRenderer>();
            }

            _fullScale = fill.localScale;
            if (edge != null)
            {
                _edgeFullPosition = edge.localPosition;
            }
        }

        /// <summary>Runs the appear / disappear feedbacks on unscaled time (true) or their own settings (false).</summary>
        public void SetUnscaledTime(bool unscaled)
        {
            foreach (var feedback in new[] { appearFeedback, disappearFeedback })
            {
                if (feedback != null)
                {
                    feedback.ForceTimescaleMode = unscaled;
                    feedback.ForcedTimescaleMode = TimescaleModes.Unscaled;
                }
            }
        }

        /// <summary><paramref name="normalizedRemaining"/>: 1 = full, 0 = out of time.</summary>
        public void SetFill(float normalizedRemaining, Color color)
        {
            var t = Mathf.Clamp01(normalizedRemaining);
            fill.localScale = new Vector3(_fullScale.x * t, _fullScale.y, _fullScale.z);

            if (edge != null)
            {
                var emptyPosition = new Vector3(fill.localPosition.x, _edgeFullPosition.y, _edgeFullPosition.z);
                edge.localPosition = Vector3.LerpUnclamped(emptyPosition, _edgeFullPosition, t);
            }

            if (fillRenderer != null)
            {
                fillRenderer.color = color;
            }
        }

        /// <summary>Shows or hides the timer, through its appear / disappear feedbacks unless <paramref name="instant"/>.</summary>
        public void SetVisible(bool visible, bool instant = false)
        {
            if (visible)
            {
                Show(instant);
            }
            else
            {
                Hide(instant);
            }
        }

        private void Show(bool instant)
        {
            var wasShown = gameObject.activeSelf && !_isDisappearing;
            if (wasShown)
            {
                return;
            }

            gameObject.SetActive(true);
            _isDisappearing = false;
            Stop(disappearFeedback);
            if (!instant && appearFeedback != null && gameObject.activeInHierarchy)
            {
                appearFeedback.PlayFeedbacks();
            }

            ShownChanged?.Invoke(true);
        }

        private void Hide(bool instant)
        {
            if (!gameObject.activeSelf)
            {
                return;
            }

            Stop(appearFeedback);
            // Inactive in the hierarchy (e.g. scene teardown), a feedback couldn't start its coroutines.
            if (instant || disappearFeedback == null || !gameObject.activeInHierarchy)
            {
                var wasShown = !_isDisappearing;
                _isDisappearing = false;
                Stop(disappearFeedback);
                gameObject.SetActive(false);
                if (wasShown)
                {
                    ShownChanged?.Invoke(false);
                }

                return;
            }

            if (_isDisappearing)
            {
                return;
            }

            _isDisappearing = true;
            disappearFeedback.PlayFeedbacks();
            ShownChanged?.Invoke(false);
        }

        private void Update()
        {
            if (_isDisappearing && !disappearFeedback.IsPlaying)
            {
                _isDisappearing = false;
                gameObject.SetActive(false);
            }
        }

        // Not gated on IsPlaying: a stopped tween must release its coroutine before the next play.
        private static void Stop(MMF_Player feedback)
        {
            if (feedback != null)
            {
                feedback.StopFeedbacks();
            }
        }
    }
}
