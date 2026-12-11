using System.Collections.Generic;
using GARA.Audio;
using GARA.Characters;
using GARA.Characters.Bard;
using GARA.InputSets;
using GARA.Rhythm;
using MoreMountains.Tools;
using UnityEngine;

namespace GARA.Combat
{
    // Scene-wide combat sounds that no single attack owns: battle and turn
    // flow, cards, inputs, statuses, defence, rewards. Attack sounds live on
    // AttackAnimationSpec, parry sounds on ParrySpec.
    public class CombatSfx : MonoBehaviour,
        MMEventListener<StatusEndedStateEvent>,
        MMEventListener<JumpSuccessStateEvent>,
        MMEventListener<EvadeSuccessStateEvent>,
        MMEventListener<InvulnerableBlockStateEvent>
    {
        [Header("Battle")]
        [SerializeField]
        private SoundCue battleStart = new();

        [SerializeField]
        private SoundCue victory = new();

        [SerializeField]
        private SoundCue battleLost = new();

        [Header("Turns")]
        [SerializeField]
        private SoundCue playerTurnStart = new();

        [SerializeField]
        private SoundCue enemyTurnStart = new();

        [SerializeField]
        private SoundCue turnEnd = new();

        [Tooltip("The actor keeps the turn (Dancer's Encore).")]
        [SerializeField]
        private SoundCue extraTurn = new();

        [Tooltip("A stunned actor's turn is skipped.")]
        [SerializeField]
        private SoundCue turnSkipped = new();

        [Header("Cards")]
        [SerializeField]
        private SoundCue cardHover = new();

        [Tooltip("A card is confirmed and its input begins.")]
        [SerializeField]
        private SoundCue cardConfirm = new();

        [Tooltip("A target is picked or unpicked.")]
        [SerializeField]
        private SoundCue targetPick = new();

        [Tooltip("A card's input ends with a Perfect.")]
        [SerializeField]
        private SoundCue perfect = new();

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

        [Header("Bard")]
        [SerializeField]
        private SoundCue moodJoy = new();

        [SerializeField]
        private SoundCue moodSadness = new();

        [Header("Statuses")]
        [SerializeField]
        private SoundCue buffGained = new();

        [SerializeField]
        private SoundCue debuffGained = new();

        [SerializeField]
        private SoundCue slowed = new();

        [SerializeField]
        private SoundCue taunt = new();

        [SerializeField]
        private SoundCue wellFed = new();

        [SerializeField]
        private SoundCue foodComa = new();

        [SerializeField]
        private SoundCue satietyTick = new();

        [SerializeField]
        private SoundCue clamorTick = new();

        [SerializeField]
        private SoundCue statusEnded = new();

        [Header("Defence")]
        [SerializeField]
        private SoundCue jumpSuccess = new();

        [SerializeField]
        private SoundCue evadeSuccess = new();

        [SerializeField]
        private SoundCue invulnerableBlock = new();

        [Header("Participants")]
        [SerializeField]
        private SoundCue heal = new();

        [SerializeField]
        private SoundCue apGained = new();

        [SerializeField]
        private SoundCue defeated = new();

        [Header("Rewards")]
        [SerializeField]
        private SoundCue cardOfferShown = new();

        [Tooltip("Moving between offered cards or upgrade choices.")]
        [SerializeField]
        private SoundCue rewardChoiceChanged = new();

        private readonly Dictionary<CombatParticipant, int> _lastAp = new();

        private void OnEnable()
        {
            CombatSceneManager.BattleStarted += OnBattleStarted;
            CombatSceneManager.BattleEnded += OnBattleEnded;
            CombatSceneManager.TurnStarted += OnTurnStarted;
            CombatSceneManager.TurnEnded += OnTurnEnded;
            CombatSceneManager.ExtraTurnGranted += OnExtraTurnGranted;
            CombatSceneManager.TurnSkipped += OnTurnSkipped;
            CombatSceneManager.HighlightedSkillCardChanged += OnHighlightedCardChanged;
            CombatSceneManager.SkillCardTargetsChanged += OnTargetsChanged;
            CombatSceneManager.SkillCardOfferStarted += OnCardOfferStarted;
            CombatSceneManager.SkillCardOfferChoiceChanged += OnRewardChoiceChanged;
            CombatSceneManager.SkillCardUpgradeChoiceChanged += OnUpgradeChoiceChanged;
            SkillCardInputHost.InputPhaseStarted += OnInputPhaseStarted;
            SkillCardInputHost.InputPhaseEnded += OnInputPhaseEnded;
            RhythmSequencePlayer.AnySequenceStarted += OnSequenceStarted;
            RhythmSequencePlayer.AnySequenceEnded += OnSequenceEnded;
            InputSetCollectionPlayer.AnySetCollectionStarted += OnSetCollectionStarted;
            InputSetCollectionPlayer.AnySetCollectionEnded += OnSetCollectionEnded;
            MoodSwingPassive.MoodChanged += OnMoodChanged;
            CombatParticipant.Healed += OnHealed;
            CombatParticipant.Defeated += OnDefeated;
            CombatParticipant.ApChanged += OnApChanged;
            CombatParticipant.StatusApplied += OnStatusApplied;
            this.MMEventStartListening<StatusEndedStateEvent>();
            this.MMEventStartListening<JumpSuccessStateEvent>();
            this.MMEventStartListening<EvadeSuccessStateEvent>();
            this.MMEventStartListening<InvulnerableBlockStateEvent>();
        }

        private void OnDisable()
        {
            CombatSceneManager.BattleStarted -= OnBattleStarted;
            CombatSceneManager.BattleEnded -= OnBattleEnded;
            CombatSceneManager.TurnStarted -= OnTurnStarted;
            CombatSceneManager.TurnEnded -= OnTurnEnded;
            CombatSceneManager.ExtraTurnGranted -= OnExtraTurnGranted;
            CombatSceneManager.TurnSkipped -= OnTurnSkipped;
            CombatSceneManager.HighlightedSkillCardChanged -= OnHighlightedCardChanged;
            CombatSceneManager.SkillCardTargetsChanged -= OnTargetsChanged;
            CombatSceneManager.SkillCardOfferStarted -= OnCardOfferStarted;
            CombatSceneManager.SkillCardOfferChoiceChanged -= OnRewardChoiceChanged;
            CombatSceneManager.SkillCardUpgradeChoiceChanged -= OnUpgradeChoiceChanged;
            SkillCardInputHost.InputPhaseStarted -= OnInputPhaseStarted;
            SkillCardInputHost.InputPhaseEnded -= OnInputPhaseEnded;
            RhythmSequencePlayer.AnySequenceStarted -= OnSequenceStarted;
            RhythmSequencePlayer.AnySequenceEnded -= OnSequenceEnded;
            InputSetCollectionPlayer.AnySetCollectionStarted -= OnSetCollectionStarted;
            InputSetCollectionPlayer.AnySetCollectionEnded -= OnSetCollectionEnded;
            MoodSwingPassive.MoodChanged -= OnMoodChanged;
            CombatParticipant.Healed -= OnHealed;
            CombatParticipant.Defeated -= OnDefeated;
            CombatParticipant.ApChanged -= OnApChanged;
            CombatParticipant.StatusApplied -= OnStatusApplied;
            this.MMEventStopListening<StatusEndedStateEvent>();
            this.MMEventStopListening<JumpSuccessStateEvent>();
            this.MMEventStopListening<EvadeSuccessStateEvent>();
            this.MMEventStopListening<InvulnerableBlockStateEvent>();
        }

        private void OnBattleStarted()
        {
            _lastAp.Clear();
            battleStart.Play();
        }

        private void OnBattleEnded(bool playerWon)
        {
            (playerWon ? victory : battleLost).Play();
        }

        private void OnTurnStarted(CombatParticipant actor)
        {
            (actor.IsPlayerControlled ? playerTurnStart : enemyTurnStart).Play();
        }

        private void OnTurnEnded(CombatParticipant actor)
        {
            turnEnd.Play();
        }

        private void OnExtraTurnGranted(CombatParticipant actor)
        {
            extraTurn.Play();
        }

        private void OnTurnSkipped(Sprite portrait)
        {
            turnSkipped.Play();
        }

        private void OnHighlightedCardChanged(int index, SkillCardDefinition card)
        {
            if (index >= 0)
            {
                cardHover.Play();
            }
        }

        private void OnTargetsChanged(IReadOnlyList<ICombatTarget> picks, int required)
        {
            if (picks != null && picks.Count > 0)
            {
                targetPick.Play();
            }
        }

        private void OnInputPhaseStarted(SkillCardDefinition card)
        {
            cardConfirm.Play();
        }

        private void OnInputPhaseEnded(SkillPerformance performance)
        {
            if (!performance.WasAborted && performance.Tier == SkillPerformanceTier.Perfect)
            {
                perfect.Play();
            }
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

        private void OnMoodChanged(ICombatTarget character)
        {
            (MoodSwingPassive.EmotionOf(character) == Emotion.Joy ? moodJoy : moodSadness).Play();
        }

        private void OnStatusApplied(CombatParticipant participant, StatusEffectInstance status)
        {
            switch (status.kind)
            {
                case StatusEffectKind.Slowed:
                    slowed.Play();
                    return;
                case StatusEffectKind.Taunting:
                    taunt.Play();
                    return;
                case StatusEffectKind.WellFed:
                    wellFed.Play();
                    return;
                case StatusEffectKind.FoodComa:
                    foodComa.Play();
                    return;
                case StatusEffectKind.Satiety:
                    satietyTick.Play();
                    return;
                case StatusEffectKind.Clamor:
                    clamorTick.Play();
                    return;
            }

            if (status.kind.IsNegative())
            {
                debuffGained.Play();
            }
            else if (status.kind.IsPositive())
            {
                buffGained.Play();
            }
        }

        public void OnMMEvent(StatusEndedStateEvent statusEvent)
        {
            if (!statusEvent.kind.IsCounter())
            {
                statusEnded.Play();
            }
        }

        public void OnMMEvent(JumpSuccessStateEvent jumpEvent)
        {
            jumpSuccess.Play();
        }

        public void OnMMEvent(EvadeSuccessStateEvent evadeEvent)
        {
            evadeSuccess.Play();
        }

        public void OnMMEvent(InvulnerableBlockStateEvent blockEvent)
        {
            invulnerableBlock.Play();
        }

        private void OnHealed(CombatParticipant participant, int amount)
        {
            if (amount > 0)
            {
                heal.Play();
            }
        }

        private void OnApChanged(CombatParticipant participant)
        {
            var gained = _lastAp.TryGetValue(participant, out var before) && participant.currentAp > before;
            _lastAp[participant] = participant.currentAp;
            if (gained && participant.IsPlayerControlled)
            {
                apGained.Play();
            }
        }

        private void OnDefeated(CombatParticipant participant)
        {
            defeated.Play();
        }

        private void OnCardOfferStarted(SkillCardOffer offer)
        {
            cardOfferShown.Play();
        }

        private void OnRewardChoiceChanged(int index)
        {
            rewardChoiceChanged.Play();
        }

        private void OnUpgradeChoiceChanged(SkillCardDefinition card, int level, int picksLeft)
        {
            rewardChoiceChanged.Play();
        }
    }
}
