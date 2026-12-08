using UnityEngine;

namespace GARA.Combat
{
    // On a projectile prefab: its own flight shape, used instead of the
    // spec's arc. X is the share of the way flown (0 at the thrower, 1 at
    // the target), Y the height above the straight line in world units, so
    // the curve runs from (0, 0) to (1, 0).
    public class ProjectileFlightCurve : MonoBehaviour
    {
        [SerializeField]
        private AnimationCurve heightOverDistance = new AnimationCurve(
            new Keyframe(0f, 0f, 4f, 4f),
            new Keyframe(0.5f, 1f, 0f, 0f),
            new Keyframe(1f, 0f, -4f, -4f));

        [Tooltip("Scales the curve's height.")]
        [SerializeField]
        private float heightScale = 1f;

        [Tooltip("Seconds the flight takes; 0 = the spec's projectileSeconds.")]
        [Min(0f)]
        [SerializeField]
        private float seconds;

        [Tooltip("Spin while flying, degrees per second (positive = counter-clockwise).")]
        [SerializeField]
        private float spinDegreesPerSecond;

        public float Seconds => seconds;

        public float SpinDegreesPerSecond => spinDegreesPerSecond;

        public float HeightAt(float t)
        {
            return heightOverDistance.Evaluate(t) * heightScale;
        }

        // Pins the ends to (0, 0) and (1, 0).
        private void OnValidate()
        {
            if (heightOverDistance == null || heightOverDistance.length < 2)
            {
                return;
            }

            var keys = heightOverDistance.keys;
            keys[0].time = 0f;
            keys[0].value = 0f;
            keys[keys.Length - 1].time = 1f;
            keys[keys.Length - 1].value = 0f;
            heightOverDistance.keys = keys;
        }
    }
}
