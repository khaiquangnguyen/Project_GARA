using GARA.Audio;
using GARA.Characters;
using GARA.InputSets;
using GARA.Rhythm;
using UnityEngine;

namespace GARA.Combat
{
    // Scene-wide combat sounds that no single attack owns: card picks,
    // rhythm notes, input sets, heals, defeats. Attack sounds live on
    // AttackAnimationSpec, parry sounds on ParrySpec.
    public class CombatSfx : MonoBehaviour
    {
        [Header("Cards")]
        [SerializeField]
        private SoundCue cardHover = new();

        [Tooltip("A card is confirmed and its input begins.")]
        [SerializeField]
        private SoundCue cardConfirm = new();

        [Header("Rhythm notes (Dancer)")]
        [SerializeField]
        private SoundCue notePerfect = new();

        [Tooltip("Ok or Good.")]
        [SerializeField]
        private SoundCue noteHit = new();

        [SerializeField]
        private SoundCue noteMiss = new();

        [Header("Input sets (Chef, Bard)")]
        [SerializeField]
        private SoundCue inputAccepted = new();

        [SerializeField]
        private SoundCue inputWrong = new();

        [SerializeField]
        private SoundCue setCleared = new();

        [Header("Participants")]
        [SerializeField]
        private SoundCue heal = new();

        [SerializeField]
        private SoundCue defeated = new();

        private void OnEnable()
        {
            CombatSceneManager.HighlightedSkillCardChanged += OnHighlightedCardChanged;
            SkillCardInputHost.InputPhaseStarted += OnInputPhaseStarted;
            RhythmSequencePlayer.AnySequenceStarted += OnSequenceStarted;
            RhythmSequencePlayer.AnySequenceEnded += OnSequenceEnded;
            InputSetCollectionPlayer.AnySetCollectionStarted += OnSetCollectionStarted;
            InputSetCollectionPlayer.AnySetCollectionEnded += OnSetCollectionEnded;
            CombatParticipant.Healed += OnHealed;
            CombatParticipant.Defeated += OnDefeated;
        }

        private void OnDisable()
        {
            CombatSceneManager.HighlightedSkillCardChanged -= OnHighlightedCardChanged;
            SkillCardInputHost.InputPhaseStarted -= OnInputPhaseStarted;
            RhythmSequencePlayer.AnySequenceStarted -= OnSequenceStarted;
            RhythmSequencePlayer.AnySequenceEnded -= OnSequenceEnded;
            InputSetCollectionPlayer.AnySetCollectionStarted -= OnSetCollectionStarted;
            InputSetCollectionPlayer.AnySetCollectionEnded -= OnSetCollectionEnded;
            CombatParticipant.Healed -= OnHealed;
            CombatParticipant.Defeated -= OnDefeated;
        }

        private void OnHighlightedCardChanged(int index, SkillCardDefinition card)
        {
            if (index >= 0)
            {
                cardHover.Play();
            }
        }

        private void OnInputPhaseStarted(SkillCardDefinition card)
        {
            cardConfirm.Play();
        }

        private void OnSequenceStarted(RhythmSequenceRunner runner)
        {
            if (runner != null)
            {
                runner.NoteJudged += OnNoteJudged;
            }
        }

        private void OnSequenceEnded(RhythmSequenceRunner runner)
        {
            if (runner != null)
            {
                runner.NoteJudged -= OnNoteJudged;
            }
        }

        private void OnNoteJudged(RhythmNoteResult result)
        {
            if (CombatSceneManager.IsParryReactionOpen)
            {
                return;
            }

            switch (result.Judgement)
            {
                case RhythmJudgement.Perfect:
                    (notePerfect.IsSet ? notePerfect : noteHit).Play();
                    break;
                case RhythmJudgement.Miss:
                    noteMiss.Play();
                    break;
                default:
                    noteHit.Play();
                    break;
            }
        }

        private void OnSetCollectionStarted(InputSetCollectionRunner runner)
        {
            if (runner == null)
            {
                return;
            }

            runner.InputAccepted += OnInputAccepted;
            runner.SetFailed += OnSetFailed;
            runner.SetFinished += OnSetFinished;
        }

        private void OnSetCollectionEnded(InputSetCollectionRunner runner)
        {
            if (runner == null)
            {
                return;
            }

            runner.InputAccepted -= OnInputAccepted;
            runner.SetFailed -= OnSetFailed;
            runner.SetFinished -= OnSetFinished;
        }

        private void OnInputAccepted(int setIndex, int inputIndex)
        {
            if (!CombatSceneManager.IsParryReactionOpen)
            {
                inputAccepted.Play();
            }
        }

        private void OnSetFailed(InputSetFailure failure)
        {
            if (!CombatSceneManager.IsParryReactionOpen)
            {
                inputWrong.Play();
            }
        }

        private void OnSetFinished(InputSetResult result)
        {
            if (!CombatSceneManager.IsParryReactionOpen && result.Outcome == InputSetOutcome.Cleared)
            {
                setCleared.Play();
            }
        }

        private void OnHealed(CombatParticipant participant, int amount)
        {
            if (amount > 0)
            {
                heal.Play();
            }
        }

        private void OnDefeated(CombatParticipant participant)
        {
            defeated.Play();
        }
    }
}
