using System;
using System.Collections;
using System.Collections.Generic;
using GARA.Characters;
using GARA.InputSets;
using GARA.Rhythm;
using MoreMountains.Feedbacks;
using MoreMountains.Tools;
using UnityEngine;
using UnityEngine.Serialization;

namespace GARA.Combat
{
    // Presentation of the combat: the turn-order strip, the turn/special
    // announcements, the per-character targeting effects, and the minigame
    // visual drivers. Each slot's own TurnAvatar (and each announcement's
    // own GameObject) owns how it actually renders — this part only drives
    // them, so any individual visual can change without this needing to.
    // The visual drivers are fed by any player's static started/ended
    // events, so whoever plays a minigame (a character's skill card, or the
    // Combat Scene Development window) is presented the same way.
    public partial class CombatSceneManager
    {
        [Header("Overlay")]
        [Tooltip("Exactly 6 slots, left to right — slot 0 is always the current turn, since the queue itself shifts left as turns are consumed.")]
        [SerializeField] private TurnAvatar[] turnOrderSlots = new TurnAvatar[6];

        [Tooltip("The acting player's hand, one per CombatParticipant hand slot: 6 loadout slots, then the extra ones (7th, 8th).")]
        [SerializeField] private SkillCardSlot[] skillCardSlots = new SkillCardSlot[CombatParticipant.LoadoutSlotCount];

        [Tooltip("Shown at the start of a player-controlled turn, while the turn-order bar is up. Its own feedback switches it off.")]
        [SerializeField] private GameObject playerTurnAnnouncement;

        [Tooltip("Shown at the start of an AI turn, while the turn-order bar is up. Its own feedback switches it off.")]
        [SerializeField] private GameObject enemyTurnAnnouncement;

        // Per-character effect templates, one set per side — each taken
        // from that side's EffectDummy (PlayerEffectDummy/EnemyEffectDummy)
        // and cloned onto every character of that faction once combat
        // starts, so player and enemy characters can react differently.
        [Header("Player Character Effects")]
        [Tooltip("PlayerEffectDummy's OnNotTargetedEffect child.")]
        [FormerlySerializedAs("notTargetedEffectTemplate")]
        [SerializeField] private GameObject playerNotTargetedEffectTemplate;

        [Tooltip("PlayerEffectDummy's OnNotTargetedShrinkEffect child.")]
        [FormerlySerializedAs("notTargetedShrinkEffectTemplate")]
        [SerializeField] private GameObject playerNotTargetedShrinkEffectTemplate;

        [Tooltip("PlayerEffectDummy's OnHitEffect child.")]
        [FormerlySerializedAs("hitEffectTemplate")]
        [SerializeField] private GameObject playerHitEffectTemplate;

        [Tooltip("PlayerEffectDummy's OnDamageNumberEffect child. Leave empty for no numbers on this side.")]
        [SerializeField] private GameObject playerDamageNumberEffectTemplate;

        [Tooltip("PlayerEffectDummy's OnParrySuccessEffect child.")]
        [SerializeField] private GameObject playerParrySuccessEffectTemplate;

        [Tooltip("PlayerEffectDummy's OnParriedEffect child.")]
        [SerializeField] private GameObject playerParriedEffectTemplate;

        [Tooltip("PlayerEffectDummy's OnJumpSuccessEffect child.")]
        [SerializeField] private GameObject playerJumpSuccessEffectTemplate;

        [Tooltip("PlayerEffectDummy's OnEvadeSuccessEffect child.")]
        [SerializeField] private GameObject playerEvadeSuccessEffectTemplate;

        [Tooltip("PlayerEffectDummy's OnInvulnerableBlockEffect child.")]
        [SerializeField] private GameObject playerInvulnerableBlockEffectTemplate;

        [Tooltip("PlayerEffectDummy's OnActiveActorEffect child.")]
        [SerializeField] private GameObject playerActiveActorEffectTemplate;

        [Tooltip("PlayerEffectDummy's OnNoirifiedEffect child.")]
        [SerializeField] private GameObject playerNoirifiedEffectTemplate;

        [Tooltip("PlayerEffectDummy's OnExorcisedEffect child.")]
        [SerializeField] private GameObject playerExorcisedEffectTemplate;

        [Header("Enemy Character Effects")]
        [Tooltip("EnemyEffectDummy's OnNotTargetedEffect child.")]
        [SerializeField] private GameObject enemyNotTargetedEffectTemplate;

        [Tooltip("EnemyEffectDummy's OnNotTargetedShrinkEffect child.")]
        [SerializeField] private GameObject enemyNotTargetedShrinkEffectTemplate;

        [Tooltip("EnemyEffectDummy's OnHitEffect child.")]
        [SerializeField] private GameObject enemyHitEffectTemplate;

        [Tooltip("EnemyEffectDummy's OnDamageNumberEffect child. Leave empty for no numbers on this side.")]
        [SerializeField] private GameObject enemyDamageNumberEffectTemplate;

        [Tooltip("EnemyEffectDummy's OnParrySuccessEffect child.")]
        [SerializeField] private GameObject enemyParrySuccessEffectTemplate;

        [Tooltip("EnemyEffectDummy's OnParriedEffect child.")]
        [SerializeField] private GameObject enemyParriedEffectTemplate;

        [Tooltip("EnemyEffectDummy's OnJumpSuccessEffect child.")]
        [SerializeField] private GameObject enemyJumpSuccessEffectTemplate;

        [Tooltip("EnemyEffectDummy's OnEvadeSuccessEffect child.")]
        [SerializeField] private GameObject enemyEvadeSuccessEffectTemplate;

        [Tooltip("EnemyEffectDummy's OnInvulnerableBlockEffect child.")]
        [SerializeField] private GameObject enemyInvulnerableBlockEffectTemplate;

        [Tooltip("EnemyEffectDummy's OnActiveActorEffect child.")]
        [SerializeField] private GameObject enemyActiveActorEffectTemplate;

        [Tooltip("EnemyEffectDummy's OnNoirifiedEffect child.")]
        [SerializeField] private GameObject enemyNoirifiedEffectTemplate;

        [Tooltip("EnemyEffectDummy's OnExorcisedEffect child.")]
        [SerializeField] private GameObject enemyExorcisedEffectTemplate;

        [Header("Status Bars")]
        [Tooltip("Spawned under every character (both sides) at battle start; always shown until that character is defeated.")]
        [FormerlySerializedAs("playerStatusBarPrefab")]
        [SerializeField] private StatusBarView statusBarPrefab;

        [Tooltip("Enemy-side characters' bar: HP only, since enemies have no AP to show. Falls back to statusBarPrefab when empty.")]
        [SerializeField] private StatusBarView enemyStatusBarPrefab;

        [Tooltip("From the character's starting spot, used when its definition has no statusBarAnchor.")]
        [FormerlySerializedAs("playerStatusBarOffset")]
        [SerializeField] private Vector3 statusBarOffset = new(-0.56f, -0.81f, 0f);

        [Header("Turn Order Bar")]
        [Tooltip("Played when a skill card starts performing or a turn is announced: pulls the turn-order bar (panel and avatars) up off the screen.")]
        [SerializeField] private MMF_Player turnOrderBarHideFeedback;

        [Tooltip("Played once that skill card or announcement is done (or aborted): pushes the turn-order bar back down.")]
        [SerializeField] private MMF_Player turnOrderBarShowFeedback;

        [Header("Minigame Visual Drivers")]

        [Tooltip("Scene instance of the RhythmVisualDriver prefab — shown whenever any rhythm sequence starts.")]
        [SerializeField] private RhythmVisualDriver rhythmVisualDriver;

        [Tooltip("Scene instance of the InputSetVisualDriver prefab — shown whenever any input set collection starts.")]
        [SerializeField] private InputSetVisualDriver inputSetVisualDriver;

        // The ViewShake prefab's shakers, which move the whole rendered view.
        // They hold no shake settings of their own: whoever shakes the view
        // sends them — a Position / Rotation Shake feedback on channel 10 with
        // no target shaker (from any prefab), or the Combat Scene Development
        // window's View Shake test, which calls them directly.
        [Header("View Shake")]
        [SerializeField] private MMPositionShaker viewPositionShaker;
        [SerializeField] private MMRotationShaker viewRotationShaker;

        [Tooltip("Played when a bar (one set) of a skill's input set is cleared.")]
        [SerializeField] private ViewShakeSpec inputSetBarShake = new()
        {
            positionRange = 20f, positionDuration = 0.2f, positionSpeed = 25f,
            rotationRange = 1f, rotationDuration = 0.2f, rotationSpeed = 25f
        };

        private bool _hasClonedCharacterEffects;

        private readonly Dictionary<CombatParticipant, StatusBarView> _statusBars = new();

        private readonly HashSet<CombatParticipant> _targetDisplayTargets = new();

        private IReadOnlyList<CombatParticipant> _upcomingTurns = Array.Empty<CombatParticipant>();

        private bool _isTurnOrderBarHidden;
        private Coroutine _turnOrderBarMove;
        private bool _isAnnouncingTurn;
        private Coroutine _turnAnnouncement;

        // From an AI's card until its turn ends, so the bar doesn't drop
        // only to go straight back up for the next announcement.
        private bool _isAiCardTurn;

        private bool _isSkillCardPerforming;
        private bool _isInputSetTimerShown;
        private bool _isRhythmTimerShown;

        private void EnableOverlay()
        {
            RhythmSequencePlayer.AnySequenceStarted += ShowRhythmSequence;
            RhythmSequencePlayer.AnySequenceEnded += HideRhythmSequence;
            InputSetCollectionPlayer.AnySetCollectionStarted += ShowInputSetCollection;
            InputSetCollectionPlayer.AnySetCollectionEnded += HideInputSetCollection;
            if (inputSetVisualDriver != null)
            {
                inputSetVisualDriver.TimersShownChanged += OnInputSetTimersShownChanged;
            }

            if (rhythmVisualDriver != null)
            {
                rhythmVisualDriver.TimerShownChanged += OnRhythmTimerShownChanged;
            }

            foreach (var slot in skillCardSlots)
            {
                if (slot != null)
                {
                    slot.Clicked += OnSkillCardSlotClicked;
                    slot.HoverEntered += OnSkillCardSlotHoverEntered;
                }
            }

            CombatParticipant.HpChanged += RefreshStatusBar;
            CombatParticipant.ApChanged += RefreshStatusBar;
            CombatParticipant.ApChanged += RefreshSkillCardUsability;
            CombatParticipant.PassiveCounterChanged += RefreshStatusBar;
        }

        private void DisableOverlay()
        {
            RhythmSequencePlayer.AnySequenceStarted -= ShowRhythmSequence;
            RhythmSequencePlayer.AnySequenceEnded -= HideRhythmSequence;
            InputSetCollectionPlayer.AnySetCollectionStarted -= ShowInputSetCollection;
            InputSetCollectionPlayer.AnySetCollectionEnded -= HideInputSetCollection;
            if (inputSetVisualDriver != null)
            {
                inputSetVisualDriver.TimersShownChanged -= OnInputSetTimersShownChanged;
            }

            if (rhythmVisualDriver != null)
            {
                rhythmVisualDriver.TimerShownChanged -= OnRhythmTimerShownChanged;
            }

            foreach (var slot in skillCardSlots)
            {
                if (slot != null)
                {
                    slot.Clicked -= OnSkillCardSlotClicked;
                    slot.HoverEntered -= OnSkillCardSlotHoverEntered;
                }
            }

            CombatParticipant.HpChanged -= RefreshStatusBar;
            CombatParticipant.ApChanged -= RefreshStatusBar;
            CombatParticipant.ApChanged -= RefreshSkillCardUsability;
            CombatParticipant.PassiveCounterChanged -= RefreshStatusBar;
        }

        private void RefreshTurnOrder(IReadOnlyList<CombatParticipant> upcoming)
        {
            // First time the turn order is populated, every character has
            // definitely finished spawning (BeginBattle only runs once
            // CombatManager's GenerateParticipants is fully done) — the
            // reliable moment to clone the per-character effects onto each
            // of them.
            if (!_hasClonedCharacterEffects)
            {
                // The fade and shrink are just not-targeted effects reacting
                // to TargetedStateEvent — leaving one off every character
                // turns it off, while the event itself still broadcasts.
                if (fadeIfNotTargeted)
                {
                    TargetedStateEvent.NotTargetedOpacity = notTargetedOpacity;
                    CloneEffectOntoEveryCharacter(playerNotTargetedEffectTemplate, enemyNotTargetedEffectTemplate);
                }

                if (shrinkIfNotTargeted)
                {
                    CloneEffectOntoEveryCharacter(playerNotTargetedShrinkEffectTemplate, enemyNotTargetedShrinkEffectTemplate);
                }

                CloneEffectOntoEveryCharacter(playerHitEffectTemplate, enemyHitEffectTemplate);
                CloneEffectOntoEveryCharacter(playerDamageNumberEffectTemplate, enemyDamageNumberEffectTemplate);
                CloneEffectOntoEveryCharacter(playerParrySuccessEffectTemplate, enemyParrySuccessEffectTemplate);
                CloneEffectOntoEveryCharacter(playerParriedEffectTemplate, enemyParriedEffectTemplate);
                CloneEffectOntoEveryCharacter(playerJumpSuccessEffectTemplate, enemyJumpSuccessEffectTemplate);
                CloneEffectOntoEveryCharacter(playerEvadeSuccessEffectTemplate, enemyEvadeSuccessEffectTemplate);
                CloneEffectOntoEveryCharacter(playerInvulnerableBlockEffectTemplate, enemyInvulnerableBlockEffectTemplate);
                CloneEffectOntoEveryCharacter(playerActiveActorEffectTemplate, enemyActiveActorEffectTemplate);
                CloneEffectOntoEveryCharacter(playerNoirifiedEffectTemplate, enemyNoirifiedEffectTemplate);
                CloneEffectOntoEveryCharacter(playerExorcisedEffectTemplate, enemyExorcisedEffectTemplate);
                SpawnStatusBars();
                _hasClonedCharacterEffects = true;
            }

            _upcomingTurns = upcoming;

            // Still withdrawing: the order changes once it's out of sight.
            if (!_isAnnouncingTurn || IsTurnOrderBarUp)
            {
                ShowUpcomingTurns();
            }
        }

        private void ShowUpcomingTurns()
        {
            for (var i = 0; i < turnOrderSlots.Length; i++)
            {
                var slot = turnOrderSlots[i];
                if (slot == null)
                {
                    continue;
                }

                var participant = i < _upcomingTurns.Count ? _upcomingTurns[i] : null;
                slot.SetPortraits(participant?.Portrait, participant?.QueuedPortrait);
                slot.SetCurrent(i == 0);
            }
        }

        // Each character gets its own side's template — a side with none
        // assigned simply goes without that effect.
        private void CloneEffectOntoEveryCharacter(GameObject playerTemplate, GameObject enemyTemplate)
        {
            foreach (var (participant, executor) in _executors)
            {
                var effectTemplate = participant.faction == FactionTag.Player ? playerTemplate : enemyTemplate;
                if (effectTemplate != null)
                {
                    Instantiate(effectTemplate, executor.transform, false);
                }
            }
        }

        // Unanchored bars stay at the starting spot, so lunges don't drag them.
        private void SpawnStatusBars()
        {
            if (statusBarPrefab == null)
            {
                return;
            }

            foreach (var (participant, executor) in _executors)
            {
                var definition = executor.GetComponent<CharacterDefinition>();
                var anchor = definition != null ? definition.statusBarAnchor : null;
                // By slot side: a charmed enemy keeps its HP-only bar.
                var prefab = participant.faction == FactionTag.Enemy && enemyStatusBarPrefab != null ? enemyStatusBarPrefab : statusBarPrefab;
                var bar = anchor != null
                    ? Instantiate(prefab, anchor, false)
                    : Instantiate(prefab, executor.transform.position + statusBarOffset, Quaternion.identity, transform);
                _statusBars[participant] = bar;
                RefreshStatusBar(participant);
            }

            RefreshStatusBarVisibility();
        }

        private void RefreshStatusBar(CombatParticipant participant)
        {
            if (_statusBars.TryGetValue(participant, out var bar) && bar != null)
            {
                var stats = participant.GetCurrentStats();
                bar.SetHp(participant.currentHp, stats.MaxHp.Value);
                bar.SetAp(participant.currentAp, stats.MaxAp.Value);
                bar.SetCounter(participant.Passives.TryGetCounter(out var counter) ? counter : null);
            }
        }

        // Every character's bar (HP + AP; enemies' HP only) shows all the
        // time, on both sides; hidden only for the defeated and for anyone
        // stepped back (they're background while retreated).
        private void RefreshStatusBarVisibility()
        {
            foreach (var (participant, bar) in _statusBars)
            {
                var show = !participant.IsDefeated && !_retreated.Contains(participant);
                if (bar != null && bar.gameObject.activeSelf != show)
                {
                    bar.gameObject.SetActive(show);
                }
            }
        }

        // Records the participants per-character target displays show on
        // (none today); new target-only displays get toggled here.
        private void ShowTargetDisplays(IEnumerable<CombatParticipant> targets)
        {
            _targetDisplayTargets.Clear();
            _targetDisplayTargets.UnionWith(targets);
            RefreshStatusBarVisibility();
        }

        private void HideTargetDisplays()
        {
            ShowTargetDisplays(Array.Empty<CombatParticipant>());
        }

        // Empty on AI-controlled turns.
        private void RefreshSkillCardSlots(CombatParticipant actor)
        {
            var showHand = actor != null && actor.IsPlayerControlled;
            for (var i = 0; i < skillCardSlots.Length; i++)
            {
                var slot = skillCardSlots[i];
                if (slot == null)
                {
                    continue;
                }

                if (showHand && actor.TryGetSkillCard(i, out var card))
                {
                    slot.Show(card, CanAfford(actor, card));
                }
                else
                {
                    slot.Clear();
                }

                slot.SetHighlighted(false);
            }
        }

        // Re-picks each shown card's usable/unusable frame as AP moves.
        private void RefreshSkillCardUsability(CombatParticipant participant)
        {
            if (participant != _actor || !participant.IsPlayerControlled)
            {
                return;
            }

            for (var i = 0; i < skillCardSlots.Length; i++)
            {
                if (skillCardSlots[i] != null && participant.TryGetSkillCard(i, out var card))
                {
                    skillCardSlots[i].SetUsable(CanAfford(participant, card));
                }
            }
        }

        // Same as highlighting the card and pressing Enter; ignored while a
        // card is targeting, mid-minigame or resolving (see CanAct).
        private void OnSkillCardSlotClicked(SkillCardSlot slot)
        {
            var index = System.Array.IndexOf(skillCardSlots, slot);
            if (index >= 0 && CanAct() && SetCardHighlight(index))
            {
                _isCardHighlightFromPointer = true;
                TryUseSkillCard(index);
            }
        }

        // Hovering a card selects it, the same selection A/D and the arrows
        // move; it drops once the pointer leaves the card and its popup (see
        // RefreshPointerCardHighlight). Ignored whenever card selection is
        // (see CanAct).
        private void OnSkillCardSlotHoverEntered(SkillCardSlot slot)
        {
            var index = System.Array.IndexOf(skillCardSlots, slot);
            if (index >= 0 && HighlightSkillCard(index))
            {
                _isCardHighlightFromPointer = true;
            }
        }

        // Undoes a pointer highlight once the pointer is off the card, its
        // info popup and that popup's status details. Keyboard/controller
        // highlights stay wherever the pointer is.
        private void RefreshPointerCardHighlight()
        {
            if (!_isCardHighlightFromPointer || _highlightedCardIndex < 0 || !CanAct())
            {
                return;
            }

            var slot = _highlightedCardIndex < skillCardSlots.Length ? skillCardSlots[_highlightedCardIndex] : null;
            if (slot == null || !slot.IsPointerOver())
            {
                ResetCardHighlight();
            }
        }

        private static bool CanAfford(CombatParticipant actor, SkillCardDefinition card)
        {
            return actor.CanPayAp(card) && card.CanUse(actor);
        }

        // Not enough AP: the card shakes like a missed input set.
        private void RejectUnpayableCard(int index)
        {
            var inputSets = skillCardInputHost != null ? skillCardInputHost.GetDriver<InputSetCollectionPlayer>() : null;
            if (inputSets != null && index < skillCardSlots.Length && skillCardSlots[index] != null)
            {
                skillCardSlots[index].Shake(inputSetVisualDriver, inputSets.MissPause);
            }

            SkillCardUnpayable?.Invoke();
        }

        // Outlines the hand slot whose card is being played (picked,
        // targeting or performing); -1 = none.
        private void SetPlayingCardSlot(int index)
        {
            for (var i = 0; i < skillCardSlots.Length; i++)
            {
                if (skillCardSlots[i] != null)
                {
                    skillCardSlots[i].SetPlaying(i == index);
                }
            }
        }

        // -1 highlights none.
        private void HighlightSkillCardSlot(int index)
        {
            for (var i = 0; i < skillCardSlots.Length; i++)
            {
                if (skillCardSlots[i] != null)
                {
                    skillCardSlots[i].SetHighlighted(i == index);
                }
            }
        }

        // Listeners (see OnActiveActorEffect) show or hide the current-actor
        // marker.
        private static void AnnounceActiveActor(CombatParticipant actor, bool isActive)
        {
            if (actor?.SceneRoot != null)
            {
                MMEventManager.TriggerEvent(new ActiveActorStateEvent(actor.SceneRoot, isActive, actor.IsPlayerControlled));
            }
        }

        // Out of the way while a skill card performs, and whenever an input
        // set or rhythm timer is on screen (whoever started it), so the time-draining
        // bar has the top of the screen to itself.
        private void SetSkillCardPerforming(bool performing)
        {
            var changed = _isSkillCardPerforming != performing;
            _isSkillCardPerforming = performing;
            if (performing)
            {
                EndTurnAnnouncement();
            }

            RefreshTurnOrderBar();
            if (changed)
            {
                SkillCardPerformingChanged?.Invoke(performing);
            }
        }

        private void OnInputSetTimersShownChanged(bool shown)
        {
            _isInputSetTimerShown = shown;
            RefreshTurnOrderBar();
        }

        private void OnRhythmTimerShownChanged(bool shown)
        {
            _isRhythmTimerShown = shown;
            RefreshTurnOrderBar();
        }

        private bool ShouldHideTurnOrderBar =>
            _isSkillCardPerforming || _isInputSetTimerShown || _isRhythmTimerShown || _isAnnouncingTurn || _isAiCardTurn;

        private bool IsTurnOrderBarUp => _isTurnOrderBarHidden && _turnOrderBarMove == null;

        // The one way the bar moves; whatever needs it gone raises its flag
        // in ShouldHideTurnOrderBar and calls this.
        private void RefreshTurnOrderBar()
        {
            // Inactive during scene teardown (AbortActiveSkillCardSession runs from OnDisable), when it couldn't start its tweens.
            if (_turnOrderBarMove == null && _isTurnOrderBarHidden != ShouldHideTurnOrderBar && isActiveAndEnabled)
            {
                _turnOrderBarMove = StartCoroutine(MoveTurnOrderBar());
            }
        }

        // Each move plays out before the next: both start from an end
        // position, so cutting one short would make the bar jump.
        private IEnumerator MoveTurnOrderBar()
        {
            while (_isTurnOrderBarHidden != ShouldHideTurnOrderBar)
            {
                _isTurnOrderBarHidden = !_isTurnOrderBarHidden;
                var move = _isTurnOrderBarHidden ? turnOrderBarHideFeedback : turnOrderBarShowFeedback;
                if (move != null && move.gameObject.activeInHierarchy)
                {
                    move.PlayFeedbacks();
                }

                yield return new WaitWhile(() => move != null && move.IsPlaying);
            }

            _turnOrderBarMove = null;
        }

        // Pulls the bar up ahead of the next turn's announcement.
        private void WithdrawTurnOrderBarForAnnouncement()
        {
            StopTurnAnnouncement();
            _isAnnouncingTurn = true;
            RefreshTurnOrderBar();
        }

        // Bar up, "your turn" / "enemy turn", bar back down.
        private void AnnounceTurn(bool isPlayerTurn)
        {
            WithdrawTurnOrderBarForAnnouncement();
            _turnAnnouncement = StartCoroutine(PlayTurnAnnouncement(isPlayerTurn ? playerTurnAnnouncement : enemyTurnAnnouncement));
        }

        private IEnumerator PlayTurnAnnouncement(GameObject announcement)
        {
            yield return new WaitUntil(() => IsTurnOrderBarUp);
            ShowUpcomingTurns();
            if (announcement != null)
            {
                // Switches itself off once its feedback is done.
                announcement.SetActive(true);
                yield return new WaitWhile(() => announcement.activeInHierarchy);
            }

            _turnAnnouncement = null;
            EndTurnAnnouncement();
        }

        // Cuts the announcement short, if any; the bar is free to drop.
        private void EndTurnAnnouncement()
        {
            StopTurnAnnouncement();
            _isAnnouncingTurn = false;
            ShowUpcomingTurns();
            RefreshTurnOrderBar();
        }

        private void StopTurnAnnouncement()
        {
            if (_turnAnnouncement != null)
            {
                StopCoroutine(_turnAnnouncement);
                _turnAnnouncement = null;
            }

            foreach (var announcement in new[] { playerTurnAnnouncement, enemyTurnAnnouncement })
            {
                if (announcement != null)
                {
                    announcement.SetActive(false);
                }
            }
        }

        private void ShowRhythmSequence(RhythmSequenceRunner runner)
        {
            // The parry reaction holds the driver; it restores it when done.
            if (rhythmVisualDriver != null && !IsParryReactionActive && !_parryBarShown)
            {
                rhythmVisualDriver.Show(runner);
            }
        }

        private void HideRhythmSequence(RhythmSequenceRunner runner)
        {
            // The parry reaction holds the driver; it restores it when done.
            if (rhythmVisualDriver != null && !IsParryReactionActive && !_parryBarShown)
            {
                rhythmVisualDriver.Hide();
            }
        }

        private void ShowInputSetCollection(InputSetCollectionRunner runner)
        {
            runner.SetFinished += OnInputSetBarFinished;

            // The parry reaction holds the driver; it restores it when done.
            if (inputSetVisualDriver != null && !IsParryReactionActive)
            {
                inputSetVisualDriver.Show(runner);
            }
        }

        private void HideInputSetCollection(InputSetCollectionRunner runner)
        {
            runner.SetFinished -= OnInputSetBarFinished;

            // The parry reaction holds the driver; it restores it when done.
            if (inputSetVisualDriver != null && !IsParryReactionActive)
            {
                inputSetVisualDriver.Hide();
            }
        }

        private void OnInputSetBarFinished(InputSetResult result)
        {
            if (result.Outcome == InputSetOutcome.Cleared)
            {
                inputSetBarShake.Play(viewPositionShaker, viewRotationShaker);
            }
        }
    }
}
