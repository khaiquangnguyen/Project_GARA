using GARA.Characters;
using MoreMountains.Feedbacks;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GARA.Combat
{
    // One combat skill slot. Its SpriteRenderer is the icon area: size and
    // scale set the bounds, its sorting sets the layer. The card's icon is fit
    // inside it; a card without one shows placeholderIcon and its name. With a
    // frame, hovering plays the lift feedback on the content and leaving plays
    // the drop one; without a frame, selection shows the area in
    // highlightColor instead.
    [RequireComponent(typeof(SpriteRenderer))]
    public class SkillCardSlot : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer area;

        [Tooltip("The frame is shown in this color while the slot is selected.")]
        [SerializeField] private Color highlightColor = new(0f, 1f, 0f, 0.5f);

        [Tooltip("Optional. Shown for a card with no icon, under its name.")]
        [SerializeField] private Sprite placeholderIcon;

        [SerializeField] private Color placeholderNameColor = Color.white;

        [Header("Frame (optional)")]
        [Tooltip("Card frame behind the icon; hidden while the slot is empty.")]
        [SerializeField] private SpriteRenderer frame;

        [SerializeField] private Sprite usableFrame;

        [Tooltip("Shown while the card can't be played (e.g. not enough MP).")]
        [SerializeField] private Sprite unusableFrame;

        [Tooltip("What the lift moves: frame, cost, icon and name live under it. Empty uses this transform.")]
        [SerializeField] private Transform content;

        [Tooltip("Played when the mouse starts hovering — e.g. a position feedback raising the content.")]
        [SerializeField] private MMF_Player liftFeedback;

        [Tooltip("Played when the mouse stops hovering — e.g. a position feedback lowering the content back.")]
        [SerializeField] private MMF_Player dropFeedback;

        [Tooltip("Trimmed off each side of the frame for hover, so neighbouring cards' overlap lifts only one.")]
        [SerializeField] private float hoverInset = 0.09f;

        [Tooltip("Optional. Shows the card's MP cost.")]
        [SerializeField] private TMP_Text costLabel;

        private SpriteRenderer _icon;
        private TextMeshPro _name;
        private float _contentRestY;
        private Camera _camera;
        private bool _isLifted;

        // Icon and name draw above both the area and the frame.
        private int ContentOrder => Mathf.Max(area.sortingOrder, frame != null ? frame.sortingOrder : int.MinValue) + 1;

        private void Reset()
        {
            area = GetComponent<SpriteRenderer>();
        }

        private void Awake()
        {
            if (area == null)
            {
                area = GetComponent<SpriteRenderer>();
            }

            area.enabled = false;
            if (content == null)
            {
                content = transform;
            }

            _contentRestY = content.position.y;
            SetFrameVisible(false);
        }

        public void Show(SkillCardDefinition card)
        {
            Show(card, true);
        }

        public void Show(SkillCardDefinition card, bool usable)
        {
            if (card == null)
            {
                Clear();
                return;
            }

            var hasIcon = card.icon != null;
            ShowIcon(hasIcon ? card.icon : placeholderIcon);
            ShowName(hasIcon ? null : string.IsNullOrEmpty(card.displayName) ? card.name : card.displayName);

            if (costLabel != null)
            {
                costLabel.text = card.mpCost.ToString();
            }

            SetFrameVisible(true);
            SetUsable(usable);
        }

        public void SetUsable(bool usable)
        {
            if (frame != null)
            {
                frame.sprite = usable || unusableFrame == null ? usableFrame : unusableFrame;
            }
        }

        private void ShowIcon(Sprite sprite)
        {
            if (sprite == null)
            {
                if (_icon != null)
                {
                    _icon.enabled = false;
                }

                return;
            }

            if (_icon == null)
            {
                _icon = new GameObject("Icon").AddComponent<SpriteRenderer>();
                _icon.transform.SetParent(content, false);
            }

            _icon.sprite = sprite;
            _icon.sortingLayerID = area.sortingLayerID;
            _icon.sortingOrder = ContentOrder;
            _icon.enabled = true;
            FitToArea(sprite.bounds);
        }

        public void SetHighlighted(bool highlighted)
        {
            if (frame == null)
            {
                area.color = highlightColor;
                area.enabled = highlighted;
            }
        }

        private void Update()
        {
            if (frame == null)
            {
                return;
            }

            var lifted = frame.enabled && IsHovered();
            if (lifted == _isLifted)
            {
                return;
            }

            _isLifted = lifted;
            var stopping = lifted ? dropFeedback : liftFeedback;
            var playing = lifted ? liftFeedback : dropFeedback;
            if (stopping != null)
            {
                stopping.StopFeedbacks();
            }

            if (playing != null)
            {
                playing.PlayFeedbacks();
            }
        }

        // Tested against the frame's current rect stretched down to its resting
        // one, so a lifted card can't flicker off under the pointer.
        private bool IsHovered()
        {
            var mouse = Mouse.current;
            if (mouse == null)
            {
                return false;
            }

            if (_camera == null)
            {
                _camera = Camera.main;
                if (_camera == null)
                {
                    return false;
                }
            }

            var bounds = frame.bounds;
            var raised = content.position.y - _contentRestY;
            if (raised > 0f)
            {
                bounds.min -= Vector3.up * raised;
            }

            var point = _camera.ScreenToWorldPoint(mouse.position.ReadValue());
            return point.x >= bounds.min.x + hoverInset && point.x <= bounds.max.x - hoverInset
                && point.y >= bounds.min.y && point.y <= bounds.max.y;
        }

        private void SetFrameVisible(bool visible)
        {
            if (frame != null)
            {
                frame.enabled = visible;
            }

            if (costLabel != null)
            {
                costLabel.enabled = visible;
            }
        }

        // Null hides it.
        private void ShowName(string text)
        {
            if (text == null)
            {
                if (_name != null)
                {
                    _name.enabled = false;
                }

                return;
            }

            if (_name == null)
            {
                _name = new GameObject("Name").AddComponent<TextMeshPro>();
                _name.transform.SetParent(content, false);
                _name.alignment = TextAlignmentOptions.Center;
                _name.enableAutoSizing = true;
                _name.fontSizeMin = 0.5f;
                _name.fontSizeMax = 8f;
                _name.fontStyle = FontStyles.Bold;
                _name.outlineWidth = 0.2f;
                _name.outlineColor = Color.black;
            }

            var target = AreaBounds();
            _name.rectTransform.sizeDelta = target.size * 0.9f;
            _name.transform.localPosition = target.center;
            _name.sortingLayerID = area.sortingLayerID;
            _name.sortingOrder = ContentOrder + 1;
            _name.color = placeholderNameColor;
            _name.text = text;
            _name.enabled = true;
        }

        public void Clear()
        {
            if (_icon != null)
            {
                _icon.enabled = false;
            }

            if (_name != null)
            {
                _name.enabled = false;
            }

            SetFrameVisible(false);
        }

        // Uniform scale so the icon fits the frame, in this transform's
        // local space.
        private void FitToArea(Bounds bounds)
        {
            var target = AreaBounds();
            var scale = Mathf.Min(
                bounds.size.x > 0f ? target.size.x / bounds.size.x : 1f,
                bounds.size.y > 0f ? target.size.y / bounds.size.y : 1f);
            _icon.transform.localScale = Vector3.one * scale;
            _icon.transform.localPosition = new Vector3(
                target.center.x - bounds.center.x * scale,
                target.center.y - bounds.center.y * scale,
                0f);
        }

        // From the sprite rather than the renderer, which is disabled.
        private Bounds AreaBounds()
        {
            var sprite = area.sprite;
            if (sprite == null)
            {
                return new Bounds(Vector3.zero, Vector3.one);
            }

            if (area.drawMode == SpriteDrawMode.Simple)
            {
                return sprite.bounds;
            }

            var pivot = sprite.pivot / sprite.rect.size;
            var center = (new Vector2(0.5f, 0.5f) - pivot) * area.size;
            return new Bounds(center, area.size);
        }
    }
}
