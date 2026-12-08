using UnityEngine;

namespace GARA.Combat
{
    /// <summary>
    /// Parry tuning values, read by CombatSceneManager.Parry.
    /// </summary>
    [CreateAssetMenu(menuName = "GARA/Combat/Parry Spec", fileName = "ParrySpec")]
    public class ParrySpec : ScriptableObject
    {
        [Header("Timing")]
        [Tooltip("Seconds a parry window stays open after the Parry input is pressed. A hit whose impact frame lands inside it is parried.")]
        [SerializeField]
        private float windowDurationSeconds = 0.2f;

        [Tooltip("Seconds after a parry window closes without parrying anything before Parry can be pressed again. Skipped after a successful parry.")]
        [SerializeField]
        private float missCooldownSeconds = 0.3f;

        [Header("Knockback")]
        [Tooltip("World units the parried attacker is pushed back, away from the parrier. 0 disables it.")]
        [SerializeField]
        private float knockbackDistance = 1f;

        [Tooltip("Seconds the knockback slide takes (eases out).")]
        [SerializeField]
        private float knockbackDurationSeconds = 0.05f;

        [Tooltip("Seconds the attacker then takes to slide back in front of its target, ready for its next hit.")]
        [SerializeField]
        private float knockbackRecoverSeconds = 0.15f;

        public float WindowDurationSeconds => windowDurationSeconds;
        public float MissCooldownSeconds => missCooldownSeconds;
        public float KnockbackDistance => knockbackDistance;
        public float KnockbackDurationSeconds => knockbackDurationSeconds;
        public float KnockbackRecoverSeconds => knockbackRecoverSeconds;
    }
}
