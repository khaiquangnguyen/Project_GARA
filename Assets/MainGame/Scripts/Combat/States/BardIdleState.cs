using GARA.Characters;
using GARA.Characters.Bard;
using UnityEngine;

namespace GARA.Combat
{
    // The Bard's idle: the clip above in Joy, sadnessClip in Sadness; swaps
    // at once when the mood changes while idling.
    public class BardIdleState : IdleState
    {
        [Tooltip("Idle clip while the Bard is in Sadness.")]
        [SerializeField] private string sadnessClip = "idle-sad";

        private CharacterStateContext _context;
        private bool _active;

        public override void Enter(CharacterStateContext context)
        {
            _context = context;
            if (!_active)
            {
                _active = true;
                MoodSwingPassive.MoodChanged += OnMoodChanged;
            }

            if (!string.IsNullOrEmpty(sadnessClip) && MoodSwingPassive.EmotionOf(context.Self) == Emotion.Sadness)
            {
                OverrideNextClip(sadnessClip);
            }

            base.Enter(context);
        }

        public override void Exit()
        {
            if (_active)
            {
                _active = false;
                MoodSwingPassive.MoodChanged -= OnMoodChanged;
            }

            base.Exit();
        }

        private void OnDestroy()
        {
            MoodSwingPassive.MoodChanged -= OnMoodChanged;
        }

        private void OnMoodChanged(ICombatTarget character)
        {
            if (character != _context.Self)
            {
                return;
            }

            base.Exit();
            Enter(_context);
        }
    }
}
