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

        [Header("Background loop")]
        [Tooltip("Loops for the whole battle: fades in at battle start, out at battle end.")]
        [SerializeField]
        private AudioClip backgroundLoop;

        [Range(0f, 1f)]
        [SerializeField]
        private float backgroundVolume = 0.45f;

        [Tooltip("Real seconds.")]
        [Min(0f)]
        [SerializeField]
        private float backgroundFadeIn = 1.5f;

        [Tooltip("Real seconds.")]
        [Min(0f)]
        [SerializeField]
        private float backgroundFadeOut = 2f;

        private readonly Dictionary<CombatParticipant, int> _lastAp = new();

        private AudioSource _backgroundSource;
        private Coroutine _backgroundFade;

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
            StopBackground();
        }

        private void OnBattleStarted()
        {
            _lastAp.Clear();
            battleStart.Play();
            StartBackground();
        }

        private void OnBattleEnded(bool playerWon)
        {
            (playerWon ? victory : battleLost).Play();
            FadeBackground(0f, backgroundFadeOut, stopAtEnd: true);
        }

        private void StartBackground()
        {
            if (backgroundLoop == null)
            {
                return;
            }

            if (_backgroundSource == null)
            {
                _backgroundSource = gameObject.AddComponent<AudioSource>();
                _backgroundSource.playOnAwake = false;
                _backgroundSource.loop = true;
                _backgroundSource.spatialBlend = 0f;
            }

            if (_backgroundSource.clip != backgroundLoop || !_backgroundSource.isPlaying)
            {
                _backgroundSource.clip = backgroundLoop;
                _backgroundSource.volume = 0f;
                _backgroundSource.Play();
            }

            FadeBackground(backgroundVolume * SfxPlayer.MasterVolume, backgroundFadeIn, stopAtEnd: false);
        }

        private void FadeBackground(float target, float seconds, bool stopAtEnd)
        {
            if (_backgroundSource == null || !_backgroundSource.isPlaying)
            {
                return;
            }

            if (_backgroundFade != null)
            {
                StopCoroutine(_backgroundFade);
            }

            _backgroundFade = StartCoroutine(FadeBackgroundRoutine(target, seconds, stopAtEnd));
        }

        // Unscaled time, so slow-mo or a paused timeScale doesn't stall the fade.
        private System.Collections.IEnumerator FadeBackgroundRoutine(float target, float seconds, bool stopAtEnd)
        {
            var start = _backgroundSource.volume;
            for (var t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                _backgroundSource.volume = Mathf.Lerp(start, target, t / seconds);
                yield return null;
            }

            _backgroundSource.volume = target;
            if (stopAtEnd)
            {
                _backgroundSource.Stop();
            }

            _backgroundFade = null;
        }

        private void StopBackground()
        {
            if (_backgroundFade != null)
            {
                StopCoroutine(_backgroundFade);
                _backgroundFade = null;
            }

            if (_backgroundSource != null)
            {
                _backgroundSource.Stop();
            }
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

        // Parry reactions run their own input-set runner, never this
        // player's, so these only hear card inputs.
        private void OnInputAccepted(int setIndex, int inputIndex)
        {
            inputAccepted.Play();
        }

        private void OnSetFailed(InputSetFailure failure)
        {
            inputWrong.Play();
        }

        private void OnSetFinished(InputSetResult result)
        {
            if (result.Outcome == InputSetOutcome.Cleared)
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
