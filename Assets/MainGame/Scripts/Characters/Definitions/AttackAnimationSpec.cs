using Spine.Unity;
using UnityEngine;

namespace GARA.Characters
{
    // One attack clip plus the data combat needs to stage it (e.g. how far
    // from the target the attacker stands so the swing visually connects).
    [CreateAssetMenu(menuName = "GARA/Characters/Attack Animation Spec", fileName = "AttackAnimationSpec")]
    public class AttackAnimationSpec : ScriptableObject
    {
        [Tooltip("Only feeds the Animation dropdown below.")]
        [SerializeField]
        private SkeletonDataAsset skeletonData;

        [SpineAnimation(dataField: nameof(skeletonData))]
        [SerializeField]
        private string animationName;

        [Tooltip("X distance from the target the attacker stands at when it moves in to play this clip.")]
        [Min(0f)]
        [SerializeField]
        private float range = 1f;

        [Tooltip("Prefab (AttackHitFeedback at its root) spawned on the attacker and played on this move's hit in a live card (a bar or the finale).")]
        [SerializeField]
        private GameObject hitFeedback;

        [Tooltip("Impact (effects, hit feedback) on every \"hit\" event of the clip, not just the first — for multi-hit clips.")]
        [SerializeField]
        private bool impactOnEveryHit;

        [Header("Projectile")]
        [Tooltip("Prefab flown from the attacker to each target on this move's hit in a live card; the hit's effects land when it arrives. Unset = they land at once.")]
        [SerializeField]
        private GameObject projectile;

        [Min(0.05f)]
        [SerializeField]
        private float projectileSeconds = 0.3f;

        [Tooltip("Peak height of the flight above the straight line; 0 = straight (a bullet).")]
        [Min(0f)]
        [SerializeField]
        private float projectileArc;

        [Tooltip("Flips per second, squashing the sprite like a tossed coin; 0 = none.")]
        [Min(0f)]
        [SerializeField]
        private float projectileFlipsPerSecond;

        [Tooltip("Height above both characters' feet the flight runs at.")]
        [SerializeField]
        private float projectileHeight = 1f;

        public string AnimationName => animationName;
        public float Range => range;
        public GameObject HitFeedback => hitFeedback;
        public bool ImpactOnEveryHit => impactOnEveryHit;
        public GameObject Projectile => projectile;
        public float ProjectileSeconds => projectileSeconds;
        public float ProjectileArc => projectileArc;
        public float ProjectileFlipsPerSecond => projectileFlipsPerSecond;
        public float ProjectileHeight => projectileHeight;
    }
}
