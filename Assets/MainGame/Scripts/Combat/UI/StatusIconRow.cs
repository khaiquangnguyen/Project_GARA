using System.Collections.Generic;
using GARA.Characters;
using TMPro;
using UnityEngine;

namespace GARA.Combat
{
    // The row of status icons under a character (Slay the Spire style): one
    // icon per active status kind, in the order they were gained, with its
    // stack count in the bottom-right corner. Built in code by
    // CombatSceneManager; reads the participant's statuses every frame, so
    // every way a status changes (ticks, hits using up shields, cleanses,
    // swaps) shows without extra events.
    public class StatusIconRow : MonoBehaviour
    {
        private class Slot
        {
            public StatusEffectKind kind;
            public Transform root;
            public SpriteRenderer icon;
            public TextMeshPro count;
            public int shownCount = int.MinValue;
            public float popTime = -1f;
        }

        public struct Style
        {
            public float iconSize;
            public float spacing;
            public int perLine;
            public float countSize;
            public TMP_FontAsset font;
            public string sortingLayer;
            public int sortingOrder;
            public float popScale;
            public float popDuration;
        }

        private readonly List<Slot> _slots = new();
        private readonly Dictionary<StatusEffectKind, int> _counts = new();
        private readonly List<StatusEffectKind> _seen = new();

        private CombatParticipant _participant;
        private StatusIconSet _icons;
        private Style _style;

        public void Bind(CombatParticipant participant, StatusIconSet icons, Style style)
        {
            _participant = participant;
            _icons = icons;
            _style = style;
        }

        public void Refresh()
        {
            CollectCounts();

            // Drop the kinds that ended, keep order for the rest, add new ones
            // at the end.
            for (var i = _slots.Count - 1; i >= 0; i--)
            {
                if (!_counts.ContainsKey(_slots[i].kind))
                {
                    Destroy(_slots[i].root.gameObject);
                    _slots.RemoveAt(i);
                }
            }

            foreach (var kind in _seen)
            {
                if (_counts.ContainsKey(kind) && _slots.Find(slot => slot.kind == kind) == null
                    && _icons.TryGet(kind, out var entry))
                {
                    _slots.Add(CreateSlot(kind, entry.icon));
                }
            }

            Layout();
        }

        // Turn-based statuses count their turns left (stacks are turns);
        // per-hit ones (Evasive, Shielded) count their copies; counters their
        // stacks; other permanent ones show no number.
        private void CollectCounts()
        {
            _counts.Clear();
            if (_participant == null || _participant.IsDefeated)
            {
                return;
            }

            foreach (var status in _participant.Statuses)
            {
                int add;
                if (status.kind.IsCounter())
                {
                    add = status.stacks;
                }
                else if (status.kind.ExtendsOnReapply())
                {
                    add = status.permanent ? 0 : status.remainingTurns;
                }
                else
                {
                    add = 1;
                }

                _counts[status.kind] = _counts.TryGetValue(status.kind, out var current) ? current + add : add;
                if (!_seen.Contains(status.kind))
                {
                    _seen.Add(status.kind);
                }
            }

            _seen.RemoveAll(kind => !_counts.ContainsKey(kind));
        }

        private Slot CreateSlot(StatusEffectKind kind, Sprite sprite)
        {
            var root = new GameObject(kind.ToString()).transform;
            root.SetParent(transform, false);

            var icon = new GameObject("Icon").AddComponent<SpriteRenderer>();
            icon.transform.SetParent(root, false);
            icon.sprite = sprite;
            icon.sortingLayerName = _style.sortingLayer;
            icon.sortingOrder = _style.sortingOrder;
            var spriteSize = Mathf.Max(sprite.bounds.size.x, sprite.bounds.size.y);
            icon.transform.localScale = Vector3.one * (_style.iconSize / Mathf.Max(spriteSize, 0.0001f));

            var count = new GameObject("Count").AddComponent<TextMeshPro>();
            count.transform.SetParent(root, false);
            count.transform.localPosition = new Vector3(_style.iconSize * 0.42f, -_style.iconSize * 0.3f, 0f);
            if (_style.font != null)
            {
                count.font = _style.font;
            }

            count.fontSize = _style.countSize;
            count.alignment = TextAlignmentOptions.Center;
            count.textWrappingMode = TextWrappingModes.NoWrap;
            count.rectTransform.sizeDelta = new Vector2(_style.iconSize, _style.iconSize * 0.6f);
            count.color = Color.white;
            count.outlineWidth = 0.3f;
            count.outlineColor = Color.black;
            count.sortingLayerID = SortingLayer.NameToID(_style.sortingLayer);
            count.sortingOrder = _style.sortingOrder + 1;

            return new Slot { kind = kind, root = root, icon = icon, count = count };
        }

        // Centred under the character, wrapping onto more rows below.
        private void Layout()
        {
            var step = _style.iconSize + _style.spacing;
            var perLine = Mathf.Max(1, _style.perLine);
            for (var i = 0; i < _slots.Count; i++)
            {
                var slot = _slots[i];
                var line = i / perLine;
                var inLine = Mathf.Min(perLine, _slots.Count - line * perLine);
                var column = i % perLine;
                slot.root.localPosition = new Vector3((column - (inLine - 1) * 0.5f) * step, -line * step, 0f);

                var count = _counts[slot.kind];
                if (count != slot.shownCount)
                {
                    // Pops on gaining a status or stacks, not on ticking down.
                    if (count > slot.shownCount)
                    {
                        slot.popTime = Time.time;
                    }

                    slot.shownCount = count;
                    slot.count.gameObject.SetActive(count > 0);
                    slot.count.SetText("{0}", count);
                }

                var t = slot.popTime < 0f ? 1f : (Time.time - slot.popTime) / Mathf.Max(_style.popDuration, 0.0001f);
                var pop = t < 1f ? Mathf.Lerp(_style.popScale, 1f, 1f - (1f - t) * (1f - t)) : 1f;
                slot.root.localScale = Vector3.one * pop;
            }
        }
    }
}
