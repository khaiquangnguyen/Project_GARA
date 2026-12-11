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

        [Header("Enemy turn music")]
        [Tooltip("Plays during enemy turns only; player turns play the acting character's theme instead.")]
        [SerializeField]
        private AudioClip backgroundLoop;

        [Range(0f, 1f)]
        [SerializeField]
        private float backgroundVolume = 0.45f;

        [Tooltip("Real seconds every music fade takes at battle end.")]
        [Min(0f)]
        [SerializeField]
        private float backgroundFadeOut = 2f;

        [Header("Character themes")]
        [Tooltip("Volume of the acting player character's theme (Theme Music on its CharacterDefinition). A character with none plays no music on its turn.")]
        [Range(0f, 1f)]
        [SerializeField]
        private float themeVolume = 0.2f;

        [Tooltip("Real seconds the music blends when it changes at the start of a turn: the old music fades out while the new fades in.")]
        [Min(0f)]
        [SerializeField]
        private float themeCrossfade = 2f;

        [Header("Music during attacks")]
        [Tooltip("Music volume while a card executes (from before its inputs show until it resolves), as a share of normal: low so combat sounds come through. 0 silences it.")]
        [Range(0f, 1f)]
        [SerializeField]
        private float musicDuringAttack = 0.75f;

        [Tooltip("Real seconds the music takes to drop when a card starts executing.")]
        [Min(0f)]
        [SerializeField]
        private float attackDuckFade = 0.5f;

        [Tooltip("Real seconds the music takes to come back once the card has resolved.")]
        [Min(0f)]
        [SerializeField]
        private float attackRestoreFade = 0.75f;

        private readonly Dictionary<CombatParticipant, int> _lastAp = new();

        private AudioSource _backgroundSource;
        private Coroutine _backgroundFade;

        // Two players so one theme can fade out while the next fades in.
        private readonly AudioSource[] _themeSources = new AudioSource[2];
        private readonly Coroutine[] _themeFades = new Coroutine[2];
        // The player carrying the current theme, or -1 for none.
        private int _activeTheme = -1;
        // Whose turn it is: enemies start their cards without the confirm click.
        private bool _playerTurn;
        // Whether the card being performed plays an input set: only those
        // cheer a perfect.
        private bool _performingInputSet;
        // Where each theme left off, so a character's next turn picks it up
        // there instead of restarting it. Cleared each battle.
        private readonly Dictionary<AudioClip, float> _themeResumeTimes = new();
        private bool _battleActive;
        // The enemy loop's volume for this turn, before the attack duck.
        private float _backgroundLevel;
        private bool _attacking;

        private float Duck => _attacking ? musicDuringAttack : 1f;
        private float ThemeLevel => themeVolume * SfxPlayer.MasterVolume * Duck;

        private void OnEnable()
        {
            CombatSceneManager.BattleStarted += OnBattleStarted;
            CombatSceneManager.BattleEnded += OnBattleEnded;
            CombatSceneManager.TurnStarted += OnTurnStarted;
            CombatSceneManager.TurnEnded += OnTurnEnded;
            CombatSceneManager.SkillCardPerformingChanged += OnSkillCardPerformingChanged;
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
            CombatSceneManager.SkillCardPerformingChanged -= OnSkillCardPerformingChanged;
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
            StopThemeNow();
        }

        private void OnBattleStarted()
        {
            _lastAp.Clear();
            _themeResumeTimes.Clear();
            _battleActive = true;
            _attacking = false;
            _backgroundLevel = 0f;
            battleStart.Play();
            StartBackground();
        }

        private void OnBattleEnded(bool playerWon)
        {
            (playerWon ? victory : battleLost).Play();
            _battleActive = false;
            SetTheme(null, backgroundFadeOut);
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

            // Silent until a turn starts: enemy turns fade it in.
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
            _playerTurn = actor.IsPlayerControlled;
            (actor.IsPlayerControlled ? playerTurnStart : enemyTurnStart).Play();
            if (!_battleActive)
            {
                return;
            }

            // Player turns: the acting character's theme alone. Enemy turns:
            // the enemy loop alone. The music only changes here, so nothing
            // plays in between turns.
            if (actor.IsPlayerControlled)
            {
                _backgroundLevel = 0f;
                FadeBackground(0f, themeCrossfade, stopAtEnd: false);
                SetTheme(actor.definition != null ? actor.definition.themeMusic : null, themeCrossfade);
            }
            else
            {
                _backgroundLevel = backgroundVolume * SfxPlayer.MasterVolume;
                SetTheme(null, themeCrossfade);
                FadeBackground(_backgroundLevel * Duck, themeCrossfade, stopAtEnd: false);
            }
        }

        // Whatever music is on drops low while a card executes, then comes
        // back once it has resolved.
        private void OnSkillCardPerformingChanged(bool performing)
        {
            _attacking = performing;
            if (!_battleActive)
            {
                return;
            }

            var seconds = performing ? attackDuckFade : attackRestoreFade;
            FadeBackground(_backgroundLevel * Duck, seconds, stopAtEnd: false);
            // A theme mid-blend already fades toward ThemeLevel, duck included.
            if (_activeTheme >= 0 && _themeSources[_activeTheme].isPlaying && _themeFades[_activeTheme] == null)
            {
                FadeTheme(_activeTheme, () => ThemeLevel, seconds, stopAtEnd: false);
            }
        }

        private void OnTurnEnded(CombatParticipant actor)
        {
            turnEnd.Play();
        }

        // Blends from the playing theme to theme: the old one fades out while
        // the new one fades in, picking up where it left off. Null just fades
        // the playing one out.
        private void SetTheme(AudioClip theme, float fadeSeconds)
        {
            var active = _activeTheme >= 0 ? _themeSources[_activeTheme] : null;
            if (theme != null && active != null && active.isPlaying && active.clip == theme)
            {
                FadeTheme(_activeTheme, () => ThemeLevel, fadeSeconds, stopAtEnd: false);
                return;
            }

            if (active != null && active.isPlaying)
            {
                FadeTheme(_activeTheme, () => 0f, fadeSeconds, stopAtEnd: true);
            }

            if (theme == null)
            {
                _activeTheme = -1;
                return;
            }

            var next = _activeTheme == 0 ? 1 : 0;
            var source = ThemeSource(next);
            // Still fading out this same theme: bring it back up from there.
            if (!(source.isPlaying && source.clip == theme))
            {
                if (_themeFades[next] != null)
                {
                    StopCoroutine(_themeFades[next]);
                    _themeFades[next] = null;
                }

                if (source.isPlaying)
                {
                    _themeResumeTimes[source.clip] = source.time;
                    source.Stop();
                }

                source.clip = theme;
                source.volume = 0f;
                source.time = _themeResumeTimes.TryGetValue(theme, out var time) && time < theme.length ? time : 0f;
                source.Play();
            }

            _activeTheme = next;
            FadeTheme(next, () => ThemeLevel, fadeSeconds, stopAtEnd: false);
        }

        private AudioSource ThemeSource(int index)
        {
            if (_themeSources[index] == null)
            {
                var source = gameObject.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.loop = true;
                source.spatialBlend = 0f;
                _themeSources[index] = source;
            }

            return _themeSources[index];
        }

        private void FadeTheme(int index, System.Func<float> target, float seconds, bool stopAtEnd)
        {
            if (_themeFades[index] != null)
            {
                StopCoroutine(_themeFades[index]);
            }

            _themeFades[index] = StartCoroutine(FadeThemeRoutine(index, target, seconds, stopAtEnd));
        }

        private System.Collections.IEnumerator FadeThemeRoutine(int index, System.Func<float> target, float seconds, bool stopAtEnd)
        {
            var source = _themeSources[index];
            yield return FadeVolume(source, target, seconds);
            if (stopAtEnd)
            {
                _themeResumeTimes[source.clip] = source.time;
                source.Stop();
            }

            _themeFades[index] = null;
        }

        // Unscaled time, so slow-mo or a paused timeScale doesn't stall it.
        // The target is read every frame, so a duck mid-fade is followed.
        private static System.Collections.IEnumerator FadeVolume(AudioSource source, System.Func<float> target, float seconds)
        {
            var start = source.volume;
            for (var t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                source.volume = Mathf.Lerp(start, target(), t / seconds);
                yield return null;
            }

            source.volume = target();
        }

        private void StopThemeNow()
        {
            for (var i = 0; i < _themeSources.Length; i++)
            {
                if (_themeFades[i] != null)
                {
                    StopCoroutine(_themeFades[i]);
                    _themeFades[i] = null;
                }

                if (_themeSources[i] != null)
                {
                    _themeSources[i].Stop();
                }
            }

            _activeTheme = -1;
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
            _performingInputSet = false;
            if (_playerTurn)
            {
                cardConfirm.Play();
            }
        }

        private void OnInputPhaseEnded(SkillPerformance performance)
        {
            // Only a player's perfect on an input set card cheers (enemies
            // always perform perfectly).
            if (_playerTurn && _performingInputSet && !performance.WasAborted && performance.Tier == SkillPerformanceTier.Perfect)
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
                // Enemies always hit perfectly: theirs sound as plain hits.
                case RhythmJudgement.Perfect:
                    (_playerTurn && notePerfect.IsSet ? notePerfect : noteHit).Play();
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
            _performingInputSet = true;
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
