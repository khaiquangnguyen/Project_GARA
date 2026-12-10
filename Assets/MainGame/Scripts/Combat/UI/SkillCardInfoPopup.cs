using System.Collections.Generic;
using GARA.Characters;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GARA.Combat
{
    // One shared popup showing a name and description: a hovered card's, or a
    // hovered character's passive. On a card its bottom-left corner sits on
    // top of the card's centre; beside a character it sits on the side facing
    // the screen centre. Either way it's then shifted only as far as needed
    // to stay inside screenFraction of the camera view.
    public class SkillCardInfoPopup : MonoBehaviour
    {
        [Tooltip("Its bounds are the popup's extent (usually the backing sprite).")]
        [SerializeField] private SpriteRenderer extent;

        [SerializeField] private TMP_Text titleLabel;

        [SerializeField] private TMP_Text descriptionLabel;

        [Tooltip("Optional. Status names in the description get their icon and colour from here.")]
        [SerializeField] private StatusIconSet statusIcons;

        [Tooltip("Optional. Shown beside this popup while Shift is held, explaining each status the card names.")]
        [SerializeField] private StatusDetailsPopup statusDetails;

        [Tooltip("Added to where the bottom-left corner sits (the card's top centre), before keeping it on screen.")]
        [SerializeField] private Vector2 anchorOffset = new(0f, -0.1f);

        [Tooltip("Gap between a character and the popup beside it.")]
        [SerializeField] private float characterGap = 0.2f;

        [Tooltip("The popup stays inside this fraction of the screen, centred.")]
        [Range(0.1f, 1f)]
        [SerializeField] private float screenFraction = 0.9f;

        private object _owner;
        private SpriteRenderer _anchor;
        private Transform _follow;
        private Bounds _followBounds;
        private Camera _camera;
        private readonly List<StatusEffectKind> _kinds = new();

        // Starts hidden, unless a first Show is what woke it.
        private void Awake()
        {
            if (_owner == null)
            {
                gameObject.SetActive(false);
            }
        }

        // Whatever it's showing for (a card slot, a character), or null.
        public object Owner => _owner;

        // anchor: the card's frame; the popup follows its top edge.
        public void Show(SkillCardSlot owner, SkillCardDefinition card, SpriteRenderer anchor)
        {
            _anchor = anchor;
            _follow = null;
            var title = string.IsNullOrEmpty(card.displayName) ? card.name : card.displayName;
            Open(owner, title, card.description);
        }

        // Beside a character: bounds is its body in world space now; the
        // popup then follows follow, so the body's animation can't jitter it.
        public void Show(object owner, string title, string description, Transform follow, Bounds bounds)
        {
            _anchor = null;
            _follow = follow;
            _followBounds = new Bounds(bounds.center - follow.position, bounds.size);
            Open(owner, title, description);
        }

        private void Open(object owner, string title, string description)
        {
            _owner = owner;
            if (titleLabel != null)
            {
                titleLabel.text = title;
            }

            if (descriptionLabel != null)
            {
                if (statusIcons != null && statusIcons.textSprites != null)
                {
                    descriptionLabel.spriteAsset = statusIcons.textSprites;
                }

                descriptionLabel.text = StatusKeywords.Highlight(description, statusIcons);
                StatusKeywords.FindKinds(description, statusIcons, _kinds);
            }

            gameObject.SetActive(true);
            Place();
        }

        // Whether the world point is on this popup, or on its status details,
        // while it's showing.
        public bool Contains(Vector2 point)
        {
            if (_owner == null)
            {
                return false;
            }

            if (extent != null)
            {
                var bounds = extent.bounds;
                if (point.x >= bounds.min.x && point.x <= bounds.max.x && point.y >= bounds.min.y && point.y <= bounds.max.y)
                {
                    return true;
                }
            }

            return statusDetails != null && statusDetails.Contains(point);
        }

        // Only whoever is showing it can hide it.
        public void Hide(object owner)
        {
            if (owner == null || owner != _owner)
            {
                return;
            }

            _owner = null;
            _anchor = null;
            _follow = null;
            if (statusDetails != null)
            {
                statusDetails.Hide();
            }

            gameObject.SetActive(false);
        }

        private void LateUpdate()
        {
            Place();
            RefreshDetails();
        }

        private void RefreshDetails()
        {
            if (statusDetails == null || extent == null)
            {
                return;
            }

            var keyboard = Keyboard.current;
            var held = keyboard != null && keyboard.shiftKey.isPressed;
            if (held && _kinds.Count > 0)
            {
                statusDetails.Show(_kinds, extent.bounds);
            }
            else if (statusDetails.gameObject.activeSelf)
            {
                statusDetails.Hide();
            }
        }

        private void Place()
        {
            if (extent == null)
            {
                return;
            }

            var bounds = extent.bounds;
            Vector2 shift;
            var hasScreen = TryGetScreenRect(out var screen);
            if (_anchor != null)
            {
                var card = _anchor.bounds;
                var target = new Vector2(card.center.x, card.max.y) + anchorOffset;
                shift = target - (Vector2)bounds.min;
            }
            else if (_follow != null)
            {
                var body = _followBounds;
                body.center += _follow.position;
                var toRight = !hasScreen || body.center.x < screen.center.x;
                var x = toRight ? body.max.x + characterGap - bounds.min.x : body.min.x - characterGap - bounds.max.x;
                shift = new Vector2(x, body.center.y - bounds.center.y);
            }
            else
            {
                return;
            }

            if (hasScreen)
            {
                var min = (Vector2)bounds.min + shift;
                var max = (Vector2)bounds.max + shift;
                shift.x += Fit(min.x, max.x, screen.xMin, screen.xMax);
                shift.y += Fit(min.y, max.y, screen.yMin, screen.yMax);
            }

            transform.position += (Vector3)shift;
        }

        // How far to move [min, max] so it lies within [low, high].
        private static float Fit(float min, float max, float low, float high)
        {
            if (max > high)
            {
                return Mathf.Max(high - max, low - min);
            }

            return min < low ? low - min : 0f;
        }

        private bool TryGetScreenRect(out Rect rect)
        {
            rect = default;
            if (_camera == null)
            {
                _camera = Camera.main;
                if (_camera == null)
                {
                    return false;
                }
            }

            var margin = (1f - screenFraction) * 0.5f;
            var min = _camera.ViewportToWorldPoint(new Vector3(margin, margin, 0f));
            var max = _camera.ViewportToWorldPoint(new Vector3(1f - margin, 1f - margin, 0f));
            rect = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
            return true;
        }
    }
}
