using System;
using System.Collections;
using System.Collections.Generic;
using Spine.Unity;
using UnityEngine;

namespace GARA.Combat
{
    // A finale's status carrier (see FinaleAttackAnimationSpec.StatusCarrier),
    // e.g. the Bard's rainbow or storm cloud for Shared Feelings. It appears
    // above the user; the statuses it carries fly up out of the user into it
    // and vanish, while it grows through Grow Widths one step at a time,
    // each step a squash-and-stretch spring. Then it glides over the targets
    // and the statuses fall out of it onto each one; the effects land once
    // the last one arrives, and it fades away. Every size is a fixed world
    // width, whatever the art. Put it at the prefab's root, with the art as
    // SpriteRenderers or Spine skeletons (see SpineSlotPose) on it or its
    // children.
    public class StatusCarrier : MonoBehaviour
    {
        [Header("Size")]
        [Tooltip("World width it appears at.")]
        [Min(0.05f)]
        [SerializeField] private float appearWidth = 2f;

        [Tooltip("World widths it grows to, in order, one step each.")]
        [SerializeField] private float[] growWidths = { 2.6f, 3.3f, 4.2f };

        [Tooltip("Seconds between two growth steps (the first follows the appearance by this much).")]
        [Min(0.05f)]
        [SerializeField] private float growInterval = 0.32f;

        [Header("Spring")]
        [Tooltip("How hard the size springs to its target.")]
        [Min(1f)]
        [SerializeField] private float stiffness = 320f;

        [Tooltip("How fast the wobble dies out.")]
        [Min(0f)]
        [SerializeField] private float damping = 13f;

        [Tooltip("How much growing speed squashes it wide (and shrinking stretches it tall).")]
        [Min(0f)]
        [SerializeField] private float squash = 0.06f;

        [Tooltip("The most it squashes or stretches, as a fraction of its size.")]
        [Range(0f, 0.9f)]
        [SerializeField] private float maxSquash = 0.35f;

        [Header("Placement")]
        [Tooltip("Seconds after the finale's hit before it appears.")]
        [Min(0f)]
        [SerializeField] private float appearDelay;

        [Tooltip("Height of its centre above the top of the user's body.")]
        [SerializeField] private float heightAboveUser = 1.6f;

        [Tooltip("Height of its centre above the highest target's body.")]
        [SerializeField] private float heightAboveTargets = 1.6f;

        [Header("Gathering")]
        [Tooltip("World size of a status icon as it leaves the user.")]
        [Min(0.05f)]
        [SerializeField] private float iconSize = 0.7f;

        [Tooltip("Seconds between two icons leaving the user.")]
        [Min(0f)]
        [SerializeField] private float gatherInterval = 0.18f;

        [Tooltip("Seconds an icon takes to fly up into it.")]
        [Min(0.05f)]
        [SerializeField] private float gatherSeconds = 0.45f;

        [Tooltip("Fraction of the flight, at its end, over which the icon shrinks and fades into it.")]
        [Range(0.05f, 1f)]
        [SerializeField] private float enterFraction = 0.4f;

        [Tooltip("Seconds it holds at its full size before leaving for the targets.")]
        [Min(0f)]
        [SerializeField] private float holdSeconds = 0.2f;

        [Header("Travel")]
        [Min(0.05f)]
        [SerializeField] private float travelSeconds = 0.55f;

        [Tooltip("Peak height of its glide above the straight line.")]
        [Min(0f)]
        [SerializeField] private float travelArc = 0.6f;

        [Header("Falling")]
        [Tooltip("Seconds between two icons dropping out of it.")]
        [Min(0f)]
        [SerializeField] private float dropInterval = 0.12f;

        [Tooltip("Seconds an icon takes to fall onto a target.")]
        [Min(0.05f)]
        [SerializeField] private float fallSeconds = 0.4f;

        [Tooltip("Seconds it fades out once everything has landed.")]
        [Min(0.05f)]
        [SerializeField] private float fadeSeconds = 0.35f;

        private Renderer[] _renderers;
        private SkeletonRenderer[] _skeletons;
        private float _width;
        private float _targetWidth;
        private float _velocity;
        private float _baseSpriteWidth;

        // source: the user's body; targets: each target's body, all in world
        // space now. onLanded runs once every icon has landed (at once when
        // there is nothing to carry), right as they reach the targets.
        public static void Launch(GameObject prefab, Bounds source, IReadOnlyList<Bounds> targets, IReadOnlyList<Sprite> icons, Action onLanded)
        {
            var at = new Vector3(source.center.x, source.max.y, 0f);
            var instance = Instantiate(prefab, at, Quaternion.identity);
            var carrier = instance.GetComponent<StatusCarrier>();
            if (carrier == null)
            {
                Debug.LogError($"[{nameof(StatusCarrier)}] {prefab.name} has no {nameof(StatusCarrier)} at its root.", prefab);
                Destroy(instance);
                onLanded?.Invoke();
                return;
            }

            carrier.StartCoroutine(carrier.Play(source, targets, icons, onLanded));
        }

        private IEnumerator Play(Bounds source, IReadOnlyList<Bounds> targets, IReadOnlyList<Sprite> icons, Action onLanded)
        {
            _renderers = GetComponentsInChildren<Renderer>();
            _skeletons = GetComponentsInChildren<SkeletonRenderer>();
            _baseSpriteWidth = MeasureWidth();
            _width = 0f;
            _targetWidth = appearWidth;
            ApplySize();
            SetVisible(false);
            if (appearDelay > 0f)
            {
                yield return new WaitForSeconds(appearDelay);
            }

            transform.position = new Vector3(source.center.x, source.max.y + heightAboveUser, transform.position.z);
            SetVisible(true);
            StartCoroutine(Spring());

            // Statuses fly up while it grows; it leaves once both are done.
            var landing = 0;
            for (var i = 0; i < icons.Count; i++)
            {
                landing++;
                StartCoroutine(Gather(icons[i], source.center, i * gatherInterval, () => landing--));
            }

            for (var step = 0; step < growWidths.Length; step++)
            {
                yield return new WaitForSeconds(growInterval);
                _targetWidth = growWidths[step];
            }

            yield return new WaitUntil(() => landing <= 0);
            yield return new WaitForSeconds(Mathf.Max(holdSeconds, growInterval * 0.5f));

            // Glides over the targets.
            var from = transform.position;
            var to = OverTargets(targets, from);
            var elapsed = 0f;
            while (elapsed < travelSeconds)
            {
                elapsed += Time.deltaTime;
                var t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / travelSeconds));
                transform.position = Vector3.Lerp(from, to, t) + Vector3.up * (travelArc * 4f * t * (1f - t));
                yield return null;
            }

            transform.position = to;

            // Every status falls onto every target; the effects land with
            // the last one.
            var falling = 0;
            var drop = 0;
            foreach (var target in targets)
            {
                foreach (var icon in icons)
                {
                    falling++;
                    StartCoroutine(Fall(icon, target.center, drop++ * dropInterval, () => falling--));
                }
            }

            yield return new WaitUntil(() => falling <= 0);
            onLanded?.Invoke();

            elapsed = 0f;
            while (elapsed < fadeSeconds)
            {
                elapsed += Time.deltaTime;
                SetAlpha(1f - Mathf.Clamp01(elapsed / fadeSeconds));
                yield return null;
            }

            Destroy(gameObject);
        }

        // Centred over the targets, above the highest.
        private Vector3 OverTargets(IReadOnlyList<Bounds> targets, Vector3 fallback)
        {
            if (targets.Count == 0)
            {
                return fallback;
            }

            var x = 0f;
            var top = float.MinValue;
            foreach (var target in targets)
            {
                x += target.center.x;
                top = Mathf.Max(top, target.max.y);
            }

            return new Vector3(x / targets.Count, top + heightAboveTargets, fallback.z);
        }

        // Springs the width toward its target; speed squashes it wide while
        // growing and stretches it tall while shrinking back.
        private IEnumerator Spring()
        {
            while (true)
            {
                var dt = Mathf.Min(Time.deltaTime, 1f / 30f);
                var accel = stiffness * (_targetWidth - _width) - damping * _velocity;
                _velocity += accel * dt;
                _width += _velocity * dt;
                ApplySize();
                yield return null;
            }
        }

        private void ApplySize()
        {
            var uniform = Mathf.Max(0f, _width) / Mathf.Max(_baseSpriteWidth, 0.0001f);
            var k = _width > 0.01f ? Mathf.Clamp(squash * _velocity / _width, -maxSquash, maxSquash) : 0f;
            transform.localScale = new Vector3(uniform * (1f + k), uniform / (1f + k), 1f);
        }

        // An icon leaves the user, flies up into the carrier, and shrinks
        // and fades into it over the end of the flight.
        private IEnumerator Gather(Sprite sprite, Vector3 from, float delay, Action done)
        {
            if (delay > 0f)
            {
                yield return new WaitForSeconds(delay);
            }

            var icon = SpawnIcon(sprite, from);
            var size = IconScale(sprite);
            var elapsed = 0f;
            while (elapsed < gatherSeconds)
            {
                elapsed += Time.deltaTime;
                var t = Mathf.Clamp01(elapsed / gatherSeconds);
                var eased = t * t;
                var to = transform.position;
                icon.transform.position = Vector3.Lerp(from, to, eased) + Vector3.right * (Mathf.Sin(t * Mathf.PI) * 0.3f);
                var enter = Mathf.Clamp01((t - (1f - enterFraction)) / enterFraction);
                var pop = t < 0.15f ? Mathf.Lerp(0.4f, 1f, t / 0.15f) : 1f;
                icon.transform.localScale = Vector3.one * (size * pop * (1f - enter * 0.8f));
                icon.color = new Color(1f, 1f, 1f, 1f - enter);
                yield return null;
            }

            Destroy(icon.gameObject);
            done();
        }

        // An icon drops out of the carrier and falls, speeding up, onto the
        // target's body.
        private IEnumerator Fall(Sprite sprite, Vector3 to, float delay, Action done)
        {
            if (delay > 0f)
            {
                yield return new WaitForSeconds(delay);
            }

            var from = transform.position;
            var icon = SpawnIcon(sprite, from);
            var size = IconScale(sprite);
            var elapsed = 0f;
            while (elapsed < fallSeconds)
            {
                elapsed += Time.deltaTime;
                var t = Mathf.Clamp01(elapsed / fallSeconds);
                icon.transform.position = Vector3.Lerp(from, to, t * t);
                var appear = Mathf.Clamp01(t / 0.25f);
                icon.transform.localScale = Vector3.one * (size * Mathf.Lerp(0.3f, 1f, appear));
                icon.color = new Color(1f, 1f, 1f, appear);
                yield return null;
            }

            Destroy(icon.gameObject);
            done();
        }

        // Unparented, so the carrier's squash doesn't bend it; drawn over the
        // carrier.
        private SpriteRenderer SpawnIcon(Sprite sprite, Vector3 at)
        {
            var icon = new GameObject($"Carried Status ({sprite.name})").AddComponent<SpriteRenderer>();
            icon.sprite = sprite;
            icon.transform.position = at;
            if (_renderers.Length > 0)
            {
                icon.sortingLayerID = _renderers[0].sortingLayerID;
                icon.sortingOrder = _renderers[0].sortingOrder + 1;
            }

            return icon;
        }

        private float IconScale(Sprite sprite)
        {
            var spriteSize = Mathf.Max(sprite.bounds.size.x, sprite.bounds.size.y);
            return iconSize / Mathf.Max(spriteSize, 0.0001f);
        }

        // Width of the art at scale 1.
        private float MeasureWidth()
        {
            var scale = transform.localScale;
            transform.localScale = Vector3.one;
            var width = 0f;
            foreach (var r in _renderers)
            {
                width = Mathf.Max(width, r.bounds.size.x);
            }

            transform.localScale = scale;
            return width > 0f ? width : 1f;
        }

        private void SetVisible(bool visible)
        {
            foreach (var r in _renderers)
            {
                r.enabled = visible;
            }
        }

        private void SetAlpha(float alpha)
        {
            foreach (var r in _renderers)
            {
                if (r is SpriteRenderer sprite)
                {
                    var color = sprite.color;
                    color.a = alpha;
                    sprite.color = color;
                }
            }

            foreach (var skeleton in _skeletons)
            {
                var color = skeleton.Skeleton.GetColor();
                skeleton.Skeleton.SetColor(color.r, color.g, color.b, alpha);
            }
        }

        private void OnValidate()
        {
            if (growWidths == null)
            {
                return;
            }

            for (var i = 0; i < growWidths.Length; i++)
            {
                growWidths[i] = Mathf.Max(0.05f, growWidths[i]);
            }
        }
    }
}
