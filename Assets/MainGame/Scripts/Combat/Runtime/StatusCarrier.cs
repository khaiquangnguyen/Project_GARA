using System;
using System.Collections;
using System.Collections.Generic;
using Spine.Unity;
using UnityEngine;

namespace GARA.Combat
{
    // A finale's status carrier (see FinaleAttackAnimationSpec.StatusCarrier),
    // e.g. the Bard's rainbow or storm cloud for Shared Feelings. It appears
    // above the user; the statuses it carries burst outward from the user as
    // particles, curve back in under its gravity field and fade into it.
    // Once the last one is in, it grows once, with a squash-and-stretch
    // spring. Then it glides over the targets
    // and the statuses fall out of it onto each one; the effects land once
    // the last one arrives, and it fades away. Every size is a fixed world
    // width, whatever the art. Put it at the prefab's root, with the art as
    // SpriteRenderers or Spine skeletons (see SpineSlotPose) on it or its
    // children.
    public class StatusCarrier : MonoBehaviour
    {
        [Header("Size")]
        [Tooltip("World width it appears at, unless it takes over from the user's own art (see Launch).")]
        [Min(0.05f)]
        [SerializeField] private float appearWidth = 2f;

        [Tooltip("World width it grows to, once every status is in.")]
        [Min(0.05f)]
        [SerializeField] private float grownWidth = 4.2f;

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

        [Tooltip("Height of its centre above the top of the user's body, unless it takes over from the user's own art.")]
        [SerializeField] private float heightAboveUser = 1.6f;

        [Tooltip("Height of its centre above the highest target's body.")]
        [SerializeField] private float heightAboveTargets = 1.6f;

        [Header("Gathering")]
        [Tooltip("Inactive template: copied once per status, which it emits as one particle showing the status icon (Texture Sheet Animation in Sprites mode; trails optional).")]
        [SerializeField] private ParticleSystem absorbParticles;

        [Tooltip("Pulls the status particles in; added to each copy's External Forces.")]
        [SerializeField] private ParticleSystemForceField gravityField;

        [Tooltip("World size of a status icon as it leaves the user.")]
        [Min(0.05f)]
        [SerializeField] private float iconSize = 0.7f;

        [Tooltip("Seconds between two icons leaving the user.")]
        [Min(0f)]
        [SerializeField] private float gatherInterval = 0.18f;

        [Tooltip("Sideways launch speed, away from the user; icons alternate sides.")]
        [Min(0f)]
        [SerializeField] private float launchOutward = 4f;

        [Tooltip("Upward launch speed.")]
        [SerializeField] private float launchUp = 1.5f;

        [Tooltip("Random spread of the launch direction, in degrees either way.")]
        [Range(0f, 60f)]
        [SerializeField] private float launchSpread = 15f;

        [Tooltip("Seconds of free flight before the icon also steers into it, so it can't orbit.")]
        [Min(0f)]
        [SerializeField] private float homingDelay = 0.25f;

        [Tooltip("How quickly the steering takes over (it keeps strengthening).")]
        [Min(0f)]
        [SerializeField] private float homingRate = 6f;

        [Tooltip("Slowest an icon flies once it steers in.")]
        [Min(0.1f)]
        [SerializeField] private float homingMinSpeed = 4f;

        [Tooltip("Distance from its centre at which an icon starts shrinking and fading.")]
        [Min(0.05f)]
        [SerializeField] private float enterRadius = 1.2f;

        [Tooltip("Distance from its centre at which an icon is gone.")]
        [Min(0.01f)]
        [SerializeField] private float absorbRadius = 0.25f;

        [Tooltip("Longest an icon may fly; it's absorbed then regardless.")]
        [Min(0.2f)]
        [SerializeField] private float maxFlightSeconds = 2.5f;

        [Tooltip("Seconds it holds after growing, before leaving for the targets.")]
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
        // user: the user's skeleton, optional. With it, art posed by a
        // SpineSlotPose appears exactly where that skeleton draws the same
        // slots (same place, size and facing), as if it were the original.
        public static void Launch(GameObject prefab, Bounds source, IReadOnlyList<Bounds> targets, IReadOnlyList<Sprite> icons, Action onLanded, SkeletonAnimation user = null)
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

            carrier.StartCoroutine(carrier.Play(source, targets, icons, onLanded, user));
        }

        private IEnumerator Play(Bounds source, IReadOnlyList<Bounds> targets, IReadOnlyList<Sprite> icons, Action onLanded, SkeletonAnimation user)
        {
            _renderers = GetComponentsInChildren<Renderer>();
            _skeletons = GetComponentsInChildren<SkeletonRenderer>();
            var pose = GetComponentInChildren<SpineSlotPose>();
            var matches = user != null && pose != null;
            if (matches)
            {
                pose.MatchSkeleton(user.Skeleton);
            }

            _baseSpriteWidth = MeasureWidth();
            _width = 0f;
            _targetWidth = appearWidth;
            ApplySize();
            SetVisible(false);
            if (appearDelay > 0f)
            {
                yield return new WaitForSeconds(appearDelay);
            }

            if (matches)
            {
                // Takes over from the user's own art: its scale and the spot
                // its skeleton draws these slots, then no appear spring.
                var scale = user.transform.lossyScale;
                _width = _targetWidth = _baseSpriteWidth * Mathf.Abs(scale.x);
                ApplySize();
                var at = user.transform.TransformPoint(pose.SkeletonCentre);
                transform.position = new Vector3(at.x, at.y, transform.position.z);
            }
            else
            {
                transform.position = new Vector3(source.center.x, source.max.y + heightAboveUser, transform.position.z);
            }

            SetVisible(true);
            StartCoroutine(Spring());

            // Statuses fly in; once the last is absorbed it grows, once.
            var landing = 0;
            for (var i = 0; i < icons.Count; i++)
            {
                landing++;
                StartCoroutine(Gather(icons[i], source.center, i, () => landing--));
            }

            yield return new WaitUntil(() => landing <= 0);
            _targetWidth = grownWidth;
            yield return new WaitForSeconds(holdSeconds);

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

        // An icon bursts out of the user, sideways (alternating) and up, as a
        // particle; the gravity field curves it back in, steering takes over
        // after homingDelay so it can't orbit, and it shrinks and fades into
        // the carrier inside enterRadius.
        private IEnumerator Gather(Sprite sprite, Vector3 from, int index, Action done)
        {
            var delay = index * gatherInterval;
            if (delay > 0f)
            {
                yield return new WaitForSeconds(delay);
            }

            if (absorbParticles == null)
            {
                done();
                yield break;
            }

            var system = Instantiate(absorbParticles, from, Quaternion.identity);
            system.name = $"Absorbed Status ({sprite.name})";
            system.gameObject.SetActive(true);
            Prepare(system, sprite);

            var side = index % 2 == 0 ? -1f : 1f;
            var spread = UnityEngine.Random.Range(-launchSpread, launchSpread);
            var launch = Quaternion.Euler(0f, 0f, spread) * new Vector3(side * launchOutward, launchUp, 0f);
            system.Emit(new ParticleSystem.EmitParams
            {
                position = from,
                velocity = launch,
                startSize = iconSize,
                startLifetime = maxFlightSeconds,
                startColor = Color.white,
                applyShapeToPosition = false
            }, 1);

            var particles = new ParticleSystem.Particle[1];
            var age = 0f;
            while (system.GetParticles(particles) > 0)
            {
                var dt = Time.deltaTime;
                age += dt;
                var particle = particles[0];
                var target = transform.position;
                var offset = (Vector2)(target - particle.position);
                var distance = offset.magnitude;
                if (age > homingDelay && distance > 0.0001f)
                {
                    var speed = Mathf.Max(particle.velocity.magnitude, homingMinSpeed);
                    var want = (Vector3)(offset / distance * speed);
                    var blend = 1f - Mathf.Exp(-homingRate * (age - homingDelay) * dt);
                    particle.velocity = Vector3.Lerp(particle.velocity, want, blend);
                }

                var enter = Mathf.Clamp01((enterRadius - distance) / Mathf.Max(enterRadius - absorbRadius, 0.01f));
                particle.startSize = iconSize * Mathf.Lerp(1f, 0.2f, enter);
                particle.startColor = new Color(1f, 1f, 1f, 1f - enter);
                if (distance <= absorbRadius || enter >= 1f)
                {
                    particle.remainingLifetime = 0f;
                }

                particles[0] = particle;
                system.SetParticles(particles, 1);
                yield return null;
            }

            // Trails, if any, finish on their own.
            Destroy(system.gameObject, 1f);
            done();
        }

        // Shows the icon, answers to the gravity field and draws over the
        // carrier.
        private void Prepare(ParticleSystem system, Sprite sprite)
        {
            var sheet = system.textureSheetAnimation;
            sheet.enabled = true;
            sheet.mode = ParticleSystemAnimationMode.Sprites;
            while (sheet.spriteCount > 0)
            {
                sheet.RemoveSprite(0);
            }

            sheet.AddSprite(sprite);

            var forces = system.externalForces;
            forces.enabled = gravityField != null;
            forces.influenceFilter = ParticleSystemGameObjectFilter.List;
            forces.RemoveAllInfluences();
            if (gravityField != null)
            {
                forces.AddInfluence(gravityField);
            }

            var particleRenderer = system.GetComponent<ParticleSystemRenderer>();
            if (_renderers.Length > 0)
            {
                particleRenderer.sortingLayerID = _renderers[0].sortingLayerID;
                particleRenderer.sortingOrder = _renderers[0].sortingOrder + 1;
            }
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
            absorbRadius = Mathf.Min(absorbRadius, enterRadius);
        }
    }
}
