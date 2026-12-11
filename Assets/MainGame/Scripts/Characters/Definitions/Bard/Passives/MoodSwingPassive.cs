using System;
using System.Linq;
using GARA.Audio;
using UnityEngine;

namespace GARA.Characters.Bard
{
    // Bard passive: the Bard is always in one emotion, which decides how
    // each special plays (see DualEmotionEffect). Cards change it through
    // MoodChangeEffect; every swing takes one stack of a random negative
    // status off the Bard.
    [CreateAssetMenu(menuName = "GARA/Characters/Passives/Mood Swing", fileName = "MoodSwingPassive")]
    public class MoodSwingPassive : PassiveDefinition<MoodSwingState>
    {
        [SerializeField] private Emotion startingEmotion = Emotion.Joy;

        [Header("Sound")]
        [Tooltip("Replaces the Bard's attack hit sounds while in Joy.")]
        [SerializeField]
        private SoundCue joyHitSound = new();

        [Tooltip("Replaces the Bard's attack hit sounds while in Sadness.")]
        [SerializeField]
        private SoundCue sadnessHitSound = new();

        // Raised with the character whose mood just changed.
        public static event Action<ICombatTarget> MoodChanged;

        public static bool HasMoodSwing(ICombatTarget character)
        {
            return TryFind(character?.Passives, out _, out _);
        }

        // Joy when character has no Mood Swing passive.
        public static Emotion EmotionOf(ICombatTarget character)
        {
            return EmotionOf(character?.Passives);
        }

        // Joy when passives has no Mood Swing.
        public static Emotion EmotionOf(PassiveRuntimeSet passives)
        {
            return TryFind(passives, out var moodSwing, out var state) ? moodSwing.CurrentOf(state) : Emotion.Joy;
        }

        // The hit sound for character's current mood; null when it has no
        // Mood Swing or that mood's cue is unset.
        public static SoundCue HitSoundOf(ICombatTarget character)
        {
            if (!TryFind(character?.Passives, out var moodSwing, out var state))
            {
                return null;
            }

            var cue = moodSwing.CurrentOf(state) == Emotion.Joy ? moodSwing.joyHitSound : moodSwing.sadnessHitSound;
            return cue.IsSet ? cue : null;
        }

        // No-op when character has no Mood Swing passive.
        public static void ChangeMood(ICombatTarget character, MoodChange change)
        {
            if (!TryFind(character?.Passives, out var moodSwing, out var state))
            {
                return;
            }

            var current = moodSwing.CurrentOf(state);
            state.current = After(current, change);
            Debug.Log($"[{nameof(MoodSwingPassive)}] mood is now {state.current}.");
            if (state.current != current)
            {
                EaseRandomNegative(character);
                MoodChanged?.Invoke(character);
            }
        }

        // The emotion change turns current into.
        public static Emotion After(Emotion current, MoodChange change)
        {
            return change switch
            {
                MoodChange.ToJoy => Emotion.Joy,
                MoodChange.ToSadness => Emotion.Sadness,
                _ => current == Emotion.Joy ? Emotion.Sadness : Emotion.Joy
            };
        }

        private static void EaseRandomNegative(ICombatTarget character)
        {
            var negatives = character.Statuses.Select(status => status.kind).Where(kind => kind.IsNegative()).Distinct().ToList();
            if (negatives.Count > 0)
            {
                character.RemoveStatusStack(negatives[UnityEngine.Random.Range(0, negatives.Count)]);
            }
        }

        public Emotion CurrentOf(MoodSwingState state)
        {
            return state.current ?? startingEmotion;
        }

        protected override void OnSkillCardResolved(in PassiveContext context, MoodSwingState state)
        {
        }

        private static bool TryFind(PassiveRuntimeSet passives, out MoodSwingPassive moodSwing, out MoodSwingState state)
        {
            if (passives != null)
            {
                foreach (var passive in passives.Passives)
                {
                    if (passive is MoodSwingPassive found && passives.GetState(passive) is MoodSwingState foundState)
                    {
                        moodSwing = found;
                        state = foundState;
                        return true;
                    }
                }
            }

            moodSwing = null;
            state = null;
            return false;
        }
    }
}
