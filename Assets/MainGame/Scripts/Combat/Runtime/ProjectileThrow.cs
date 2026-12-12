using UnityEngine;

namespace GARA.Combat
{
    // On a projectile prefab: it's thrown at its target under gravity
    // instead of flying the spec's arc. Every throw rolls its own arc, speed
    // and spin. Such a projectile is also thrown one per swing: a move with
    // several targets swings once for each (see CombatSceneManager.LiveSkill).
    public class ProjectileThrow : MonoBehaviour
    {
        [Tooltip("How far the throw rises above the higher of its two ends, in world units (min, max).")]
        [SerializeField]
        private Vector2 arcHeight = new(2f, 3f);

        [Tooltip("Downward pull (min, max). Lower floats slower; the launch speed follows from it and the arc.")]
        [SerializeField]
        private Vector2 gravity = new(12f, 18f);

        [Tooltip("Degrees per second of spin (min, max), rolling the way it flies.")]
        [SerializeField]
        private Vector2 spinSpeed = new(200f, 420f);

        // One throw's rolled numbers: launched at velocity, it lands exactly
        // on the target after seconds.
        public readonly struct Roll
        {
            public readonly float seconds;
            private readonly Vector2 _velocity;
            private readonly float _gravity;
            private readonly float _spin;

            public Roll(Vector2 velocity, float gravity, float spin, float seconds)
            {
                _velocity = velocity;
                _gravity = gravity;
                _spin = spin;
                this.seconds = seconds;
            }

            public Vector3 OffsetAt(float time)
            {
                return new Vector3(_velocity.x * time, _velocity.y * time - 0.5f * _gravity * time * time, 0f);
            }

            public float AngleAt(float time)
            {
                return _spin * time;
            }
        }

        public Roll RollThrow(Vector3 from, Vector3 to)
        {
            var pull = Mathf.Max(0.1f, Random.Range(gravity.x, gravity.y));
            var climb = to.y - from.y;
            var rise = Mathf.Max(0.1f, Random.Range(arcHeight.x, arcHeight.y)) + Mathf.Max(0f, climb);
            var up = Mathf.Sqrt(2f * pull * rise);
            var seconds = up / pull + Mathf.Sqrt(2f * (rise - climb) / pull);
            var across = (to.x - from.x) / seconds;
            var spin = Random.Range(spinSpeed.x, spinSpeed.y) * (across < 0f ? 1f : -1f);
            return new Roll(new Vector2(across, up), pull, spin, seconds);
        }
    }
}
