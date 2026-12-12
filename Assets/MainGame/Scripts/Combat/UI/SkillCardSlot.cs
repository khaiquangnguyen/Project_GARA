using System;
using System.Collections;
using GARA.Characters;
using GARA.InputSets;
using MoreMountains.Feedbacks;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace GARA.Combat
{
    // One combat skill slot. Its SpriteRenderer is the icon area: size and
    // scale set the bounds, its sorting sets the layer. The card's icon is drawn
    // at its own size, its pivot on the content's origin; a card without one
    // shows sharedArt, or placeholderIcon (fit to the area) and its name.
    // Hovering only reports HoverEntered: the owner turns it into a selection,
    // the same one A/D and the arrows make, and selection drives every effect.
    // A popup another card or character is showing covers the cards under it.
    // IsPointerOver lets the owner drop a hover selection once the pointer
    // leaves the card and its popup.
    // With a frame, being selected plays the lift feedback on the content and
    // losing it plays the drop one; without a frame, selection shows the area
    // in highlightColor instead. Optional extras on the frame: a glow behind it
    // while selected, and an animated outline around it while its card is
    // being played (picked, targeting, performing). An optional shared info
    // popup shows the card's text while it's selected but not being played.
    [RequireComponent(typeof(SpriteRenderer))]
    public class SkillCardSlot : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer area;

        [Tooltip("The frame is shown in this color while the slot is selected.")]
        [SerializeField] private Color highlightColor = new(0f, 1f, 0f, 0.5f);

        [Tooltip("Optional. Shown for a card with no icon, under its name, when there is no shared art.")]
        [SerializeField] private Sprite placeholderIcon;

        [SerializeField] private Color placeholderNameColor = Color.white;

        [Tooltip("Optional. Shown for a card with no icon, instead of the placeholder and name, placed by the offset and scale below rather than fit to the area.")]
        [SerializeField] private Sprite sharedArt;

        [Tooltip("Where the shared art's pivot sits, from the content's origin.")]
        [SerializeField] private Vector2 sharedArtOffset;

        [Min(0.01f)]
        [SerializeField] private float sharedArtScale = 1f;

        [Header("Frame (optional)")]
        [Tooltip("Card frame behind the icon; hidden while the slot is empty.")]
        [SerializeField] private SpriteRenderer frame;

        [SerializeField] private Sprite usableFrame;

        [Tooltip("Shown while the card can't be played (e.g. not enough AP).")]
        [SerializeField] private Sprite unusableFrame;

        [Tooltip("Optional. Shown behind the frame while the card is selected (hover or A/D).")]
        [SerializeField] private SpriteRenderer hoverGlow;

        [Tooltip("Optional. Shown around the frame while the card is picked and targeting (gone once it plays), cycling playedOutlineFrames.")]
        [SerializeField] private SpriteRenderer playedOutline;

        [SerializeField] private Sprite[] playedOutlineFrames;

        [Tooltip("Local position of playedOutline for each frame (same order), so frames drawn off-centre stay lined up.")]
        [SerializeField] private Vector2[] playedOutlineOffsets;

        [Min(0.01f)]
        [SerializeField] private float playedOutlineFrameRate = 10f;

        [Tooltip("What the lift moves: frame, cost, icon and name live under it. Empty uses this transform.")]
        [SerializeField] private Transform content;

        [Tooltip("Played when the card becomes selected (hover or A/D) — e.g. a position feedback raising the content.")]
        [SerializeField] private MMF_Player liftFeedback;

        [Tooltip("Played when the card stops being selected — e.g. a position feedback lowering the content back.")]
        [SerializeField] private MMF_Player dropFeedback;

        [Tooltip("Trimmed off each side of the frame for hover, so neighbouring cards' overlap lifts only one.")]
        [SerializeField] private float hoverInset = 0.09f;

        [Tooltip("Optional. Shows the card's AP cost, or X for a card that spends all AP.")]
        [SerializeField] private TMP_Text costLabel;

        [Tooltip("Added to the frame's order while the card is lifted or selected, so it draws over its neighbours.")]
        [SerializeField] private int raisedOrderOffset = 100;

        [Tooltip("Optional. Shared popup with the card's name and description, shown while the card is selected (hover or A/D) but not being played.")]
        [SerializeField] private SkillCardInfoPopup infoPopup;

        private SpriteRenderer _icon;
        private TextMeshPro _name;
        private float _contentRestY;
        private Camera _camera;
        private bool _isLifted;
        private bool _isPlaying;
        private bool _isHighlighted;
        private bool _isHovered;
        private SortingGroup _sortingGroup;
        private float _playingSince;
        private SkillCardDefinition _card;
        private bool _isPopupShown;
        private Coroutine _shakeRoutine;
        private Vector3 _shakeBasePosition;
        private Quaternion _shakeBaseRotation;
        private float _shakeOffset;

        // Raised when the card is left-clicked while hovered.
        public event Action<SkillCardSlot> Clicked;

        // Raised once when the pointer moves onto the card; the owner selects
        // it, and the selection (SetHighlighted) is what lifts it.
        public event Action<SkillCardSlot> HoverEntered;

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

            // Off until raised, so the card sorts as before while resting.
            _sortingGroup = GetComponent<SortingGroup>();
            if (_sortingGroup == null)
            {
                _sortingGroup = gameObject.AddComponent<SortingGroup>();
            }

            _sortingGroup.enabled = false;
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

            _card = card;
            HidePopup();

            if (card.icon != null)
            {
                ShowIcon(card.icon);
                PlaceIcon(Vector2.zero, 1f);
                ShowName(null);
            }
            else if (sharedArt != null)
            {
                ShowIcon(sharedArt);
                PlaceIcon(sharedArtOffset, sharedArtScale);
                ShowName(null);
            }
            else
            {
                ShowIcon(placeholderIcon);
                if (placeholderIcon != null)
                {
                    FitToArea(placeholderIcon.bounds);
                }

                ShowName(string.IsNullOrEmpty(card.displayName) ? card.name : card.displayName);
            }

            if (costLabel != null)
            {
                costLabel.text = card.costsX ? "X" : card.apCost.ToString();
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

        // Shakes the whole card like an input set's bar on a miss. Moves this
        // transform, so it adds to the content's lift.
        public void Shake(InputSetVisualDriver missShake, float duration)
        {
            StopShake();
            if (missShake == null || duration <= 0f || !isActiveAndEnabled)
            {
                return;
            }

            _shakeBasePosition = transform.localPosition;
            _shakeBaseRotation = transform.localRotation;
            _shakeRoutine = StartCoroutine(ShakeRoutine(missShake, duration));
        }

        private IEnumerator ShakeRoutine(InputSetVisualDriver missShake, float duration)
        {
            for (var elapsed = 0f; elapsed < duration; elapsed += Time.unscaledDeltaTime)
            {
                var shake = missShake.MissShakeAt(elapsed, duration);
                _shakeOffset = shake.x;
                transform.localPosition = _shakeBasePosition;
                transform.localRotation = _shakeBaseRotation * Quaternion.Euler(0f, 0f, shake.y);
                transform.position += Vector3.right * shake.x;
                yield return null;
            }

            StopShake();
        }

        private void StopShake()
        {
            if (_shakeRoutine == null)
            {
                return;
            }

            StopCoroutine(_shakeRoutine);
            _shakeRoutine = null;
            _shakeOffset = 0f;
            transform.localPosition = _shakeBasePosition;
            transform.localRotation = _shakeBaseRotation;
        }

        // Null hides it.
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
        }

        private void PlaceIcon(Vector2 offset, float scale)
        {
            _icon.transform.localScale = Vector3.one * scale;
            _icon.transform.localPosition = offset;
        }

        // Shows the animated outline while this slot's card is being played.
        public void SetPlaying(bool playing)
        {
            if (playing && !_isPlaying)
            {
                _playingSince = Time.time;
            }

            _isPlaying = playing;
            RefreshOutline();
            RefreshGlow();
        }

        private void RefreshGlow()
        {
            if (hoverGlow != null)
            {
                hoverGlow.enabled = frame != null && frame.enabled && _isLifted;
            }
        }

        private void RefreshOutline()
        {
            if (playedOutline == null)
            {
                return;
            }

            var shown = _isPlaying && _isHighlighted && frame != null && frame.enabled && playedOutlineFrames != null && playedOutlineFrames.Length > 0;
            playedOutline.enabled = shown;
            if (!shown)
            {
                return;
            }

            var index = (int)((Time.time - _playingSince) * playedOutlineFrameRate) % playedOutlineFrames.Length;
            playedOutline.sprite = playedOutlineFrames[index];
            if (playedOutlineOffsets != null && index < playedOutlineOffsets.Length)
            {
                playedOutline.transform.localPosition = playedOutlineOffsets[index];
            }
        }

        public void SetHighlighted(bool highlighted)
        {
            _isHighlighted = highlighted;
            RefreshRaised();
            if (frame == null)
            {
                area.color = highlightColor;
                area.enabled = highlighted;
            }
        }

        // Raised while lifted, selected or still dropping back; the lifted card
        // sits one above a card that is only dropping.
        private void RefreshRaised()
        {
            if (_sortingGroup == null)
            {
                return;
            }

            var dropping = content.position.y > _contentRestY + 0.001f;
            var raised = _isLifted || _isHighlighted || dropping;
            _sortingGroup.enabled = raised;
            if (!raised)
            {
                return;
            }

            var baseOrder = frame != null ? frame.sortingOrder : area.sortingOrder;
            _sortingGroup.sortingLayerID = frame != null ? frame.sortingLayerID : area.sortingLayerID;
            _sortingGroup.sortingOrder = baseOrder + raisedOrderOffset + (_isLifted || _isHighlighted ? 1 : 0);
        }

        private void Update()
        {
            if (frame == null)
            {
                return;
            }

            RefreshOutline();
            RefreshRaised();
            RefreshPopup();
            var hovered = frame.enabled && TryGetPointer(out var point) && IsOverFrame(point) && !IsCoveredByPopup(point);
            if (hovered && !_isHovered)
            {
                HoverEntered?.Invoke(this);
            }

            _isHovered = hovered;
            if (hovered && Mouse.current.leftButton.wasPressedThisFrame)
            {
                Clicked?.Invoke(this);
            }

            // Up while selected (hover or A/D/arrows select, see HoverEntered).
            // The selection holds through targeting and clears once the card
            // plays, so it drops for the input, outline and all.
            var lifted = frame.enabled && _isHighlighted;

            if (lifted == _isLifted)
            {
                return;
            }

            _isLifted = lifted;
            RefreshGlow();
            RefreshRaised();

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

        // Whether the pointer is on the card or on the info popup it's
        // showing (status details included).
        public bool IsPointerOver()
        {
            if (frame == null || !frame.enabled || !TryGetPointer(out var point))
            {
                return false;
            }

            return IsOverFrame(point) || (_isPopupShown && infoPopup != null && infoPopup.Contains(point));
        }

        // The pointer in world space.
        private bool TryGetPointer(out Vector2 point)
        {
            point = default;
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

            point = _camera.ScreenToWorldPoint(mouse.position.ReadValue());
            return true;
        }

        // Tested against the frame's current rect stretched down to its resting
        // one, so a lifted card can't flicker off under the pointer (nor a
        // shaking one: the shake is left out).
        private bool IsOverFrame(Vector2 point)
        {
            var bounds = frame.bounds;
            bounds.center -= Vector3.right * _shakeOffset;
            var raised = content.position.y - _contentRestY;
            if (raised > 0f)
            {
                bounds.min -= Vector3.up * raised;
            }

            return point.x >= bounds.min.x + hoverInset && point.x <= bounds.max.x - hoverInset
                && point.y >= bounds.min.y && point.y <= bounds.max.y;
        }

        // A popup someone else is showing draws over the cards.
        private bool IsCoveredByPopup(Vector2 point)
        {
            return infoPopup != null && infoPopup.Owner != null && infoPopup.Owner != (object)this && infoPopup.Contains(point);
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

            RefreshGlow();
            RefreshOutline();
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

        private void RefreshPopup()
        {
            var shown = frame.enabled && _card != null && _isHighlighted && !_isPlaying;
            if (shown == _isPopupShown || infoPopup == null)
            {
                return;
            }

            if (shown)
            {
                _isPopupShown = true;
                infoPopup.Show(this, _card, frame);
            }
            else
            {
                HidePopup();
            }
        }

        private void HidePopup()
        {
            if (_isPopupShown && infoPopup != null)
            {
                infoPopup.Hide(this);
            }

            _isPopupShown = false;
        }

        private void OnDisable()
        {
            StopShake();
            HidePopup();
        }

        public void Clear()
        {
            _card = null;
            HidePopup();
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
