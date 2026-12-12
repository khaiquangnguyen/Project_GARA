using System;
using System.Collections.Generic;
using GARA.Audio;
using GARA.Input;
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

        [Tooltip("\"hit\" events that land nothing, by their order in the clip (the first is 0) — for clips that fire more than one per swing. Multi-hit clips only; keep the first hit.")]
        [SerializeField]
        private int[] ignoredHits = Array.Empty<int>();

        [Tooltip("Impact as soon as the move starts instead of on a \"hit\" event — for clips with none (e.g. an idle that throws a projectile).")]
        [SerializeField]
        private bool impactAtStart;

        [Header("Sound")]
        [Tooltip("Plays when the clip starts (wind-up, whoosh).")]
        [SerializeField]
        private SoundCue swingSound = new();

        [Tooltip("Plays on each impact; with a projectile, when it lands instead.")]
        [SerializeField]
        private SoundCue hitSound = new();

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

        [Tooltip("The projectile's art is a SpineSlotPose of the attacker's own skeleton: it starts exactly where the attacker draws those slots (place, size, facing), as if the attacker threw its own. Projectile Height then only lifts the landing point.")]
        [SerializeField]
        private bool projectileFromUserArt;

        [Tooltip("Its size on landing, as a multiple of its starting size; it grows along the flight.")]
        [Min(0.01f)]
        [SerializeField]
        private float projectileEndScale = 1f;

        [Tooltip("The slot this clip draws the thing to throw in, if it does. It shows the projectile's own sprite instead, and the projectile leaves from there, the moment the clip empties the slot (no \"hit\" event needed). One target per swing only (see ProjectileThrow).")]
        [SpineSlot(dataField: nameof(skeletonData))]
        [SerializeField]
        private string heldProjectileSlot;

        [Tooltip("Slots hidden meanwhile: the rest of the art that slot's sprite replaces.")]
        [SpineSlot(dataField: nameof(skeletonData))]
        [SerializeField]
        private string[] heldProjectileHiddenSlots = Array.Empty<string>();

        [Header("Parry")]
        [Tooltip("Real seconds the defender gets to enter its parry while time is slowed; the number of inputs asked for is worked out from it (see ParrySpec). The codes below must be at least that long.")]
        [Min(0.1f)]
        [SerializeField]
        private float parryWindowSeconds = 1.7f;

        [Tooltip("The fixed code a rhythm-style defender (Dancer, Exorcist, Mermaid) plays to parry this attack, one note per token. Empty = not parryable that way.")]
        [SerializeField]
        private InputToken[] parrySequence =
        {
            new InputToken(1), new InputToken(2), new InputToken(3), new InputToken(4), new InputToken(1)
        };

        [Tooltip("The fixed code an input-set-style defender (Chef, Bard, and QTE classes for now) enters to parry this attack. Empty = not parryable that way.")]
        [SerializeField]
        private InputToken[] parrySet =
        {
            new InputToken(1), new InputToken(2), new InputToken(3), new InputToken(4), new InputToken(1)
        };

        public string AnimationName => animationName;
        public float Range => range;
        public GameObject HitFeedback => hitFeedback;
        public SoundCue SwingSound => swingSound;
        public SoundCue HitSound => hitSound;
        public bool ImpactOnEveryHit => impactOnEveryHit;
        public bool ImpactAtStart => impactAtStart;

        public bool IgnoresHit(int hit) => Array.IndexOf(ignoredHits, hit) >= 0;

        public GameObject Projectile => projectile;
        public float ProjectileSeconds => projectileSeconds;
        public float ProjectileArc => projectileArc;
        public float ProjectileFlipsPerSecond => projectileFlipsPerSecond;
        public float ProjectileHeight => projectileHeight;
        public bool ProjectileFromUserArt => projectileFromUserArt;
        public float ProjectileEndScale => projectileEndScale;
        public string HeldProjectileSlot => heldProjectileSlot;
        public IReadOnlyList<string> HeldProjectileHiddenSlots => heldProjectileHiddenSlots;
        public float ParryWindowSeconds => parryWindowSeconds;
        public IReadOnlyList<InputToken> ParrySequence => parrySequence;
        public IReadOnlyList<InputToken> ParrySet => parrySet;
    }
}
