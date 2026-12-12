using GARA.Audio;
using GARA.Rhythm;
using MoreMountains.Tools;
using UnityEngine;

namespace GARA.Combat
{
    /// <summary>
    /// Parry reaction tuning, read by CombatSceneManager.Parry.
    /// </summary>
    [CreateAssetMenu(menuName = "GARA/Combat/Parry Spec", fileName = "ParrySpec")]
    public class ParrySpec : ScriptableObject
    {
        [Header("Trigger")]
        [Tooltip("Chance an AI attack opens a parry reaction, rolled once per swing at its \"parry\" event (or first hit).")]
        [Range(0f, 1f)]
        [SerializeField]
        private float triggerChance = 1f;

        [Header("Timing")]
        [Tooltip("Game-time seconds of the swing before its hit at which time slows and the reaction opens.")]
        [Min(0.01f)]
        [SerializeField]
        private float windowLeadSeconds = 0.1f;

        [Tooltip("Time scale while the reaction is open; the swing only moves on by the slow itself plus each correct input's step.")]
        [Range(0f, 1f)]
        [SerializeField]
        private float slowTimeScale = 0.015f;

        [Tooltip("Time scale of the short burst each correct input plays the swing on by.")]
        [Min(0.05f)]
        [SerializeField]
        private float inputStepTimeScale = 1f;

        [Header("Sound")]
        [Tooltip("Plays when the parry reaction opens.")]
        [SerializeField]
        private SoundCue openSound = new();

        [Tooltip("Plays as the parry lead-in begins (time starts slowing), alongside Open Sound: a bell warning the parry is coming.")]
        [SerializeField]
        private SoundCue leadInSound = new();

        [Tooltip("Plays on each correct parry input, building up (louder, higher) toward the last one.")]
        [SerializeField]
        private SoundCue inputSound = new();

        [Tooltip("Pitch added per correct input after the first.")]
        [Range(0f, 0.2f)]
        [SerializeField]
        private float inputPitchStep = 0.06f;

        [Tooltip("Volume of the first input, as a share of the last one's.")]
        [Range(0f, 1f)]
        [SerializeField]
        private float inputStartVolume = 0.45f;

        [Tooltip("The clang on a successful parry.")]
        [SerializeField]
        private SoundCue successSound = new();

        [Tooltip("Layered under the clang for its ring, e.g. a bell.")]
        [SerializeField]
        private SoundCue successRingSound = new();

        [SerializeField]
        private SoundCue failSound = new();

        [Header("Parry Success")]
        [Tooltip("Played on each defender credited with the parry, only when it succeeds.")]
        [SerializeField]
        private GameObject successVfx;

        [Tooltip("Real seconds time freezes on a successful parry. 0 disables it.")]
        [Min(0f)]
        [SerializeField]
        private float successHitstopSeconds = 0.5f;

        [Tooltip("Camera zoom-in factor held through the success hitstop (1.2 = 1.2x closer). 1 disables it.")]
        [Min(1f)]
        [SerializeField]
        private float successHitstopZoom = 1.2f;

        [Tooltip("Real seconds the camera takes to zoom back out once the freeze ends.")]
        [Min(0f)]
        [SerializeField]
        private float successHitstopZoomOutSeconds = 0.3f;

        [Header("Parried Attacker")]
        [Tooltip("World units the parried attacker is pushed back, away from the parrier, over its whole flight (bounce included). 0 disables the knockback.")]
        [SerializeField]
        private float knockbackDistance = 5f;

        [Tooltip("Seconds the parried attacker flies on its main arc (up, rolling, then down). The bounce adds its own seconds.")]
        [Min(0.01f)]
        [SerializeField]
        private float knockbackDurationSeconds = 0.5f;

        [Tooltip("Ease of the backward slide over the main arc and bounce; it stops for the first landing's ground contact. Linear reads as a thrown body.")]
        [SerializeField]
        private MMTweenType knockbackEase = new MMTweenType(MMTween.MMTweenCurve.LinearTween);

        [Tooltip("World units the parried attacker is knocked up at the top of its main arc.")]
        [Min(0f)]
        [SerializeField]
        private float knockbackHeight = 2f;

        [Tooltip("Fraction of the main arc spent rising; the rest is the fall.")]
        [Range(0.05f, 0.95f)]
        [SerializeField]
        private float knockbackApexFraction = 0.4f;

        [Tooltip("Height over the main arc's knock-up: a strong ease-out (quartic, quintic) pops up, then drifts and hangs into the apex, so it reads floaty.")]
        [SerializeField]
        private MMTweenType knockbackRiseEase = new MMTweenType(MMTween.MMTweenCurve.EaseOutCubic);

        [Tooltip("Drop over the main arc's fall: a strong ease-in (quartic, quintic) leaves the apex slowly, then slams into the ground, so it reads heavy and fast. Pair it with a high Apex Fraction for a short fall.")]
        [SerializeField]
        private MMTweenType knockbackFallEase = new MMTweenType(MMTween.MMTweenCurve.EaseInCubic);

        [Tooltip("Full backward rolls (head away from the parrier) around the body's center over the main arc; lands upright. 0 disables them.")]
        [Min(0)]
        [SerializeField]
        private int knockbackRollCount = 2;

        [Tooltip("Ease of the rolls over the main arc. Linear spins at a steady rate.")]
        [SerializeField]
        private MMTweenType knockbackRollEase = new MMTweenType(MMTween.MMTweenCurve.LinearTween);

        [Tooltip("Width scale the body reaches by the end of the fall (below 1 = stretched tall and thin), eased in from the apex.")]
        [Range(0.3f, 1f)]
        [SerializeField]
        private float knockbackFallStretch = 0.75f;

        [Tooltip("How the fall stretch builds from the apex to the ground: ease-in stays round at the apex and stretches late, as the fall speeds up.")]
        [SerializeField]
        private MMTweenType knockbackFallStretchEase = new MMTweenType(MMTween.MMTweenCurve.EaseInQuadratic);

        [Tooltip("Width scale the body flattens to as it hits the ground (above 1 = squashed wide and short), then springs back.")]
        [Range(1f, 3f)]
        [SerializeField]
        private float knockbackLandSquash = 2.5f;

        [Tooltip("Seconds the first landing sticks to the ground in place (no sliding back), compressing from the fall stretch down to the land squash, before it springs back up into the bounce (like a balloon) and slides on.")]
        [Min(0f)]
        [SerializeField]
        private float knockbackLandContactSeconds = 0.15f;

        [Tooltip("Ease of the first landing's compression over its ground contact: ease-out squashes hard on impact, then settles into the deepest squash.")]
        [SerializeField]
        private MMTweenType knockbackLandContactEase = new MMTweenType(MMTween.MMTweenCurve.EaseOutCubic);

        [Tooltip("World units of the one follow-up bounce after the first landing. 0 disables the bounce.")]
        [Min(0f)]
        [SerializeField]
        private float knockbackBounceHeight = 0.6f;

        [Tooltip("Seconds the follow-up bounce takes, up and down.")]
        [Min(0.01f)]
        [SerializeField]
        private float knockbackBounceSeconds = 0.35f;

        [Tooltip("Height over the bounce's rise: ease-out pops up fast and slows into its peak.")]
        [SerializeField]
        private MMTweenType knockbackBounceRiseEase = new MMTweenType(MMTween.MMTweenCurve.EaseOutCubic);

        [Tooltip("Drop over the bounce's fall: ease-in hangs at its peak, then speeds into the ground.")]
        [SerializeField]
        private MMTweenType knockbackBounceFallEase = new MMTweenType(MMTween.MMTweenCurve.EaseInCubic);

        [Tooltip("Width scale the body flattens to as it lands from the bounce.")]
        [Range(1f, 3f)]
        [SerializeField]
        private float knockbackBounceLandSquash = 1.75f;

        [Tooltip("Damping of the MM Spring Squash And Stretch recovering from each landing: low wobbles longer, 1 barely wobbles.")]
        [Range(0.01f, 1f)]
        [SerializeField]
        private float knockbackSquashDamping = 0.35f;

        [Tooltip("Wobbles per second of the landing squash spring.")]
        [Min(0.01f)]
        [SerializeField]
        private float knockbackSquashFrequency = 4f;

        [Tooltip("The parried attacker's hit clip plays once and holds through the whole knockback: it stops at this clip time (seconds) and holds that pose until the landing is done. Past the clip's length holds its last frame.")]
        [Min(0f)]
        [SerializeField]
        private float hitHoldClipSeconds = 0.2f;

        [Tooltip("Seconds the attacker stays staggered after its knockback lands (bounce included) before walking back to its spot.")]
        [Min(0f)]
        [SerializeField]
        private float staggerSeconds = 0.5f;

        [Header("Input Sequence Reaction")]
        [Tooltip("Real seconds the note bar is on screen before the lead-in starts (time still runs normally, no notes yet). A swing too short for it is held back.")]
        [Min(0f)]
        [SerializeField]
        private float sequenceBarLeadSeconds = 0.2f;

        [Tooltip("Real seconds before the first note (passives can add more).")]
        [Min(0f)]
        [SerializeField]
        private float sequenceLeadIn = 0.5f;

        [Tooltip("Ease time takes from normal down to the slow over the base lead-in; the reaction opens that much swing earlier.")]
        [SerializeField]
        private MMTweenType sequenceSlowRampEase = new MMTweenType(MMTween.MMTweenCurve.LinearTween);

        [Tooltip("Real seconds between notes.")]
        [Min(0.05f)]
        [SerializeField]
        private float sequenceNoteInterval = 0.35f;

        [Tooltip("Real seconds after the last note's window.")]
        [Min(0f)]
        [SerializeField]
        private float sequenceTailOut = 0.1f;

        [SerializeField]
        private RhythmTimingWindows sequenceWindows = new()
        {
            perfect = 0.05f,
            good = 0.1f,
            ok = 0.15f,
            holdReleaseTolerance = 0.1f
        };

        [Header("Input Set Reaction")]
        [Tooltip("Real seconds on the timer when the set appears (passives can add more).")]
        [Min(0.1f)]
        [SerializeField]
        private float setStartSeconds = 0.8f;

        [Tooltip("Real seconds each correct input adds to the timer.")]
        [Min(0f)]
        [SerializeField]
        private float setSecondsPerInput = 0.25f;

        public SoundCue OpenSound => openSound;
        public SoundCue LeadInSound => leadInSound;
        public SoundCue InputSound => inputSound;
        public float InputPitchStep => inputPitchStep;
        public float InputStartVolume => inputStartVolume;
        public SoundCue SuccessSound => successSound;
        public SoundCue SuccessRingSound => successRingSound;
        public SoundCue FailSound => failSound;
        public GameObject SuccessVfx => successVfx;
        public float SuccessHitstopSeconds => successHitstopSeconds;
        public float SuccessHitstopZoom => successHitstopZoom;
        public float SuccessHitstopZoomOutSeconds => successHitstopZoomOutSeconds;
        public float TriggerChance => triggerChance;
        public float WindowLeadSeconds => windowLeadSeconds;
        public float SlowTimeScale => slowTimeScale;
        public float InputStepTimeScale => inputStepTimeScale;
        public float KnockbackDistance => knockbackDistance;
        public float KnockbackDurationSeconds => knockbackDurationSeconds;
        public MMTweenType KnockbackEase => knockbackEase;
        public float KnockbackHeight => knockbackHeight;
        public float KnockbackApexFraction => knockbackApexFraction;
        public MMTweenType KnockbackRiseEase => knockbackRiseEase;
        public MMTweenType KnockbackFallEase => knockbackFallEase;
        public int KnockbackRollCount => knockbackRollCount;
        public MMTweenType KnockbackRollEase => knockbackRollEase;
        public float KnockbackFallStretch => knockbackFallStretch;
        public MMTweenType KnockbackFallStretchEase => knockbackFallStretchEase;
        public float KnockbackLandSquash => knockbackLandSquash;
        public float KnockbackLandContactSeconds => knockbackLandContactSeconds;
        public MMTweenType KnockbackLandContactEase => knockbackLandContactEase;
        public float KnockbackBounceHeight => knockbackBounceHeight;
        public float KnockbackBounceSeconds => knockbackBounceSeconds;
        public MMTweenType KnockbackBounceRiseEase => knockbackBounceRiseEase;
        public MMTweenType KnockbackBounceFallEase => knockbackBounceFallEase;
        public float KnockbackBounceLandSquash => knockbackBounceLandSquash;
        // Main arc, first ground contact and the bounce: how long the
        // backward slide runs.
        public float KnockbackFlightSeconds => knockbackDurationSeconds + knockbackLandContactSeconds + (knockbackBounceHeight > 0f ? knockbackBounceSeconds : 0f);
        public float KnockbackSquashDamping => knockbackSquashDamping;
        public float KnockbackSquashFrequency => knockbackSquashFrequency;
        public float HitHoldClipSeconds => hitHoldClipSeconds;
        public float StaggerSeconds => staggerSeconds;
        public float SequenceBarLeadSeconds => sequenceBarLeadSeconds;
        public float SequenceSlowRampSeconds => sequenceLeadIn;
        public MMTweenType SequenceSlowRampEase => sequenceSlowRampEase;
        public float SequenceNoteInterval => sequenceNoteInterval;
        public float SequenceTailOut => sequenceTailOut;
        public RhythmTimingWindows SequenceWindows => sequenceWindows;
        public float SetStartSeconds => setStartSeconds;
        public float SetSecondsPerInput => setSecondsPerInput;

        // Real seconds before a parry sequence's first note.
        public float SequenceLeadInSeconds(float bonusSeconds)
        {
            return sequenceLeadIn + bonusSeconds;
        }

        // Notes of a parry sequence all due within an attack's parry
        // window (passive bonus excluded: it only delays the first note).
        public int SequenceInputsThatFit(float windowSeconds)
        {
            var spare = windowSeconds - sequenceLeadIn;
            return spare < 0f ? 1 : Mathf.FloorToInt(spare / sequenceNoteInterval + 0.0001f) + 1;
        }

        // Inputs of a parry set whose full timer (start plus every
        // correct input's extension) fits in an attack's parry window
        // (passive bonus excluded: it only lengthens the timer).
        public int SetInputsThatFit(float windowSeconds)
        {
            if (setSecondsPerInput <= 0f)
            {
                return int.MaxValue;
            }

            return Mathf.Max(1, Mathf.FloorToInt((windowSeconds - setStartSeconds) / setSecondsPerInput + 0.0001f));
        }

        // Game-time seconds the sequence's full slow ramp plays the swing on.
        public float SequenceSlowRampGameSeconds()
        {
            return SlowRampGameSeconds(SequenceSlowRampSeconds);
        }

        // Game-time seconds a ramp of rampSeconds (real) from normal time
        // down to the slow plays the swing on.
        public float SlowRampGameSeconds(float rampSeconds)
        {
            if (rampSeconds <= 0f)
            {
                return 0f;
            }

            const int samples = 32;
            var eased = 0f;
            for (var i = 0; i < samples; i++)
            {
                eased += sequenceSlowRampEase.Evaluate((i + 0.5f) / samples);
            }

            return rampSeconds * (1f - (1f - slowTimeScale) * eased / samples);
        }

        // Real seconds of ramp that fit a swing secondsToHit from its hit,
        // keeping the window lead for the inputs; 0 when unknown.
        public float FittedSlowRampSeconds(float rampSeconds, float secondsToHit)
        {
            var full = SlowRampGameSeconds(rampSeconds);
            if (rampSeconds <= 0f || secondsToHit <= 0f || full <= 0f)
            {
                return 0f;
            }

            var room = Mathf.Max(0f, secondsToHit - windowLeadSeconds);
            return rampSeconds * Mathf.Min(1f, room / full);
        }

        // Game-time seconds each correct input plays the swing on by, so
        // that the last of inputCount inputs brings it to its hit; what
        // the ramp and the slow cover over maxReactionSeconds is left out.
        public float InputStepGameSeconds(float secondsToHit, int inputCount, float maxReactionSeconds, float rampSeconds)
        {
            if (secondsToHit <= 0f || inputCount <= 0)
            {
                return 0f;
            }

            var drift = SlowRampGameSeconds(rampSeconds) + slowTimeScale * Mathf.Max(0f, maxReactionSeconds - rampSeconds);
            return Mathf.Max(0f, secondsToHit - drift) / inputCount;
        }
    }
}
