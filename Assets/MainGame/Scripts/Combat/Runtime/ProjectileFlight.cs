using System;
using System.Collections;
using GARA.Characters;
using UnityEngine;

namespace GARA.Combat
{
    // Flies one spawned AttackAnimationSpec.Projectile from an attacker to a
    // target (along its ProjectileFlightCurve if it has one, else arcing and
    // flipping per the spec), calls onLanded, and destroys it.
    public class ProjectileFlight : MonoBehaviour
    {
        public static void Launch(AttackAnimationSpec spec, Vector3 from, Vector3 to, Action onLanded)
        {
            var instance = Instantiate(spec.Projectile, from, Quaternion.identity);
            instance.AddComponent<ProjectileFlight>().StartCoroutine(Fly(instance, spec, from, to, onLanded));
        }

        private static IEnumerator Fly(GameObject instance, AttackAnimationSpec spec, Vector3 from, Vector3 to, Action onLanded)
        {
            var baseScale = instance.transform.localScale;
            var curve = instance.GetComponent<ProjectileFlightCurve>();
            var duration = curve != null && curve.Seconds > 0f ? curve.Seconds : spec.ProjectileSeconds;
            var straight = curve == null && spec.ProjectileArc <= 0f;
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
                var height = curve != null ? curve.HeightAt(t) : spec.ProjectileArc * 4f * t * (1f - t);
                instance.transform.position = Vector3.Lerp(from, to, t) + Vector3.up * height;
                if (curve != null && curve.SpinDegreesPerSecond != 0f)
                {
                    instance.transform.rotation = Quaternion.Euler(0f, 0f, elapsed * curve.SpinDegreesPerSecond);
                }

                if (spec.ProjectileFlipsPerSecond > 0f)
                {
                    var flip = Mathf.Cos(elapsed * spec.ProjectileFlipsPerSecond * Mathf.PI * 2f);
                    instance.transform.localScale = new Vector3(baseScale.x, baseScale.y * Mathf.Max(0.15f, Mathf.Abs(flip)), baseScale.z);
                }

                yield return null;
            }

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
