using System.Collections.Generic;
using GARA.Characters;
using TMPro;
using UnityEngine;

namespace GARA.Combat
{
    // Status visuals: the status's icon popping up big in front of a
    // character when applied, then fading out, and the row of active status
    // icons with stack counts under each character.
    public partial class CombatSceneManager
    {
        [Header("Status Icons")]
        [Tooltip("Each status's icon and tint (GARA/Characters/Rebuild Status Icons).")]
        [SerializeField] private StatusIconSet statusIcons;

        [Tooltip("Font of the stack numbers on the icons under each character.")]
        [SerializeField] private TMP_FontAsset statusCountFont;

        [Tooltip("World size of one icon in the row under a character.")]
        [Min(0.05f)]
        [SerializeField] private float statusIconSize = 0.48f;

        [SerializeField] private float statusIconSpacing = 0.05f;

        [Tooltip("Icons per row before wrapping onto another row below.")]
        [Min(1)]
        [SerializeField] private int statusIconsPerLine = 6;

        [SerializeField] private float statusCountFontSize = 2.24f;

        [Tooltip("Gap between the icon row's top and the character's feet, or its status bar's bottom when it has one.")]
        [SerializeField] private float statusRowGap = 0.08f;

        [SerializeField] private int statusIconSortingOrder = 50;

        [Tooltip("Scale an icon starts at when its status is gained or stacks up, settling to 1.")]
        [SerializeField] private float statusIconPopScale = 1.4f;

        [SerializeField] private float statusIconPopDuration = 0.25f;

        [Tooltip("Size the icon pops up at in front of a character when its status is applied, as a multiple of the row's icon size. The same on every character.")]
        [Min(0.05f)]
        [SerializeField] private float statusAppliedIconScale = 3f;

        [Tooltip("Scale the popped-up icon overshoots to before settling at its size.")]
        [SerializeField] private float statusAppliedOvershoot = 1.25f;

        [SerializeField] private float statusAppliedPopDuration = 0.18f;

        [SerializeField] private float statusAppliedHoldDuration = 0.45f;

        [SerializeField] private float statusAppliedFadeDuration = 0.45f;

        [Tooltip("Time between two popped-up icons starting on the same character; ones applied closer together wait in its queue.")]
        [Min(0f)]
        [SerializeField] private float statusAppliedInterval = 0.3f;

        [Tooltip("How far the icon drifts up while fading out.")]
        [SerializeField] private float statusAppliedRise = 0.35f;

        private readonly Dictionary<CombatParticipant, StatusIconRow> _statusRows = new();

        // Per participant: the row's top, relative to its root, so it clears
        // the feet and any status bar (shown or not, so the row never jumps).
        private readonly Dictionary<CombatParticipant, float> _statusRowTops = new();

        // Per participant: icons waiting to pop up. Every application
        // queues its icon; one coroutine per participant pulls them out in
        // order, statusAppliedInterval apart, all in the same spot, later
        // ones drawn over earlier ones. A participant has a queue here only
        // while its coroutine runs.
        private readonly Dictionary<CombatParticipant, Queue<Sprite>> _statusPopupQueues = new();
        private int _statusPopupCount;

        // Statuses already queued this frame per participant: one skill's
        // stacks of a status (e.g. each shield copy, added one by one) all
        // land in the same frame and pop up once.
        private readonly HashSet<(CombatParticipant, StatusEffectKind)> _statusPopupsThisFrame = new();
        private int _statusPopupFrame = -1;

        private void PlayStatusApplied(CombatParticipant target, StatusEffectInstance status)
        {
            if (statusIcons == null || target.SceneRoot == null || !statusIcons.TryGet(status.kind, out var entry))
            {
                return;
            }

            if (_statusPopupFrame != Time.frameCount)
            {
                _statusPopupFrame = Time.frameCount;
                _statusPopupsThisFrame.Clear();
            }

            if (!_statusPopupsThisFrame.Add((target, status.kind)))
            {
                return;
            }

            if (_statusPopupQueues.TryGetValue(target, out var queue))
            {
                queue.Enqueue(entry.icon);
                return;
            }

            queue = new Queue<Sprite>();
            queue.Enqueue(entry.icon);
            _statusPopupQueues[target] = queue;
            StartCoroutine(ShowStatusPopups(target, queue));
        }

        private System.Collections.IEnumerator ShowStatusPopups(CombatParticipant target, Queue<Sprite> queue)
        {
            while (queue.Count > 0 && target.SceneRoot != null)
            {
                StartCoroutine(PopStatusIcon(target, queue.Dequeue(), _statusPopupCount++ % 1000));
                yield return new WaitForSeconds(statusAppliedInterval);
            }

            _statusPopupQueues.Remove(target);
        }

        // The status's icon pops up big in front of the character (with a
        // little overshoot), centred on the character's body, holds, then
        // drifts up as it fades out. Fixed size, whatever the character's size.
        // Unparented so a flipped character doesn't mirror it; follows the
        // character.
        private System.Collections.IEnumerator PopStatusIcon(CombatParticipant target, Sprite sprite, int order)
        {
            var icon = new GameObject($"Status Applied ({sprite.name})").AddComponent<SpriteRenderer>();
            icon.transform.SetParent(transform, false);
            icon.sprite = sprite;
            icon.sortingLayerName = vfxSortingLayer;
            icon.sortingOrder = statusIconSortingOrder + 2 + order;
            var iconSize = statusIconSize * statusAppliedIconScale;
            var spriteSize = Mathf.Max(sprite.bounds.size.x, sprite.bounds.size.y);
            var size = iconSize / Mathf.Max(spriteSize, 0.0001f);

            var elapsed = 0f;
            var total = statusAppliedPopDuration + statusAppliedHoldDuration + statusAppliedFadeDuration;
            while (elapsed < total && target.SceneRoot != null)
            {
                float scale, alpha = 1f, rise = 0f;
                if (elapsed < statusAppliedPopDuration)
                {
                    // 0 -> overshoot -> 1.
                    var t = elapsed / statusAppliedPopDuration;
                    scale = t < 0.6f
                        ? Mathf.Lerp(0f, statusAppliedOvershoot, t / 0.6f)
                        : Mathf.Lerp(statusAppliedOvershoot, 1f, (t - 0.6f) / 0.4f);
                }
                else
                {
                    scale = 1f;
                    var fade = (elapsed - statusAppliedPopDuration - statusAppliedHoldDuration) / Mathf.Max(statusAppliedFadeDuration, 0.0001f);
                    if (fade > 0f)
                    {
                        alpha = 1f - fade;
                        rise = statusAppliedRise * fade;
                    }
                }

                // Centred on the character's idle body (following lunges).
                var body = IdleBodyOf(target).center;
                icon.transform.position = new Vector3(body.x, body.y + rise, target.SceneTransform.position.z);
                icon.transform.localScale = Vector3.one * (size * scale);
                icon.color = new Color(1f, 1f, 1f, alpha);

                elapsed += Time.deltaTime;
                yield return null;
            }

            Destroy(icon.gameObject);
        }

        // Rows are made on first need and follow their character's idle feet
        // (so lunges carry them along); unparented, so a flipped character
        // doesn't mirror the numbers.
        private void LateUpdate()
        {
            RefreshPointerCardHighlight();
            RefreshPassivePopup();
            RefreshStatusBarVisibility();
            if (statusIcons == null || _battle == null)
            {
                return;
            }

            foreach (var participant in _battle.AllParticipants)
            {
                if (participant.SceneRoot == null)
                {
                    continue;
                }

                // The defeated and the stepped back (background) show no
                // statuses.
                var hidden = participant.IsDefeated || _retreated.Contains(participant);
                if (_statusRows.TryGetValue(participant, out var shownRow) && shownRow != null && shownRow.gameObject.activeSelf == hidden)
                {
                    shownRow.gameObject.SetActive(!hidden);
                }

                if (hidden)
                {
                    continue;
                }

                if (!_statusRows.TryGetValue(participant, out var row) || row == null)
                {
                    row = new GameObject($"Status Icons ({participant.definition.displayName})").AddComponent<StatusIconRow>();
                    row.transform.SetParent(transform, false);
                    row.Bind(participant, statusIcons, new StatusIconRow.Style
                    {
                        iconSize = statusIconSize,
                        spacing = statusIconSpacing,
                        perLine = statusIconsPerLine,
                        countSize = statusCountFontSize,
                        font = statusCountFont,
                        sortingLayer = vfxSortingLayer,
                        sortingOrder = statusIconSortingOrder,
                        popScale = statusIconPopScale,
                        popDuration = statusIconPopDuration
                    });
                    _statusRows[participant] = row;
                    _statusRowTops[participant] = StatusRowTopOf(participant);
                }

                var body = IdleBodyOf(participant);
                var root = participant.SceneTransform.position;
                row.transform.position = new Vector3(body.center.x, root.y + _statusRowTops[participant] - statusIconSize * 0.5f, root.z);
                row.Refresh();
            }
        }

        private float StatusRowTopOf(CombatParticipant participant)
        {
            var root = participant.SceneTransform.position.y;
            var top = IdleBodyOf(participant).min.y - statusRowGap;
            if (_statusBars.TryGetValue(participant, out var bar) && bar != null)
            {
                foreach (var barRenderer in bar.GetComponentsInChildren<Renderer>(true))
                {
                    top = Mathf.Min(top, barRenderer.bounds.min.y - statusRowGap);
                }
            }

            return top - root;
        }
    }
}
