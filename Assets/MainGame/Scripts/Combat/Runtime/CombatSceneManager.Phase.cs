using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GARA.Characters;
using MoreMountains.Tools;
using Spine.Unity;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GARA.Combat
{
    // The player-facing turn loop: one Combat Phase per turn, in which skill
    // cards are repeatable — each gated only by AP affordability and the
    // actor's executor being idle between uses — until the player ends the
    // phase with EndPhase (Space). A/D or the arrow keys move the card highlight and
    // UseSkill (Enter) selects the highlighted card; the same public calls (see
    // "Skill card selection" below) are open to any other driver. A
    // card can come from anywhere in the actor's combat loadout
    // (CombatParticipant.SkillCards), whatever its length. Using a card
    // first selects it and opens its targeting (see "Target picking"); it
    // only fires once its targets are confirmed. AI-controlled turns go to
    // PerformAiTurn (see .EnemyTurn) — no input is read for them.
    public partial class CombatSceneManager
    {
        // Raised the instant a stunned (food-coma'd) actor's turn is skipped
        // — carries the actor's portrait so UI can show a "turn skipped"
        // announcement.
        public static event Action<Sprite> TurnSkipped;

        // Raised whenever the highlighted skill card changes, including when
        // a player's phase begins. Carries the card's index in the actor's
        // list — -1 and a null card when the actor has no cards.
        public static event Action<int, SkillCardDefinition> HighlightedSkillCardChanged;

        // Raised whenever a picked-target card's targets change — when
        // picking starts, on every pick/undo, and (with an empty list) when
        // it's cancelled or completes. Carries the picks so far (repeats
        // included, in pick order) and how many are needed in total.
        public static event Action<IReadOnlyList<ICombatTarget>, int> SkillCardTargetsChanged;

        // The player tried to play a card without enough AP for it.
        public static event Action SkillCardUnpayable;

        public static event Action BattleStarted;

        // Carries whether the player's side won.
        public static event Action<bool> BattleEnded;

        public static event Action<CombatParticipant> TurnStarted;
        // True from the moment any card (player or enemy) starts executing,
        // before its inputs show, until it has resolved.
        public static event Action<bool> SkillCardPerformingChanged;
        public static event Action<CombatParticipant> TurnEnded;

        // The actor keeps the turn (e.g. Dancer's Encore).
        public static event Action<CombatParticipant> ExtraTurnGranted;

        private const int TurnOrderDisplaySlotCount = 6;

        [Header("Combat Phase")]
        [SerializeField] private InputActionAsset combatInputActions;
        [SerializeField] private TargetSelector targetSelector;
        [SerializeField] private SkillCardInputHost skillCardInputHost;
        [SerializeField] private float stunnedTurnDisplaySeconds = 0.6f;

        [Tooltip("Seconds between the battle being set up (characters spawned, turn order shown) and its first turn starting.")]
        [SerializeField] private float battleStartDelaySeconds = 1f;

        private BattleContext _battle;
        private Dictionary<CombatParticipant, AttackExecutor> _executors;
        private ISkillInputSession _activeSession;
        private PhaseActionState _phaseActionState;

        private InputAction _targetLeft;
        private InputAction _targetRight;
        private InputAction _endPhase;
        private InputAction _cancel;
        private InputAction _useSkill;
        private InputAction _skillLeft;
        private InputAction _skillRight;
        private InputAction _passiveAction;

        private CombatParticipant _actor;
        private AttackExecutor _actorExecutor;
        private bool _phaseActive;
        private int _highlightedCardIndex = -1;

        // The highlight came from the pointer (hover or click), so it drops
        // once the pointer leaves the card and its popup; keyboard/controller
        // highlights ignore the pointer.
        private bool _isCardHighlightFromPointer;

        // Target-picking state — only meaningful while
        // _phaseActionState == SkillCardTargeting.
        private SkillCardDefinition _targetingCard;
        private readonly List<ICombatTarget> _pickedTargets = new();
        private int _requiredTargetCount;
        private bool _allowRepeatTargets;

        // The mode of the stage being picked: the card's targetMode, or its
        // secondTargetMode once the first stage is done.
        private SpecialTargetMode _targetingMode;

        // Set while picking a card's second stage (picksSecondTargets): the
        // first stage's picks, and what it picked from, to undo back into it.
        private List<ICombatTarget> _firstStagePicks;
        private List<CombatParticipant> _firstStagePool;
        private int _firstStageRequired;
        private bool _firstStageAllowRepeats;

        private void AwakePhase()
        {
            var map = combatInputActions.FindActionMap("Combat");
            _targetLeft = map.FindAction("TargetLeft");
            _targetRight = map.FindAction("TargetRight");
            _endPhase = map.FindAction("EndPhase");
            _cancel = map.FindAction("Cancel");
            _useSkill = map.FindAction("UseSkill");
            _skillLeft = map.FindAction("SkillLeft");
            _skillRight = map.FindAction("SkillRight");
            _passiveAction = map.FindAction("PassiveAction");
            _jump = map.FindAction("Jump");
        }

        private void EnablePhase()
        {
            _targetLeft.performed += OnTargetLeft;
            _targetRight.performed += OnTargetRight;
            _endPhase.performed += OnEndCombatPhase;
            _cancel.performed += OnCancel;
            _useSkill.performed += OnUseSkill;
            _skillLeft.performed += OnSkillLeft;
            _skillRight.performed += OnSkillRight;
            _passiveAction.performed += OnPassiveAction;

            EnableParry();
            EnableJump();
            CombatParticipant.Defeated += OnParticipantDefeated;
            CombatParticipant.StatusApplied += OnParticipantStatusApplied;

            combatInputActions.FindActionMap("Combat").Enable();
        }

        private void DisablePhase()
        {
            _targetLeft.performed -= OnTargetLeft;
            _targetRight.performed -= OnTargetRight;
            _endPhase.performed -= OnEndCombatPhase;
            _cancel.performed -= OnCancel;
            _useSkill.performed -= OnUseSkill;
            _skillLeft.performed -= OnSkillLeft;
            _skillRight.performed -= OnSkillRight;
            _passiveAction.performed -= OnPassiveAction;

            DisableParry();
            DisableJump();
            CombatParticipant.Defeated -= OnParticipantDefeated;
            CombatParticipant.StatusApplied -= OnParticipantStatusApplied;

            combatInputActions.FindActionMap("Combat").Disable();

            AbortActiveSkillCardSession();
            UnbindNoirWorld();
        }

        // Called by CombatManager once every participant is spawned and bound.
        public void BeginBattle(BattleContext battle, Dictionary<CombatParticipant, AttackExecutor> executors)
        {
            _battle = battle;
            _executors = executors;
            MeasureIdleBodies();
            AssignRestingOrders();
            BindNoirWorld(_battle.NoirWorld);

            foreach (var participant in _battle.AllParticipants)
            {
                participant.SetAp(startingAp);
                participant.turnsStarted = 0;
                participant.NotifyBattleStarted(_battle.QueryFor(participant));
            }

            _battle.InitializeTurnOrder();
            RaiseTurnOrderChanged();
            StartCoroutine(BeginFirstPhaseAfterDelay());
        }

        private IEnumerator BeginFirstPhaseAfterDelay()
        {
            BattleStarted?.Invoke();
            yield return new WaitForSeconds(battleStartDelaySeconds);
            BeginPhaseForCurrentActor();
        }

        // Safety rail: cuts short whatever skill-card input session is
        // running (if any) and resets the flow back to Regular. Called from
        // EndCombatPhase and OnDisable so a phase never ends, and this
        // component never gets disabled, mid-minigame.
        private void AbortActiveSkillCardSession()
        {
            AbortParryReaction();
            CancelAttackAfterRetreat();
            if (_activeSession != null)
            {
                _activeSession.Abort();
                _activeSession = null;
            }

            ClearTargetPicking();
            EndSkillCardOffer();
            EndSkillCardUpgrade();
            HideTargetDisplays();
            EndPerformance();
            SnapRetreatedBack();
            SetPlayingCardSlot(-1);
            SetSkillCardPerforming(false);
            _phaseActionState = PhaseActionState.Regular;
            EndDebugPlay();
        }

        // Drops the just-defeated participant from whatever's currently
        // selectable (a no-op if it wasn't in the pool) and refreshes the
        // turn-order display — fires the instant a participant dies,
        // regardless of whose turn it is or what killed them.
        // The defeated leave everything: target picking, the turn order
        // and every per-character display (status bar, status
        // icons, active-actor marker). The body stays, playing its death.
        private void OnParticipantDefeated(CombatParticipant participant)
        {
            targetSelector.RemoveCandidate(participant);
            if (IsPickingSkillCardTargets)
            {
                RefreshTargetPreview();
            }
            else
            {
                ShowTargetDisplays(_targetDisplayTargets.ToArray());
            }

            if (participant == _actor)
            {
                AnnounceActiveActor(participant, false);
            }

            // Defeated fires mid-hit, so the damage source is the killer.
            NotifyPassivesOfDefeat(participant, CombatParticipant.DamageSource);

            RaiseTurnOrderChanged();
        }

        // Slot 0 is always whoever's turn it currently is — the queue
        // itself shifts left as each turn is consumed, rather than a fixed
        // per-round slot being highlighted in place.
        // A status (e.g. food coma) may have changed Speed.
        private void OnParticipantStatusApplied(CombatParticipant target, StatusEffectInstance status)
        {
            _battle.RecalculateTurnOrder();
            RaiseTurnOrderChanged();

            foreach (var participant in _battle.AllParticipants)
            {
                if (!participant.IsDefeated)
                {
                    participant.Passives.NotifyStatusApplied(participant, target, status);
                }
            }
        }

        private void RaiseTurnOrderChanged()
        {
            RefreshTurnOrder(_battle.GetUpcomingQueue(TurnOrderDisplaySlotCount));
        }

        // ---- Skill card selection ----
        // Input-agnostic: nothing here reads input. Whatever drives card
        // selection (shortcut keys, a card-hand UI, ...) calls these. Every
        // call is a no-op returning false outside a player's actionable
        // moment (see CanSelectSkillCards).

        // True while the current player actor can highlight/use cards —
        // their Combat Phase is active and no card is mid-minigame/swing.
        public bool CanSelectSkillCards => CanAct();

        // The current actor's combat loadout — empty when nobody's acting.
        public IReadOnlyList<SkillCardDefinition> CurrentSkillCards =>
            _actor != null ? _actor.SkillCards : Array.Empty<SkillCardDefinition>();

        // Hand slot (see CombatParticipant.HandSlotCount), or -1 when there's
        // nothing to highlight.
        public int HighlightedSkillCardIndex => _highlightedCardIndex;

        public bool HighlightSkillCard(int index)
        {
            return CanAct() && SetCardHighlight(index);
        }

        // Moves the highlight by step (e.g. -1/+1), wrapping around at
        // either end of the hand.
        public bool MoveSkillCardHighlight(int step)
        {
            return CanAct() && StepCardHighlight(step);
        }

        // Skips empty hand slots. With nothing focused, either direction
        // focuses the first card instead of moving.
        private bool StepCardHighlight(int step)
        {
            const int count = CombatParticipant.HandSlotCount;
            var index = _highlightedCardIndex;
            if (index < 0)
            {
                index = -1;
                step = 1;
            }

            for (var i = 0; i < count; i++)
            {
                index = ((index + step) % count + count) % count;
                if (SetCardHighlight(index))
                {
                    _isCardHighlightFromPointer = false;
                    return true;
                }
            }

            return false;
        }

        // Highlights the card too, so a direct use and a highlight-then-use
        // leave the same highlight behind.
        public bool UseSkillCard(int index)
        {
            return CanAct() && SetCardHighlight(index) && TryUseSkillCard(index);
        }

        public bool UseHighlightedSkillCard()
        {
            return TryUseSkillCard(_highlightedCardIndex);
        }

        // ---- Target picking ----
        // Using a card enters SkillCardTargeting over the card's pool: One/
        // Multi pick RequiredSkillCardTargetCount times off the selector's
        // cursor, All selects the whole pool and needs one confirm. The card
        // fires on the last pick, and resources are only spent then, so
        // cancelling costs nothing. Target displays (none today) show
        // only for whoever's currently selected. A card that picksSecondTargets
        // then picks again from its secondTargetMode (the first stage's picks
        // stay marked); undoing past the second stage's first pick goes back
        // into the first stage. The card gets both stages' picks, in order.

        public bool IsPickingSkillCardTargets => _phaseActionState == PhaseActionState.SkillCardTargeting;

        public IReadOnlyList<ICombatTarget> PickedSkillCardTargets => _pickedTargets;

        public int RequiredSkillCardTargetCount => IsPickingSkillCardTargets ? _requiredTargetCount : 0;

        // Adds the selector's current target. Fails without a repeat mode if
        // that character has already been picked.
        public bool PickSkillCardTarget()
        {
            if (!IsPickingSkillCardTargets || !targetSelector.HasCandidates)
            {
                return false;
            }

            if (_targetingMode.IsAll())
            {
                _pickedTargets.AddRange(targetSelector.Candidates);
            }
            else
            {
                var target = targetSelector.CurrentTarget;
                if (!_allowRepeatTargets && _pickedTargets.Contains(target))
                {
                    return false;
                }

                _pickedTargets.Add(target);
            }

            if (!_targetingMode.IsAll() && _pickedTargets.Count < _requiredTargetCount)
            {
                OnPickedTargetsChanged();
                return true;
            }

            if (_targetingCard.picksSecondTargets && _firstStagePicks == null && TryBeginSecondTargetStage())
            {
                return true;
            }

            var card = _targetingCard;
            var targets = _firstStagePicks != null ? _firstStagePicks.Concat(_pickedTargets).ToArray() : _pickedTargets.ToArray();
            ClearTargetPicking();
            _phaseActionState = PhaseActionState.Regular;
            if (!CommitSkillCard(card, targets))
            {
                SetPlayingCardSlot(-1);
                return false;
            }

            return true;
        }

        public bool UndoSkillCardTarget()
        {
            if (!IsPickingSkillCardTargets)
            {
                return false;
            }

            if (_pickedTargets.Count == 0)
            {
                return ReturnToFirstTargetStage();
            }

            _pickedTargets.RemoveAt(_pickedTargets.Count - 1);
            OnPickedTargetsChanged();
            return true;
        }

        // Starts the second stage over the card's secondTargetMode. False
        // (the card fires on the first stage's picks alone) if that pool
        // has nobody.
        private bool TryBeginSecondTargetStage()
        {
            var card = _targetingCard;
            var pool = LivingPoolFor(_actor, card, card.secondTargetMode, false, out var allowRepeats);
            var required = RequiredTargetCount(card, card.secondTargetMode, pool.Count, allowRepeats);
            if (required == 0)
            {
                return false;
            }

            _firstStagePicks = new List<ICombatTarget>(_pickedTargets);
            _firstStagePool = targetSelector.Candidates.ToList();
            _firstStageRequired = _requiredTargetCount;
            _firstStageAllowRepeats = _allowRepeatTargets;
            BeginTargetStage(card.secondTargetMode, pool, required, allowRepeats);
            return true;
        }

        // From the second stage with nothing picked yet: back into the first,
        // its last pick undone (all of them, for an All mode's one confirm).
        private bool ReturnToFirstTargetStage()
        {
            if (_firstStagePicks == null)
            {
                return false;
            }

            var picks = _firstStagePicks;
            _firstStagePicks = null;
            BeginTargetStage(_targetingCard.TargetModeFor(_actor), _firstStagePool, _firstStageRequired, _firstStageAllowRepeats);
            if (!_targetingMode.IsAll() && picks.Count > 1)
            {
                _pickedTargets.AddRange(picks.Take(picks.Count - 1));
            }

            OnPickedTargetsChanged();
            return true;
        }

        // Drops every pick and returns to Regular without using the card.
        public bool CancelSkillCardTargeting()
        {
            if (!IsPickingSkillCardTargets)
            {
                return false;
            }

            ClearTargetPicking();
            _phaseActionState = PhaseActionState.Regular;
            SetPlayingCardSlot(-1);
            return true;
        }

        private void BeginTargetPicking(SkillCardDefinition card, List<CombatParticipant> pool, int requiredTargetCount, bool allowRepeats)
        {
            _targetingCard = card;
            _firstStagePicks = null;
            _phaseActionState = PhaseActionState.SkillCardTargeting;
            BeginTargetStage(card.TargetModeFor(_actor), pool, requiredTargetCount, allowRepeats);
        }

        private void BeginTargetStage(SpecialTargetMode mode, List<CombatParticipant> pool, int requiredTargetCount, bool allowRepeats)
        {
            _targetingMode = mode;
            _requiredTargetCount = requiredTargetCount;
            _allowRepeatTargets = allowRepeats;
            _pickedTargets.Clear();
            targetSelector.BeginSelection(pool, mode.IsAll());
            if (_firstStagePicks != null)
            {
                targetSelector.SetMarked(_firstStagePicks.OfType<CombatParticipant>());
            }

            RefreshTargetPreview();
            SkillCardTargetsChanged?.Invoke(_pickedTargets, _requiredTargetCount);
        }

        private void OnPickedTargetsChanged()
        {
            var marked = _firstStagePicks != null ? _firstStagePicks.Concat(_pickedTargets) : _pickedTargets;
            targetSelector.SetMarked(marked.OfType<CombatParticipant>());
            RefreshTargetPreview();
            SkillCardTargetsChanged?.Invoke(_pickedTargets, _requiredTargetCount);
        }

        private void RefreshTargetPreview()
        {
            ShowTargetDisplays(targetSelector.Selected);
        }

        // Discards every targeting visual — the indicators and the preview's
        // target displays. Runs before a card fires, so only its announced
        // targets' displays come back (see AnnounceTargetingForSkillCard).
        private void ClearTargetPicking()
        {
            if (_targetingCard == null)
            {
                return;
            }

            targetSelector.EndSelection();
            HideTargetDisplays();
            _targetingCard = null;
            _requiredTargetCount = 0;
            _allowRepeatTargets = false;
            _pickedTargets.Clear();
            _firstStagePicks = null;
            _firstStagePool = null;
            SkillCardTargetsChanged?.Invoke(_pickedTargets, 0);
        }

        private bool SetCardHighlight(int index)
        {
            if (!_actor.TryGetSkillCard(index, out var card))
            {
                return false;
            }

            _highlightedCardIndex = index;
            HighlightSkillCardSlot(index);
            HighlightedSkillCardChanged?.Invoke(index, card);
            return true;
        }

        // Card selection starts with nothing focused; the first move
        // (arrows / A/D) focuses the first card (see StepCardHighlight).
        private void ResetCardHighlight()
        {
            _highlightedCardIndex = -1;
            _isCardHighlightFromPointer = false;
            HighlightSkillCardSlot(-1);
            HighlightedSkillCardChanged?.Invoke(-1, null);
        }

        // A/D or Left/Right move the card (or offer choice) highlight, wrapping around.
        private void OnSkillLeft(InputAction.CallbackContext ctx)
        {
            if (IsOfferingSkillCard)
            {
                MoveSkillCardOfferChoice(-1);
                return;
            }

            if (MoveSkillCardUpgradeChoice(-1))
            {
                return;
            }

            MoveSkillCardHighlight(-1);
        }

        private void OnSkillRight(InputAction.CallbackContext ctx)
        {
            if (IsOfferingSkillCard)
            {
                MoveSkillCardOfferChoice(1);
                return;
            }

            if (MoveSkillCardUpgradeChoice(1))
            {
                return;
            }

            MoveSkillCardHighlight(1);
        }

        // Enter selects the highlighted card, or confirms a target/offer choice.
        private void OnUseSkill(InputAction.CallbackContext ctx)
        {
            if (IsPickingSkillCardTargets)
            {
                PickSkillCardTarget();
                return;
            }

            if (IsOfferingSkillCard)
            {
                ConfirmSkillCardOffer();
                return;
            }

            if (ConfirmSkillCardUpgrade())
            {
                return;
            }

            UseHighlightedSkillCard();
        }

        private void OnTargetLeft(InputAction.CallbackContext ctx)
        {
            if (IsPickingSkillCardTargets)
            {
                targetSelector.CycleLeft();
                RefreshTargetPreview();
            }
        }

        private void OnTargetRight(InputAction.CallbackContext ctx)
        {
            if (IsPickingSkillCardTargets)
            {
                targetSelector.CycleRight();
                RefreshTargetPreview();
            }
        }

        // Esc is a soft undo while picking — undoes the last pick, then
        // drops the card; skips a card offer. Otherwise it clears the card
        // selection (hover or A/D), back to nothing selected.
        private void OnCancel(InputAction.CallbackContext ctx)
        {
            if (IsOfferingSkillCard)
            {
                DeclineSkillCardOffer();
                return;
            }

            if (DeferSkillCardUpgrade())
            {
                return;
            }

            if (IsPickingSkillCardTargets)
            {
                if (!UndoSkillCardTarget())
                {
                    CancelSkillCardTargeting();
                }

                return;
            }

            if (_highlightedCardIndex >= 0)
            {
                ResetCardHighlight();
            }
        }

        // R uses the actor's passive action (e.g. the Gambler's slot
        // machine) — free, and only between cards.
        private void OnPassiveAction(InputAction.CallbackContext ctx)
        {
            UsePassiveAction();
        }

        public bool UsePassiveAction()
        {
            return CanAct() && _actor.TryUsePassiveAction(_battle.QueryFor(_actor));
        }

        // Space ends the phase.
        private void OnEndCombatPhase(InputAction.CallbackContext ctx)
        {
            EndTurn();
        }

        // Ends the acting player's phase, as Space does; false while it
        // can't act (e.g. mid-card).
        public bool EndTurn()
        {
            if (!CanAct())
            {
                return false;
            }

            EndCombatPhase();
            return true;
        }

        private bool CanAct()
        {
            return _phaseActive
                   && _actor != null
                   && _actor.IsPlayerControlled
                   && !_actorExecutor.IsBusy
                   && _phaseActionState == PhaseActionState.Regular;
        }

        // Selects the card and opens its targeting (see "Target picking") —
        // nothing fires or is spent yet. Fails if the card's unaffordable or
        // its pool is empty. While a card is targeting, mid-minigame or
        // resolving, card selection and EndPhase are ignored (see CanAct).
        private bool TryUseSkillCard(int index)
        {
            if (!CanAct() || !_actor.TryGetSkillCard(index, out var card))
            {
                return false;
            }

            if (!CanAfford(_actor, card))
            {
                if (!_actor.CanPayAp(card))
                {
                    RejectUnpayableCard(index);
                }

                return false;
            }

            var pool = LivingPoolFor(_actor, card, out var allowRepeats);
            var requiredTargetCount = RequiredTargetCount(card, card.TargetModeFor(_actor), pool.Count, allowRepeats);
            if (requiredTargetCount == 0)
            {
                return false;
            }

            // Outlined as played from here until it finishes (or targeting is
            // cancelled). It stays selected while targeting; once it plays
            // the hand loses focus (see CommitSkillCard).
            SetPlayingCardSlot(index);
            if (card.skipsTargetSelection)
            {
                if (!CommitSkillCard(card, pool.Take(requiredTargetCount).Concat(RandomSecondTargets(_actor, card)).ToArray()))
                {
                    SetPlayingCardSlot(-1);
                    return false;
                }

                return true;
            }

            BeginTargetPicking(card, pool, requiredTargetCount, allowRepeats);
            return true;
        }

        // Spends the card's cost and starts its input minigame against the
        // already-resolved targets.
        private bool CommitSkillCard(SkillCardDefinition card, IReadOnlyList<ICombatTarget> targets)
        {
            if (skillCardInputHost == null)
            {
                Debug.LogError($"[{nameof(CombatSceneManager)}] No {nameof(SkillCardInputHost)} assigned — can't use {card.name}.", this);
                return false;
            }

            var ap = _actor.ApCostOf(card);
            if (!_actor.CanPayAp(card) || !_actor.TrySpendAp(ap))
            {
                return false;
            }

            _xApSpent = card.costsX ? ap : 0;

            // Playing: the hand loses focus, so no card stays selected, and
            // hover can't select one until selection is back (see CanAct).
            ResetCardHighlight();
            StartSkillCard(card, targets);
            return true;
        }

        // AP CommitSkillCard spent on a costs-X card, for StartSkillCard to
        // hand its input session; 0 otherwise.
        private int _xApSpent;

        // Plays the card for the current actor, whoever drives it (the
        // player once it's paid for, or PerformAiTurn). Resolving ends
        // once _phaseActionState is back to Regular.
        private void StartSkillCard(SkillCardDefinition card, IReadOnlyList<ICombatTarget> targets)
        {
            // Whoever plays it (the turn's owner, or a counter / test play
            // standing in) draws above its targets.
            SetSortingOrder(_actor, ActingSortingOrder);
            var targetMode = card.TargetModeFor(_actor);
            if (targetMode.GetPool() == TargetPool.Friendlies && !targetMode.IsAll())
            {
                targets = TargetRestrictions.DrawFriendlyTargeting<ICombatTarget>(_actor, targets, LivingWhere(_ => true));
            }

            targets = TargetRestrictions.IncludeTaunter<ICombatTarget>(_actor, targetMode, targets, LivingEnemiesOf(_actor));
            _actor.ResetRollingDamage();
            _mirrorReplay = _actor.TakeDoublesNextCard();
            if (_mirrorReplay)
            {
                StopMirrorFigureFollowing(_actor);
            }
            _battle.CardHistory.Record(_actor, card, targets);
            _actor.EndInteractionBoundStatuses();
            AnnounceActiveActor(_actor, false);
            SetSkillCardPerforming(true);
            AnnounceTargetingForSkillCard(_actor, targets);
            RetreatUninvolved(_actor, targets);
            RetreatAlliesForFinale(_actor, card);
            BeginPerformance(card);

            if (card.IsOneTimeUse)
            {
                // Gone from the hand: nothing left to outline.
                SetPlayingCardSlot(-1);
                _actor.RemoveSkillCard(card);
                RefreshHand();
            }
            else
            {
                _actor.LastUsedSkillCard = card;
                var next = card.TurnsIntoAfter(_actor, targets);
                if (next != null && _actor.ReplaceSkillCard(card, next))
                {
                    RefreshHand();
                }
            }

            _phaseActionState = PhaseActionState.SkillCardInput;
            skillCardInputHost.RaiseInputPhaseStarted(card);
            if (_retreated.Count > 0 && attackDelayAfterRetreat > 0f)
            {
                _attackAfterRetreat = StartCoroutine(BeginAttackAfterRetreat(card, targets));
                return;
            }

            BeginAttack(card, targets);
        }

        // Starts the card's input session: the attack itself.
        private void BeginAttack(SkillCardDefinition card, IReadOnlyList<ICombatTarget> targets)
        {
            skillCardInputHost.Actor = _actor.definition;
            skillCardInputHost.IsPlayerControlled = _actor.IsPlayerControlled;
            skillCardInputHost.XAp = card.costsX ? _xApSpent : 0;
            _xApSpent = 0;
            skillCardInputHost.Passives = _actor.Passives;
            skillCardInputHost.CardMastery = _actor.CardMastery;
            skillCardInputHost.PerformingCheck = () => (_performerExecutor != null && _performerExecutor.IsBusy) || _projectilesInFlight > 0;
            _activeSession = card.CreateInputSession(skillCardInputHost);
            if (_activeSession is ILiveSkillInputSession liveSession)
            {
                BeginLiveSkillCard(card, targets, liveSession);
                return;
            }

            _activeSession.Begin(performance => OnSkillCardInputCompleted(card, targets, performance));
        }

        // Fires once the card's input minigame finishes (including an
        // abort). WasAborted + refundOnAbort skips the animation/effects
        // entirely and refunds the spend; otherwise the swing plays and
        // every authored effect resolves at the animation's impact frame
        // (see AttackExecutor.PlayAction's onImpact).
        private void OnSkillCardInputCompleted(SkillCardDefinition card, IReadOnlyList<ICombatTarget> targets, SkillPerformance performance)
        {
            _activeSession = null;
            _phaseActionState = PhaseActionState.SkillCardResolving;
            skillCardInputHost.RaiseInputPhaseEnded(performance);

            if (performance.WasAborted && card.refundOnAbort)
            {
                _actor.RefundAp(card.costsX ? skillCardInputHost.XAp : card.apCost);
                AnnounceTargetingClearedForSkillCard(_actor);
                StartCoroutine(FinishSkillCardResolving(_performerExecutor));
                return;
            }

            var battleQuery = _battle.QueryFor(_actor);
            var actingParticipant = _actor;
            var performerExecutor = _performerExecutor;
            var mirrorReplay = _mirrorReplay;
            var parried = false;
            var parry = BeginParryAttempt(actingParticipant, performerExecutor, card, card.animationSpec, targets, OnParried);
            performerExecutor.PlayAction(PerformerStateOf(card), targets, card.positionMode, parryWindow: ParryWindowOf(parry), onImpact: () =>
            {
                if (!InterceptImpact(parry, Impact))
                {
                    Impact();
                }
            });
            performerExecutor.ActionFinished += OnSkillCardActionFinished;

            void Impact()
            {
                if (parried)
                {
                    return;
                }

                ApplyOnStage(targets, ApplyEffects);
            }

            void ApplyEffects()
            {
                CombatParticipant.DamageSource = actingParticipant;
                try
                {
                    foreach (var effect in card.effects)
                    {
                        if (effect != null)
                        {
                            effect.Resolve(new SkillEffectContext(battleQuery, actingParticipant, targets, performance));
                        }
                    }

                    SyncMirrorFigures();
                }
                finally
                {
                    CombatParticipant.DamageSource = null;
                }

                actingParticipant.NotifySkillCardResolved(battleQuery, card, targets, performance);
            }

            // Parried: no effects land, but the card still counts as played.
            void OnParried()
            {
                parried = true;
                actingParticipant.NotifySkillCardResolved(battleQuery, card, targets, performance);
            }

            void OnSkillCardActionFinished()
            {
                performerExecutor.ActionFinished -= OnSkillCardActionFinished;
                StartCoroutine(FinishInstantSkillCard());
            }

            // Mirror Practice: the mirror replays the swing before the card ends.
            IEnumerator FinishInstantSkillCard()
            {
                yield return new WaitUntil(() => !IsParryReactionActive && !performerExecutor.IsBusy);
                if (mirrorReplay)
                {
                    var effects = card.effects.Where(effect => effect != null).Select(effect => (ISkillEffect)new ResolveSkillEffect(effect)).ToList();
                    var step = new SkillStep(card.animationSpec, performance, effects, true);
                    yield return PlayMirrorReplay(card, actingParticipant, new[] { new MirrorStep(step, targets, card.positionMode) });
                }

                yield return EndSkillCard(actingParticipant, performerExecutor, card.endDelay);
            }
        }

        // Holds the actor's last pose for holdSeconds, then walks everyone
        // back and finishes resolving.
        private IEnumerator EndSkillCard(CombatParticipant actor, AttackExecutor performerExecutor, float holdSeconds)
        {
            if (holdSeconds > 0f)
            {
                yield return new WaitForSeconds(holdSeconds);
            }

            AnnounceTargetingClearedForSkillCard(actor);
            performerExecutor.ReturnToStandardPosition();
            yield return FinishSkillCardResolving(performerExecutor);
        }

        // Resolving only ends — and input only unlocks — once the actor and
        // everyone who retreated for this card are back in formation, so the
        // next card never starts while someone's still walking back. A
        // replay's stand-in leaves first, then the actor steps back in.
        private IEnumerator FinishSkillCardResolving(AttackExecutor performerExecutor)
        {
            if (_standInRoot != null)
            {
                yield return new WaitUntil(() => !performerExecutor.IsBusy);
                EndPerformance();
            }

            yield return ReturnRetreated();
            yield return new WaitUntil(() => !_actorExecutor.IsBusy && _finaleDancersPending <= 0 && _projectilesInFlight <= 0 && _effectsAwaitingReturn <= 0);
            SyncMirrorFigures();
            _finaleDancersPending = 0;
            RefreshHand();
            SetPlayingCardSlot(-1);
            SetSkillCardPerforming(false);
            _phaseActionState = PhaseActionState.Regular;

            // Back in card selection: nothing focused until the next arrow
            // press, which focuses the first card.
            if (_phaseActive && _actor != null && _actor.IsPlayerControlled)
            {
                ResetCardHighlight();
            }
            EndDebugPlay();

            // A player killed during its own card (a counter, a reflect) has
            // no turn left to play.
            if (_phaseActive && _actor != null && _actor.IsPlayerControlled && _actor.IsDefeated)
            {
                _phaseActive = false;
                RefreshSkillCardSlots(null);
                StartCoroutine(EndDefeatedActorTurn());
            }
        }

        // Lets the death reaction start before the turn passes on.
        private IEnumerator EndDefeatedActorTurn()
        {
            yield return new WaitForSeconds(defeatedTurnEndDelaySeconds);
            yield return new WaitWhile(() => _isAnnouncingTurn);
            EndCombatPhase();
        }

        private void BeginPhaseForCurrentActor()
        {
            _actor = _battle.CurrentActor;
            if (_actor == null)
            {
                Debug.LogError($"[{nameof(CombatSceneManager)}] No one to act — is the roster (RogueRunManager) empty?", this);
                return;
            }

            _actorExecutor = _executors[_actor];
            SetSortingOrder(_actor, ActingSortingOrder);
            AnnounceActiveActor(_actor, true);
            AnnounceTurn(_actor.IsPlayerControlled);
            TurnStarted?.Invoke(_actor);
            RefreshStatusBarVisibility();

            // Timed modifiers (see TimedStatModifierSkillEffect) tick down
            // at the start of THEIR OWNER's own turn, not on every global
            // turn. If that changed the actor's Speed, the not-yet-acted
            // remainder of the turn order needs to be re-sorted.
            var speedBeforeTick = _actor.GetCurrentStats().Speed.Value;
            _actor.TickTimedModifiers();
            if (_actor.GetCurrentStats().Speed.Value != speedBeforeTick)
            {
                _battle.RecalculateTurnOrder();
            }

            // Statuses tick at the start of the actor's own phase. A still
            // stunned actor skips it, taking only the stun's tick damage.
            _actor.TickStatuses();

            // Killed by its own statuses: no turn.
            if (_actor.IsDefeated)
            {
                _phaseActive = false;
                RefreshSkillCardSlots(null);
                StartCoroutine(EndDefeatedActorTurn());
                return;
            }

            if (_actor.turnsStarted++ > 0)
            {
                _actor.GainAp(apPerTurn);
            }

            _actor.Passives.NotifyTurnStarted(_actor);

            // After the passives, which may swap cards in hand (e.g. Catch
            // back to Stalk).
            RefreshSkillCardSlots(_actor);

            if (_actor.IsStunned)
            {
                _phaseActive = false;
                StartCoroutine(SkipStunnedTurn());
                return;
            }

            _offeredSkillCards.Clear();
            _upgradesDeferredThisTurn = false;
            if (!_actor.IsPlayerControlled)
            {
                ResolveAiSkillCardOffers();
                ResolveAiSkillCardUpgrades();
                _phaseActive = false;
                StartCoroutine(PerformAiTurn(_actor, _actorExecutor));
                return;
            }

            _phaseActive = true;
            if (!TryOfferNextSkillCard() && !TryStartSkillCardUpgrade())
            {
                ResetCardHighlight();
            }
        }

        // A stunned actor takes its food-coma damage, burns one turn of the
        // status, and ends its phase without ever reading input or taking
        // an enemy turn.
        private IEnumerator SkipStunnedTurn()
        {
            var participant = _actor;
            TurnSkipped?.Invoke(participant.Portrait);
            var comaDamage = participant.PendingSkippedTurnDamage;
            if (comaDamage > 0)
            {
                participant.ApplyStatusTickDamage(comaDamage);
            }

            participant.ConsumeSkippedTurn();
            yield return new WaitForSeconds(stunnedTurnDisplaySeconds);
            yield return new WaitWhile(() => _isAnnouncingTurn);
            EndCombatPhase();
        }

        private void EndCombatPhase()
        {
            AbortActiveSkillCardSession();

            _phaseActive = false;
            _aiActionInProgress = false;
            _aiActionCard = null;
            _isAiCardTurn = false;
            targetSelector.EndSelection();
            AnnounceTargetingClearedForEnemies(_actor);
            AnnounceActiveActor(_actor, false);
            SetSortingOrder(_actor, RestingOrderOf(_actor));

            _actor.ConsumeTurnEndStatuses();

            // An extra turn (e.g. Dancer's Encore) holds the cursor so the
            // same actor starts a fresh phase.
            var extraTurn = !_actor.IsDefeated && _actor.Passives.TryConsumeExtraTurn();
            TurnEnded?.Invoke(_actor);
            if (extraTurn)
            {
                ExtraTurnGranted?.Invoke(_actor);
            }
            else
            {
                _battle.AdvanceTurn();
            }

            if (!_battle.IsBattleOver)
            {
                WithdrawTurnOrderBarForAnnouncement();
            }

            RaiseTurnOrderChanged();

            if (_battle.IsBattleOver)
            {
                RefreshTurnOrderBar();
                BattleEnded?.Invoke(_battle.PlayerSideStanding);
                _battle.NoirWorld.Exit();
                return;
            }

            _battle.NoirWorld.TickTurn();
            BeginPhaseForCurrentActor();
        }

        private void AnnounceTargetingClearedForEnemies(CombatParticipant actor)
        {
            foreach (var enemy in LivingEnemiesOf(actor))
            {
                MMEventManager.TriggerEvent(new TargetedStateEvent(enemy.SceneRoot, true));
            }
        }

        // Announces the card's targets as targeted and everyone not involved
        // (neither actor nor target, on either side) as not-targeted.
        // Listeners (see OnNotTargetedEffect) decide what that looks like.
        // Targets keep their target displays until the card is cleared.
        private void AnnounceTargetingForSkillCard(CombatParticipant actor, IReadOnlyList<ICombatTarget> targets)
        {
            ShowTargetDisplays(targets.OfType<CombatParticipant>());

            foreach (var participant in LivingUninvolvedIn(actor, targets))
            {
                MMEventManager.TriggerEvent(new TargetedStateEvent(participant.SceneRoot, false));
            }

            foreach (var target in targets.OfType<CombatParticipant>())
            {
                MMEventManager.TriggerEvent(new TargetedStateEvent(target.SceneRoot, true));
            }
        }

        private void AnnounceTargetingClearedForSkillCard(CombatParticipant actor)
        {
            HideTargetDisplays();
            foreach (var participant in LivingEnemiesOf(actor).Concat(LivingAlliesOf(actor)))
            {
                MMEventManager.TriggerEvent(new TargetedStateEvent(participant.SceneRoot, true));
            }
        }

        // Renders the acting character above the rest of their formation
        // for the duration of their turn — ActingSortingOrder while it's
        // their turn, their resting order once it ends — and a retreated
        // character at its retreat slot's own order (see .Retreat). Sorting order itself lives on the
        // MeshRenderer Spine renders through, but resolved off the
        // SkeletonRenderer specifically (its own GameObject's renderer) so
        // this targets the actual skeleton's renderer, not just whichever
        // MeshRenderer happens to be found first under the character.
        // Order the character playing a card draws at: above every other
        // character's resting order, retreat slots and Mirror Practice's mirror.
        private const int ActingSortingOrder = 10;

        // Each character's order in formation: 0 for its side's leftmost, one
        // more per character to the right, so neighbours never clip.
        private readonly Dictionary<CombatParticipant, int> _restingOrders = new();

        private void AssignRestingOrders()
        {
            _restingOrders.Clear();
            foreach (var side in _executors.Keys.GroupBy(participant => participant.faction))
            {
                var order = 0;
                foreach (var participant in side.OrderBy(participant => participant.SceneTransform.position.x))
                {
                    _restingOrders[participant] = order;
                    SetSortingOrder(participant, order);
                    order++;
                }
            }
        }

        // 0 for anyone outside the formation (e.g. a replay's stand-in).
        private int RestingOrderOf(CombatParticipant participant)
        {
            return participant != null && _restingOrders.TryGetValue(participant, out var order) ? order : 0;
        }

        // Puts participant back at the acting order while it's the actor, its
        // resting order otherwise.
        private void ResetSortingOrder(CombatParticipant participant)
        {
            SetSortingOrder(participant, participant == _actor ? ActingSortingOrder : RestingOrderOf(participant));
        }

        private void SetSortingOrder(CombatParticipant participant, int order)
        {
            if (participant?.SceneRoot == null)
            {
                return;
            }

            var skeletonRenderer = participant.SceneRoot.GetComponentInChildren<SkeletonRenderer>();
            if (skeletonRenderer == null)
            {
                return;
            }

            var meshRenderer = skeletonRenderer.GetComponent<MeshRenderer>();
            if (meshRenderer != null)
            {
                meshRenderer.sortingOrder = order;
            }
        }

        private List<CombatParticipant> LivingEnemiesOf(CombatParticipant actor)
        {
            return LivingWhere(p => p.Allegiance != actor.Allegiance);
        }

        private List<CombatParticipant> LivingAlliesOf(CombatParticipant actor)
        {
            return LivingWhere(p => p.Allegiance == actor.Allegiance);
        }

        // Every living character on either side that's neither the actor
        // nor one of the action's targets.
        private List<CombatParticipant> LivingUninvolvedIn(CombatParticipant actor, IReadOnlyList<ICombatTarget> targets)
        {
            return LivingEnemiesOf(actor).Concat(LivingAlliesOf(actor))
                .Where(participant => participant != actor && !targets.Contains(participant))
                .ToList();
        }

        // Slot order: the players' side first, then the enemies'.
        private List<CombatParticipant> LivingWhere(Func<CombatParticipant, bool> predicate)
        {
            return _battle.playerParty.LivingMembers().Concat(_battle.enemyParty.LivingMembers()).Where(predicate).ToList();
        }

        // What card can pick from (see TargetRestrictions); allowRepeats when
        // its mode does or taunt narrowed the pool.
        private static int RequiredTargetCount(SkillCardDefinition card, SpecialTargetMode mode, int poolCount, bool allowRepeats)
        {
            return poolCount == 0 ? 0
                : mode.IsAll() ? poolCount
                : !mode.IsMulti() ? 1
                : allowRepeats ? Mathf.Max(1, card.multiTargetCount)
                : mode.ResolveMultiTargetCount(card.multiTargetCount, poolCount);
        }

        // Random picks for a card's second stage (picksSecondTargets), for
        // whoever doesn't pick by hand (AI, test plays); empty without one.
        private List<CombatParticipant> RandomSecondTargets(CombatParticipant actor, SkillCardDefinition card)
        {
            if (!card.picksSecondTargets)
            {
                return new List<CombatParticipant>();
            }

            var pool = LivingPoolFor(actor, card, card.secondTargetMode, false, out var allowRepeats);
            return card.secondTargetMode.PickRandomTargets(pool, card.multiTargetCount, allowRepeats);
        }

        private List<CombatParticipant> LivingPoolFor(CombatParticipant actor, SkillCardDefinition card, out bool allowRepeats)
        {
            return LivingPoolFor(actor, card, card.TargetModeFor(actor), true, out allowRepeats);
        }

        // applyForced: narrow to the card's forced target (first stage only).
        private List<CombatParticipant> LivingPoolFor(CombatParticipant actor, SkillCardDefinition card, SpecialTargetMode mode, bool applyForced, out bool allowRepeats)
        {
            var pool = LivingPoolOf(actor, mode.GetPool());
            allowRepeats = mode.AllowsRepeatTargets();
            if (mode.IsAll())
            {
                return pool;
            }

            pool = TargetRestrictions.Pickable(actor, pool, mode.GetPool() == TargetPool.Enemies, out var narrowedByTaunt, mode.IsMulti());
            allowRepeats |= narrowedByTaunt;

            var forced = applyForced ? card.GetForcedTarget(actor) : null;
            if (forced != null && pool.Exists(participant => participant == forced))
            {
                return pool.FindAll(participant => participant == forced);
            }

            return pool;
        }

        private List<CombatParticipant> LivingPoolOf(CombatParticipant actor, TargetPool pool)
        {
            switch (pool)
            {
                case TargetPool.Friendlies:
                    return LivingAlliesOf(actor);
                case TargetPool.Everyone:
                    return LivingEnemiesOf(actor).Concat(LivingAlliesOf(actor)).ToList();
                case TargetPool.Self:
                    return actor.IsDefeated ? new List<CombatParticipant>() : new List<CombatParticipant> { actor };
                default:
                    return LivingEnemiesOf(actor);
            }
        }
    }
}
