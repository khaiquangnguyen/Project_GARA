using System;
using System.Collections;
using GARA.Characters;
using Spine.Unity;
using UnityEngine;

namespace GARA.Combat
{
    // Flies one spawned AttackAnimationSpec.Projectile from an attacker to a
    // target (thrown under gravity if it has a ProjectileThrow, else arcing
    // and flipping per the spec), calls onLanded, and destroys it. With
    // ProjectileFromUserArt it starts on the attacker's own art (see
    // SpineSlotPose), and it grows to ProjectileEndScale on the way.
    public class ProjectileFlight : MonoBehaviour
    {
        // Seconds a projectile leaving a hand takes to lose the squash and
        // stretch it was drawn with there.
        private const float UnstretchSeconds = 0.12f;

        // user: the attacker's skeleton, for ProjectileFromUserArt. held: what
        // the attacker was holding; it flies on from there.
        public static void Launch(AttackAnimationSpec spec, Vector3 from, Vector3 to, Action onLanded, SkeletonAnimation user = null, HeldProjectile held = null)
        {
            var instance = Instantiate(spec.Projectile, from, Quaternion.identity);
            if (spec.ProjectileFromUserArt && user != null)
            {
                from = TakeOverUserArt(instance, user);
            }

            var angle = 0f;
            var stretch = Vector2.one;
            if (held != null)
            {
                if (instance.TryGetComponent<SpriteRenderer>(out var sprite))
                {
                    sprite.sprite = held.Sprite;
                }

                if (held.HasPose)
                {
                    from = new Vector3(held.Position.x, held.Position.y, from.z);
                    angle = held.Angle;
                    stretch = held.Stretch;
                }
            }

            instance.AddComponent<ProjectileFlight>().StartCoroutine(Fly(instance, spec, from, to, angle, stretch, onLanded));
        }

        // Puts the projectile exactly where user draws the same slots: same
        // facing, scale and spot, drawn just over the user. Returns that spot.
        private static Vector3 TakeOverUserArt(GameObject instance, SkeletonAnimation user)
        {
            var pose = instance.GetComponentInChildren<SpineSlotPose>();
            if (pose == null)
            {
                return instance.transform.position;
            }

            pose.MatchSkeleton(user.Skeleton);
            instance.transform.localScale = Vector3.one * Mathf.Abs(user.transform.lossyScale.x);
            var at = user.transform.TransformPoint(pose.SkeletonCentre);
            instance.transform.position = new Vector3(at.x, at.y, instance.transform.position.z);

            var userRenderer = user.GetComponent<MeshRenderer>();
            if (userRenderer != null)
            {
                foreach (var r in instance.GetComponentsInChildren<Renderer>())
                {
                    r.sortingLayerID = userRenderer.sortingLayerID;
                    r.sortingOrder = userRenderer.sortingOrder + 1;
                }
            }

            return instance.transform.position;
        }

        private static IEnumerator Fly(GameObject instance, AttackAnimationSpec spec, Vector3 from, Vector3 to, float startAngle, Vector2 startStretch, Action onLanded)
        {
            var baseScale = instance.transform.localScale;
            var thrown = instance.GetComponent<ProjectileThrow>();
            var roll = thrown != null ? thrown.RollThrow(from, to) : default;
            var duration = thrown != null ? roll.seconds : spec.ProjectileSeconds;
            var straight = thrown == null && spec.ProjectileArc <= 0f;
            if (straight)
            {
                // Points along the flight (sprites face +X).
                var direction = to - from;
                instance.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
            }

            var elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                var t = Mathf.Clamp01(elapsed / duration);
                if (thrown != null)
                {
                    var time = t * duration;
                    instance.transform.SetPositionAndRotation(from + roll.OffsetAt(time), Quaternion.Euler(0f, 0f, startAngle + roll.AngleAt(time)));
                }
                else
                {
                    var height = spec.ProjectileArc * 4f * t * (1f - t);
                    instance.transform.position = Vector3.Lerp(from, to, t) + Vector3.up * height;
                }

                var grown = baseScale * Mathf.Lerp(1f, spec.ProjectileEndScale, t);
                var settled = Mathf.Clamp01(elapsed / UnstretchSeconds);
                grown.x *= Mathf.Lerp(startStretch.x, Mathf.Sign(startStretch.x), settled);
                grown.y *= Mathf.Lerp(startStretch.y, 1f, settled);
                instance.transform.localScale = grown;
                if (spec.ProjectileFlipsPerSecond > 0f)
                {
                    var flip = Mathf.Cos(elapsed * spec.ProjectileFlipsPerSecond * Mathf.PI * 2f);
                    instance.transform.localScale = new Vector3(grown.x, grown.y * Mathf.Max(0.15f, Mathf.Abs(flip)), grown.z);
                }

                yield return null;
            }

            spec.HitSound.Play();
            try
            {
                onLanded?.Invoke();
            }
            finally
            {
                Destroy(instance);
            }
        }
    }
}
