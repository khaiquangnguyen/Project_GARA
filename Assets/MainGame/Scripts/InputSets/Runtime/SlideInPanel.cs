using MoreMountains.Tools;
using UnityEngine;

namespace GARA.InputSets
{
    /// <summary>
    /// Slides a panel (e.g. an input minigame's background bar) in from an offset when shown and
    /// back out when hidden, instead of popping. Its authored local position is the shown one.
    /// Stays active until it has slid out, then deactivates itself. Used by the input-set and rhythm
    /// visual drivers on their background when present; without it they just toggle the object.
    /// </summary>
    public class SlideInPanel : MonoBehaviour
    {
        [Tooltip("Local offset from the shown position the panel slides in from and out to, e.g. (-20, 0, 0) for off the left side.")]
        [SerializeField]
        private Vector3 hiddenOffset = new Vector3(-20f, 0f, 0f);

        [SerializeField]
        [Min(0f)]
        private float slideInDuration = 0.35f;

        [SerializeField]
        [Min(0f)]
        private float slideOutDuration = 0.2f;

        [SerializeField]
        private MMTweenType slideInEase = new MMTweenType(MMTween.MMTweenCurve.EaseOutQuintic);

        [SerializeField]
        private MMTweenType slideOutEase = new MMTweenType(MMTween.MMTweenCurve.EaseInCubic);

        /// <summary>Slides on unscaled time (e.g. while a parry slows time).</summary>
        public bool UseUnscaledTime { get; set; }

        private Vector3 _shownPosition;
        private bool _initialized;
        private bool _isShowing;
        private float _progress; // 0 = hidden, 1 = shown

        private void Initialize()
        {
            if (_initialized)
            {
                return;
            }

            _shownPosition = transform.localPosition;
            _initialized = true;
        }

        private void Awake()
        {
            Initialize();
        }

        /// <summary>Slides in or out, or jumps straight there if <paramref name="instant"/>.</summary>
        public void SetVisible(bool visible, bool instant = false)
        {
            Initialize();
            _isShowing = visible;

            if (instant)
            {
                _progress = visible ? 1f : 0f;
                Apply();
                gameObject.SetActive(visible);
                return;
            }

            if (visible)
            {
                if (!gameObject.activeSelf)
                {
                    _progress = 0f;
                    Apply();
                    gameObject.SetActive(true);
                }
            }
            else if (!gameObject.activeInHierarchy)
            {
                // Can't animate while inactive in the hierarchy (e.g. scene teardown).
                _progress = 0f;
                Apply();
                gameObject.SetActive(false);
            }
        }

        private void Update()
        {
            var duration = _isShowing ? slideInDuration : slideOutDuration;
            var target = _isShowing ? 1f : 0f;
            _progress = duration > 0f ? Mathf.MoveTowards(_progress, target, (UseUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime) / duration) : target;
            Apply();

            if (!_isShowing && _progress <= 0f)
            {
                gameObject.SetActive(false);
            }
        }

        private void Apply()
        {
            // Eased per direction: sliding in eases toward the shown spot, sliding out away from it.
            var eased = _isShowing ? slideInEase.Evaluate(_progress) : 1f - slideOutEase.Evaluate(1f - _progress);
            transform.localPosition = Vector3.LerpUnclamped(_shownPosition + hiddenOffset, _shownPosition, eased);
        }
    }
}
