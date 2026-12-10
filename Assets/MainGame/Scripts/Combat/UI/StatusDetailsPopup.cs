using System.Collections.Generic;
using System.Text;
using GARA.Characters;
using TMPro;
using UnityEngine;

namespace GARA.Combat
{
    // Explains each status a card names, one entry per status. The frame is a
    // 9-sliced sprite that keeps its authored size as a minimum and grows
    // taller to fit the entries. Placed beside another popup, on whichever
    // side keeps it inside screenFraction of the camera view.
    public class StatusDetailsPopup : MonoBehaviour
    {
        [Tooltip("Sliced sprite; its sprite's size is the minimum.")]
        [SerializeField] private SpriteRenderer frame;

        [Tooltip("Top-anchored text inside the frame; its width is kept, its height follows the entries.")]
        [SerializeField] private TMP_Text body;

        [SerializeField] private StatusIconSet statusIcons;

        [Tooltip("Frame space above the text (antennas and border).")]
        [SerializeField] private float topInset = 1.05f;

        [Tooltip("Frame space below the text.")]
        [SerializeField] private float bottomInset = 0.5f;

        [Tooltip("Gap between this popup and the one it sits beside.")]
        [SerializeField] private float gap = 0.1f;

        [Range(0.1f, 1f)]
        [SerializeField] private float screenFraction = 0.9f;

        private readonly StringBuilder _text = new();
        private readonly List<StatusEffectKind> _shown = new();
        private Camera _camera;

        // Starts hidden, unless a first Show is what woke it.
        private bool _isShowing;

        private void Awake()
        {
            if (!_isShowing)
            {
                gameObject.SetActive(false);
            }
        }

        // beside: the bounds of the popup to sit next to, tops aligned. Cheap
        // to call every frame: the text is only rebuilt when kinds change.
        public void Show(IReadOnlyList<StatusEffectKind> kinds, Bounds beside)
        {
            if (!_isShowing || !IsShowing(kinds))
            {
                _isShowing = true;
                gameObject.SetActive(true);
                Fill(kinds);
            }

            Place(beside);
        }

        // Whether the world point is on this popup while it's showing.
        public bool Contains(Vector2 point)
        {
            if (!_isShowing || frame == null)
            {
                return false;
            }

            var bounds = frame.bounds;
            return point.x >= bounds.min.x && point.x <= bounds.max.x && point.y >= bounds.min.y && point.y <= bounds.max.y;
        }

        public void Hide()
        {
            _isShowing = false;
            gameObject.SetActive(false);
        }

        private bool IsShowing(IReadOnlyList<StatusEffectKind> kinds)
        {
            if (kinds.Count != _shown.Count)
            {
                return false;
            }

            for (var i = 0; i < kinds.Count; i++)
            {
                if (kinds[i] != _shown[i])
                {
                    return false;
                }
            }

            return true;
        }

        private void Fill(IReadOnlyList<StatusEffectKind> kinds)
        {
            _shown.Clear();
            _shown.AddRange(kinds);
            if (statusIcons != null && statusIcons.textSprites != null)
            {
                body.spriteAsset = statusIcons.textSprites;
            }

            _text.Clear();
            for (var i = 0; i < kinds.Count; i++)
            {
                var kind = kinds[i];
                if (i > 0)
                {
                    _text.Append("\n\n");
                }

                var label = kind.DisplayName();
                _text.Append(statusIcons != null && statusIcons.TryGet(kind, out var entry)
                    ? $"<sprite name=\"{kind}\"><color=#{ColorUtility.ToHtmlStringRGB(entry.color)}>{label}</color>"
                    : label);
                _text.Append('\n').Append(kind.Explanation());
            }

            body.text = _text.ToString();
            var width = body.rectTransform.rect.width;
            var textHeight = body.GetPreferredValues(body.text, width, 0f).y;
            var minHeight = frame.sprite.rect.height / frame.sprite.pixelsPerUnit;
            var height = Mathf.Max(minHeight, topInset + textHeight + bottomInset);
            frame.size = new Vector2(frame.sprite.rect.width / frame.sprite.pixelsPerUnit, height);

            // Text hangs from just under the frame's top (world units, unscaled).
            var rect = body.rectTransform;
            rect.sizeDelta = new Vector2(width, textHeight);
            var y = frame.bounds.max.y - topInset - textHeight * (1f - rect.pivot.y);
            rect.position = new Vector3(rect.position.x, y, rect.position.z);
        }

        // Right of the other popup if it fits on screen, else left; tops
        // aligned, then nudged to stay inside the screen.
        private void Place(Bounds beside)
        {
            var bounds = frame.bounds;
            var right = beside.max.x + gap - bounds.min.x;
            var left = beside.min.x - gap - bounds.max.x;
            var shift = new Vector2(right, beside.max.y - bounds.max.y);
            if (TryGetScreenRect(out var screen))
            {
                if (bounds.max.x + right > screen.xMax)
                {
                    shift.x = left;
                }

                if (bounds.min.y + shift.y < screen.yMin)
                {
                    shift.y = screen.yMin - bounds.min.y;
                }

                if (bounds.max.y + shift.y > screen.yMax)
                {
                    shift.y = screen.yMax - bounds.max.y;
                }
            }

            transform.position += (Vector3)shift;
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
