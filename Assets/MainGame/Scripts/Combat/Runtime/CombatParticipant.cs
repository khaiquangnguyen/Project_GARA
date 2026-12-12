using System;
using System.Collections.Generic;
using System.Linq;
using GARA.Characters;
using MoreMountains.Tools;
using NaughtyAttributes;
using UnityEngine;

namespace GARA.Combat
{
    // Transient battle-scoped wrapper. Created fresh at battle start, torn
    // down at battle end — nothing here persists except through the
    // post-battle reconciliation step (XP, promotion, etc.).
    public class CombatParticipant : ICombatTarget
    {
        public string participantId;

        // Exactly one of these is set depending on what this participant wraps.
        public ManagedCharacter source;
        [Expandable]
        public EnemyEncounterData enemySource;

        public CharacterDefinition definition;

        // An encounter's own icons replace the character's as a pair.
        private bool HasEncounterPortrait => enemySource != null && enemySource.portrait != null;

        public Sprite Portrait => HasEncounterPortrait ? enemySource.portrait : definition.portrait;

        public Sprite QueuedPortrait => HasEncounterPortrait ? enemySource.queuedPortrait : definition.queuedPortrait;

        // The side this character started on and stands with (its slot).
        public FactionTag faction;

        // Whether the player picks this character's cards on its turn (else
        // the AI does). Independent of faction; can change mid-battle.
        public bool playerControlled;

        // Fights for the players' side, player-controlled, while still
        // standing in its own slot. Can change mid-battle.
        public bool charmedToPlayerSide;

        // The side this character fights for; decides allies and opponents.
        // A charm status overrides the roster's charm.
        public FactionTag Allegiance => CharmedTo ?? (charmedToPlayerSide ? FactionTag.Player : faction);

        // Whose skill is resolving; its outgoing-damage statuses (e.g.
        // weakened) scale every hit it deals. Set by CombatSceneManager
        // around each effect it applies.
        public static CombatParticipant DamageSource { get; set; }

        // Set while this character replays a card harmlessly (Reenact): its
        // hits still meet parries but deal no damage, and apply no statuses.
        public bool IsReenacting { get; set; }

        // Parry reactions (e.g. a charm per parry) still apply mid-replay.
        private static bool _reactingToParry;

        private static bool IsHarmless => DamageSource != null && DamageSource.IsReenacting && !_reactingToParry;

        public float OutgoingDamageMultiplier
        {
            get
            {
                var multiplier = 1f;
                foreach (var status in _statuses)
                {
                    if (!status.IsExpired)
                    {
                        multiplier *= status.outgoingDamageMultiplier;
                    }
                }

                return multiplier;
            }
        }

        public bool IsPlayerControlled => CharmedTo is FactionTag side
            ? side == FactionTag.Player
            : playerControlled || charmedToPlayerSide;

        // The side an active charm status puts this character on, if any.
        public FactionTag? CharmedTo
        {
            get
            {
                FactionTag? side = null;
                foreach (var status in _statuses)
                {
                    if (status.charmedTo.HasValue && !status.IsExpired)
                    {
                        side = status.charmedTo;
                    }
                }

                return side;
            }
        }

        public StatBlock baseCombatStats;
        public int currentHp;
        public int currentAp;
        public int speed;

        // Own turns begun this battle; AP income skips the first.
        public int turnsStarted;

        public FormationSlot slot;

        public GameObject SceneRoot { get; private set; }
        public Transform SceneTransform => SceneRoot != null ? SceneRoot.transform : null;

        private readonly Dictionary<CharacterState, CharacterState> _liveStateByAssetReference = new();

        // Active buffs/debuffs from resolved skill effects (see
        // TimedStatModifierSkillEffect). Plugs into the same
        // StatBlock.WithModifiers pipeline equipment/passives use — see
        // GetCurrentStats.
        private readonly List<TimedStatModifier> _timedModifiers = new();

        // Class-passive runtime state, built lazily from the definition's
        // authored Passives the first time anything asks. Lives here (not
        // on CharacterDefinition) so mutable per-battle state never touches
        // the shared asset.
        private PassiveRuntimeSet _passives;

        public PassiveRuntimeSet Passives => _passives ??= CreatePassives();

        private PassiveRuntimeSet CreatePassives()
        {
            var passives = new PassiveRuntimeSet(definition != null ? definition.Passives : null);
            passives.CounterChanged += () => PassiveCounterChanged?.Invoke(this);
            return passives;
        }

        // The skill cards brought into this battle — resolved once at battle
        // start from the definition's pool (see
        // CharacterDefinition.ResolveCombatLoadout). Everything in combat
        // picks cards from here, never from the definition's full pool.
        private List<SkillCardDefinition> _skillCards = new();

        public IReadOnlyList<SkillCardDefinition> SkillCards => _skillCards;

        private SkillCardMastery _battleCardMastery;

        public SkillCardMastery CardMastery => source != null ? source.cardMastery : _battleCardMastery ??= new SkillCardMastery();

        // Set as each card starts; one-time cards aren't recorded.
        public SkillCardDefinition LastUsedSkillCard { get; set; }

        public void AddSkillCard(SkillCardDefinition card)
        {
            if (card != null)
            {
                _skillCards.Add(card);
            }
        }

        public bool RemoveSkillCard(SkillCardDefinition card)
        {
            var index = Array.IndexOf(_extraSkillCards, card);
            if (card != null && index >= 0)
            {
                _extraSkillCards[index] = null;
                return true;
            }

            return _skillCards.Remove(card);
        }

        // Hand slots: the loadout's first LoadoutSlotCount cards, then the
        // extra slots a passive fills (e.g. the Filmmaker's recordings).
        public const int LoadoutSlotCount = 6;
        public const int ExtraSlotCount = 2;
        public const int HandSlotCount = LoadoutSlotCount + ExtraSlotCount;

        private readonly SkillCardDefinition[] _extraSkillCards = new SkillCardDefinition[ExtraSlotCount];

        // ExtraSlotCount entries; null for an empty slot.
        public IReadOnlyList<SkillCardDefinition> ExtraSkillCards => _extraSkillCards;

        public void SetExtraSkillCard(int slot, SkillCardDefinition card)
        {
            if (slot >= 0 && slot < ExtraSlotCount)
            {
                _extraSkillCards[slot] = card;
            }
        }

        // Swaps card for replacement in the same hand slot.
        public bool ReplaceSkillCard(SkillCardDefinition card, SkillCardDefinition replacement)
        {
            var index = _skillCards.IndexOf(card);
            if (index < 0 || replacement == null)
            {
                return false;
            }

            _skillCards[index] = replacement;
            return true;
        }

        // Active statuses (e.g. food coma). Mirrors _timedModifiers' shape
        // but kept separate — a status shapes incoming damage/turn-skipping,
        // and may also feed StatBlock (see GetCurrentStats).
        private readonly List<StatusEffectInstance> _statuses = new();

        public bool IsDefeated => currentHp <= 0;

        // Raised the instant a participant's HP crosses into defeated —
        // once, on that transition only, not on every subsequent hit. Lets
        // combat-flow code (CombatSceneManager) react without
        // CombatParticipant needing to know about TargetSelector/turn order
        // itself.
        public static event Action<CombatParticipant> Defeated;

        // Raised after every change to currentHp, so HP displays can follow.
        public static event Action<CombatParticipant> HpChanged;

        public static event Action<CombatParticipant> ApChanged;

        // Raised when a passive's status-bar counter changes (e.g. fans).
        public static event Action<CombatParticipant> PassiveCounterChanged;

        // Raised when another character's hit gets through to this one (not
        // parried, jumped, blocked or evaded): (target, source).
        public static event Action<CombatParticipant, CombatParticipant> HitLanded;

        // Raised after healing actually restores HP: (target, amount restored).
        public static event Action<CombatParticipant, int> Healed;

        // Raised whenever a heal is applied, even at full HP (not when
        // defeated or blocked): drives the heal VFX.
        public static event Action<CombatParticipant> HealApplied;

        public static CombatParticipant FromManagedCharacter(ManagedCharacter character, CharacterDefinition definition, FactionTag faction)
        {
            // Snapshot: out-of-battle modifiers are baked into the baseline at
            // battle start, so later equipment changes can't reach this battle.
            var stats = character.GetEffectiveStats(definition).Snapshot();
            var participant = new CombatParticipant
            {
                participantId = System.Guid.NewGuid().ToString(),
                source = character,
                definition = definition,
                faction = faction,
                baseCombatStats = stats,
                currentHp = stats.MaxHp.Value,
                currentAp = stats.MaxAp.Value,
                speed = stats.Speed.Value,
                _skillCards = definition.ResolveCombatLoadout(character.equippedSkillCardIds)
            };
            return participant;
        }

        public static CombatParticipant FromEnemyEncounter(EnemyEncounterData encounter, FactionTag faction)
        {
            var stats = encounter.CreateStats();
            var participant = new CombatParticipant
            {
                participantId = System.Guid.NewGuid().ToString(),
                enemySource = encounter,
                definition = encounter.definition,
                faction = faction,
                baseCombatStats = stats,
                currentHp = stats.MaxHp.Value,
                currentAp = stats.MaxAp.Value,
                speed = stats.Speed.Value,
                _skillCards = encounter.ResolveSkillCards()
            };
            return participant;
        }

        // A body that performs a skill for someone else (see
        // FormReplaySkillCard); never joins a party, so nothing targets it.
        public static CombatParticipant CreateStandIn(CharacterDefinition form, FactionTag faction)
        {
            var stats = form.GetStatsAtLevel(1);
            return new CombatParticipant
            {
                participantId = System.Guid.NewGuid().ToString(),
                definition = form,
                faction = faction,
                baseCombatStats = stats,
                currentHp = Mathf.Max(1, stats.MaxHp.Value),
                speed = stats.Speed.Value
            };
        }

        // index is a hand slot (see HandSlotCount).
        public bool TryGetSkillCard(int index, out SkillCardDefinition card)
        {
            card = index >= 0 && index < LoadoutSlotCount && index < _skillCards.Count ? _skillCards[index]
                : index >= LoadoutSlotCount && index < HandSlotCount ? _extraSkillCards[index - LoadoutSlotCount]
                : null;
            return card != null;
        }

        // Returns a copy of the baseline with every active timed modifier
        // (see ApplyTimedModifier) applied. Kept as a method (rather than
        // exposing BaseCombatStats directly to callers) so the battle-start
        // snapshot is never mutated. CurrentStats (ICombatTarget) delegates
        // here so both surfaces stay in sync.
        public StatBlock GetCurrentStats()
        {
            return baseCombatStats.WithModifiers(_timedModifiers.Concat<IStatModifierSource>(_statuses));
        }

        // Adds a new timed buff/debuff — see TimedStatModifierSkillEffect.
        public void ApplyTimedModifier(TimedStatModifier modifier)
        {
            _timedModifiers.Add(modifier);
        }

        // Ticks every active timed modifier down by one turn and drops any
        // that have expired. Called once at the start of THIS participant's
        // own phase (see CombatSceneManager.BeginPhaseForCurrentActor) —
        // not on every global turn — so a modifier's authored duration means
        // "lasts N of the owner's own turns."
        public void TickTimedModifiers()
        {
            for (var i = _timedModifiers.Count - 1; i >= 0; i--)
            {
                if (_timedModifiers[i].permanent)
                {
                    continue;
                }

                _timedModifiers[i].remainingTurns--;
                if (_timedModifiers[i].remainingTurns <= 0)
                {
                    _timedModifiers.RemoveAt(i);
                }
            }
        }

        // A hit reached this character (it wasn't parried), whatever else
        // stopped it.
        public static event Action<CombatParticipant> HitNotParried;

        // This character parried attacker's swing (see
        // CombatSceneManager.Parry): its parry effect and passives react.
        public void NotifyParrySucceeded(CombatParticipant attacker)
        {
            MMEventManager.TriggerEvent(new ParrySuccessStateEvent(SceneRoot));
            _reactingToParry = true;
            try
            {
                if (attacker != null && attacker != this)
                {
                    Passives.NotifyParried(this, attacker);
                }
            }
            finally
            {
                _reactingToParry = false;
            }
        }

        // Jump windows use scaled time, so a freeze frame pauses them.
        public bool IsJumping => Time.time < _jumpEndsAt;

        private float _jumpEndsAt = float.NegativeInfinity;

        public void BeginJump(float durationSeconds)
        {
            _jumpEndsAt = Time.time + durationSeconds;
        }

        // A hit inside a jump window is negated (parried hits never get
        // here). A hit on an already-defeated character is ignored
        // outright — no jump success, no hit effect or reaction.
        public void ApplyDamage(int amount)
        {
            if (IsDefeated)
            {
                return;
            }

            var source = DamageSource;
            HitNotParried?.Invoke(this);

            if (IsHarmless)
            {
                return;
            }

            if (IsJumping)
            {
                MMEventManager.TriggerEvent(new JumpSuccessStateEvent(SceneRoot));
                return;
            }

            if (IsInvulnerable)
            {
                MMEventManager.TriggerEvent(new InvulnerableBlockStateEvent(SceneRoot));
                return;
            }

            if (amount > 0 && TryConsumeStack(status => status.blocksNextHit, out var shield))
            {
                MMEventManager.TriggerEvent(new InvulnerableBlockStateEvent(SceneRoot));
                Passives.NotifyHitBlocked(this, source != this ? source : null, shield);
                return;
            }

            if (amount > 0 && TryConsumeStack(status => status.evadesNextHit, out _))
            {
                MMEventManager.TriggerEvent(new EvadeSuccessStateEvent(SceneRoot));
                return;
            }

            var dealt = ModifyIncomingDamage(amount);
            ApplyDamageCore(dealt);

            if (source != null && source != this)
            {
                HitLanded?.Invoke(this, source);
            }

            if (source != null && source != this && dealt > 0)
            {
                source.Passives.NotifyHitLanded(source, this, dealt);
                Passives.NotifyHitTaken(this, source, dealt);
            }
        }

        public bool IsUntargetable => _statuses.Exists(status => status.untargetable && !status.IsExpired);

        public bool IsTaunting => _statuses.Exists(status => status.taunts && !status.IsExpired);

        // Uses up one doublesNextCard status (Mirror Practice), if any: true
        // means the card starting now gets a mirror replay.
        public bool HasDoublesNextCard => _statuses.Exists(status => status.doublesNextCard && !status.IsExpired);

        public bool TakeDoublesNextCard()
        {
            var index = _statuses.FindIndex(status => status.doublesNextCard && !status.IsExpired);
            if (index < 0)
            {
                return false;
            }

            RemoveStatusAt(index);
            return true;
        }

        public bool Avoids(ICombatTarget target)
        {
            return _statuses.Exists(status => status.avoids == target && !status.IsExpired);
        }

        // Drops every status that ends once this character acts, is hurt or
        // gains another status (e.g. invisible).
        public void EndInteractionBoundStatuses()
        {
            for (var i = _statuses.Count - 1; i >= 0; i--)
            {
                if (_statuses[i].endsOnInteraction)
                {
                    RemoveStatusAt(i);
                }
            }
        }

        public bool IsInvulnerable => _statuses.Exists(status => status.negatesHits && !status.IsExpired);

        public int EvasionStacks => _statuses.Count(status => status.evadesNextHit && !status.IsExpired);

        // Uses up one matching stack (e.g. evasion, shield), if any — the one
        // that would expire soonest, permanent ones last.
        private bool TryConsumeStack(Predicate<StatusEffectInstance> match, out StatusEffectInstance consumed)
        {
            var index = -1;
            for (var i = 0; i < _statuses.Count; i++)
            {
                var status = _statuses[i];
                if (!match(status) || status.IsExpired)
                {
                    continue;
                }

                if (index < 0 || ExpiresSooner(status, _statuses[index]))
                {
                    index = i;
                }
            }

            if (index < 0)
            {
                consumed = null;
                return false;
            }

            consumed = _statuses[index];
            RemoveStatusAt(index);
            return true;
        }

        private static bool ExpiresSooner(StatusEffectInstance status, StatusEffectInstance other)
        {
            return !status.permanent && (other.permanent || status.remainingTurns < other.remainingTurns);
        }

        // Rolling damage: hits always round down, and the fraction cut off a
        // hit is added to this attacker's next hit on the same target.
        private readonly Dictionary<CombatParticipant, float> _rollingDamage = new();

        // Each card starts its own roll.
        public void ResetRollingDamage()
        {
            _rollingDamage.Clear();
        }

        // Whole points of an exact hit on target; keeps the rest for the next.
        private int RollDamage(CombatParticipant target, float exact)
        {
            exact += _rollingDamage.GetValueOrDefault(target);
            // The epsilon keeps float error from losing a whole point.
            var whole = Mathf.FloorToInt(exact + 0.0001f);
            _rollingDamage[target] = Mathf.Max(0f, exact - whole);
            return whole;
        }

        // Applies every active status's incoming-damage shaping: multipliers
        // first (multiplicative, order-independent), rounded down with the
        // fraction rolling on (see RollDamage), then flat per-hit bonuses.
        // Never reduces a hit below 0. Generic on purpose — a future Vulnerable
        // or Guarded status plugs in with no further edits here.
        private int ModifyIncomingDamage(int amount)
        {
            if (amount <= 0)
            {
                return amount;
            }

            var source = DamageSource;
            var result = (float)amount;
            if (source != null)
            {
                result *= source.OutgoingDamageMultiplier * source.Passives.DamageMultiplierAgainst(source, this);
                if (source.enemySource != null)
                {
                    result *= source.enemySource.damageMultiplier;
                }
            }

            var flatBonus = 0;
            foreach (var status in _statuses)
            {
                if (status.IsExpired)
                {
                    continue;
                }

                result *= status.incomingDamageMultiplier;
                flatBonus += status.bonusDamageTakenPerHit;
            }

            var whole = source != null ? source.RollDamage(this, result) : Mathf.FloorToInt(result + 0.0001f);
            return Mathf.Max(0, whole + flatBonus);
        }

        // Shared HP/death/event logic between a normal hit (ApplyDamage,
        // which shapes the amount through ModifyIncomingDamage first) and a
        // status's own per-turn tick damage (ApplyStatusTickDamage, which
        // must NOT be re-shaped by the very status inflicting it).
        // Already-defeated characters take no further damage, so the death
        // reaction and Defeated fire exactly once, on the killing blow.
        public void Heal(int amount)
        {
            if (IsDefeated || amount <= 0 || _statuses.Exists(active => active.blocksHealing && !active.IsExpired))
            {
                return;
            }

            HealApplied?.Invoke(this);

            var healed = Mathf.Min(GetCurrentStats().MaxHp.Value, currentHp + amount);
            if (healed == currentHp)
            {
                return;
            }

            var restored = healed - currentHp;
            currentHp = healed;
            HpChanged?.Invoke(this);
            Healed?.Invoke(this, restored);
            MMEventManager.TriggerEvent(new HealStateEvent(SceneRoot, restored));

            var source = DamageSource;
            if (source != null)
            {
                source.Passives.NotifyHealed(source, this, restored);
            }
        }

        public void Execute()
        {
            if (IsHarmless)
            {
                return;
            }

            var source = DamageSource;
            var dealt = currentHp;
            ApplyDamageCore(dealt);
            if (source != null && source != this)
            {
                HitLanded?.Invoke(this, source);
            }

            if (source != null && source != this && dealt > 0)
            {
                source.Passives.NotifyHitLanded(source, this, dealt);
                Passives.NotifyHitTaken(this, source, dealt);
            }
        }

        private void ApplyDamageCore(int amount)
        {
            if (IsDefeated)
            {
                return;
            }

            if (amount > 0)
            {
                EndInteractionBoundStatuses();
            }

            currentHp = Mathf.Max(0, currentHp - amount);
            HpChanged?.Invoke(this);
            var attacker = DamageSource != this ? DamageSource : null;
            MMEventManager.TriggerEvent(new HitStateEvent(SceneRoot, amount, attacker?.SceneRoot));

            var executor = SceneRoot.GetComponent<AttackExecutor>();
            if (IsDefeated)
            {
                executor?.PlayDeathReaction();
                Defeated?.Invoke(this);
            }
            else
            {
                executor?.PlayHitReaction();
            }
        }

        public bool IsStunned
        {
            get
            {
                foreach (var status in _statuses)
                {
                    if (status.skipsTurn && !status.IsExpired)
                    {
                        return true;
                    }
                }

                return false;
            }
        }

        public int PendingSkippedTurnDamage
        {
            get
            {
                var total = 0;
                foreach (var status in _statuses)
                {
                    if (status.skipsTurn && !status.IsExpired)
                    {
                        total += status.damagePerSkippedTurn;
                    }
                }

                return total;
            }
        }

        // Raised after a status is added (or extended); may have changed Speed.
        public static event Action<CombatParticipant, StatusEffectInstance> StatusApplied;

        public void ApplyStatus(StatusEffectInstance status)
        {
            if (IsHarmless || IsBlockedFromApplying(status))
            {
                return;
            }

            // A counter is a passive's bookkeeping, not an interaction.
            if (!status.endsOnInteraction && !status.kind.IsCounter())
            {
                EndInteractionBoundStatuses();
            }

            var isNew = !HasStatus(status.kind);
            if (status.kind.IsCounter())
            {
                var counter = _statuses.Find(active => active.kind == status.kind);
                if (counter != null)
                {
                    counter.stacks += status.stacks;
                }
                else
                {
                    _statuses.Add(status);
                }

                StatusApplied?.Invoke(this, status);
                MMEventManager.TriggerEvent(new StatusAppliedStateEvent(SceneRoot, status.kind));
                return;
            }

            // Stacks as duration: each stack is a turn, one lost per turn.
            var existing = status.kind.ExtendsOnReapply()
                ? _statuses.Find(active => active.kind == status.kind && !active.IsExpired && !active.permanent)
                : null;
            // Stacks add up (never reset); a status with maxTurns set never
            // goes past it. Shown as applied either way, even at the cap.
            if (existing != null)
            {
                existing.remainingTurns += status.maxTurns > 0
                    ? Math.Max(0, Math.Min(status.remainingTurns, status.maxTurns - existing.remainingTurns))
                    : status.remainingTurns;
            }
            else
            {
                if (status.maxTurns > 0 && !status.permanent)
                {
                    status.remainingTurns = Math.Min(status.remainingTurns, status.maxTurns);
                }

                _statuses.Add(status);
            }

            StatusApplied?.Invoke(this, status);
            MMEventManager.TriggerEvent(new StatusAppliedStateEvent(SceneRoot, status.kind));

            var source = DamageSource;
            if (source != null)
            {
                source.Passives.NotifyStatusInflicted(source, this, status, isNew);
            }
        }

        // The hitter can't apply regular statuses (Focus!Focus!), on anyone;
        // special ones (a charm, Food Coma, ...) still go through.
        private bool IsBlockedFromApplying(StatusEffectInstance status)
        {
            var source = DamageSource;
            return source != null
                   && status.kind.IsRegular()
                   && source._statuses.Exists(active => active.blocksApplyingStatuses && !active.IsExpired);
        }

        public bool HasStatus(StatusEffectKind kind)
        {
            return _statuses.Exists(status => status.kind == kind && !status.IsExpired);
        }

        public List<StatusEffectInstance> TakeStatuses(Predicate<StatusEffectInstance> match = null)
        {
            var taken = _statuses.FindAll(status => !status.IsExpired && (match == null || match(status)));
            for (var i = _statuses.Count - 1; i >= 0; i--)
            {
                if (match == null || match(_statuses[i]))
                {
                    RemoveStatusAt(i);
                }
            }

            return taken;
        }

        public IReadOnlyList<StatusEffectInstance> Statuses => _statuses.FindAll(status => !status.IsExpired);

        public bool RemoveStatusStack(StatusEffectKind kind)
        {
            var index = _statuses.FindIndex(status => status.kind == kind && !status.IsExpired);
            if (index < 0)
            {
                return false;
            }

            var status = _statuses[index];
            if (kind.IsCounter() && status.stacks > 1)
            {
                status.stacks--;
            }
            else if (kind.ExtendsOnReapply() && !status.permanent && status.remainingTurns > 1)
            {
                status.remainingTurns--;
            }
            else
            {
                RemoveStatusAt(index);
            }

            return true;
        }

        public int StacksOf(StatusEffectKind kind)
        {
            var counter = _statuses.Find(status => status.kind == kind && !status.IsExpired);
            return counter?.stacks ?? 0;
        }

        public void SpendStacks(StatusEffectKind kind, int count)
        {
            var index = _statuses.FindIndex(status => status.kind == kind && !status.IsExpired);
            if (index < 0 || count <= 0)
            {
                return;
            }

            _statuses[index].stacks -= count;
            if (_statuses[index].stacks <= 0)
            {
                RemoveStatusAt(index);
            }
        }

        // Raises StatusEndedStateEvent once the last status of its kind goes.
        private void RemoveStatusAt(int index)
        {
            var kind = _statuses[index].kind;
            _statuses.RemoveAt(index);
            if (!HasStatus(kind))
            {
                MMEventManager.TriggerEvent(new StatusEndedStateEvent(SceneRoot, kind));
            }
        }

        // Ticks every NON-skip status down by one turn (same "N of the owner's
        // own turns" semantics as TickTimedModifiers) and drops expired
        // entries. Skip statuses are ticked separately by ConsumeSkippedTurn,
        // from inside
        // the turn-skip itself, so the count of skipped turns is exactly the
        // authored duration. Turn-end statuses tick in ConsumeTurnEndStatuses.
        public void TickStatuses()
        {
            // Per-turn healing first, so a status heals on each of its turns,
            // the one it runs out on included.
            var heal = 0;
            foreach (var status in _statuses)
            {
                if (!status.IsExpired)
                {
                    heal += status.healPerTurn;
                }
            }

            if (heal > 0)
            {
                Heal(heal);
            }

            List<StatusEffectInstance> followUps = null;
            for (var i = _statuses.Count - 1; i >= 0; i--)
            {
                if (_statuses[i].skipsTurn || _statuses[i].CountsDownAtTurnEnd)
                {
                    continue;
                }

                _statuses[i].remainingTurns--;
                if (_statuses[i].IsExpired)
                {
                    if (_statuses[i].thenApplies != null)
                    {
                        (followUps ??= new List<StatusEffectInstance>()).Add(_statuses[i].thenApplies);
                    }

                    RemoveStatusAt(i);
                }
            }

            // Applied after the pass, so they start counting from the next tick.
            if (followUps != null && !IsDefeated)
            {
                foreach (var followUp in followUps)
                {
                    ApplyStatus(followUp);
                }
            }
        }

        // Burns one turn of every turn-end status (charms, suspect) as the
        // owner's turn ends, so each covers exactly its authored turns.
        public void ConsumeTurnEndStatuses()
        {
            for (var i = _statuses.Count - 1; i >= 0; i--)
            {
                if (!_statuses[i].CountsDownAtTurnEnd)
                {
                    continue;
                }

                _statuses[i].remainingTurns--;
                if (_statuses[i].IsExpired)
                {
                    RemoveStatusAt(i);
                }
            }
        }

        public void ConsumeSkippedTurn()
        {
            for (var i = _statuses.Count - 1; i >= 0; i--)
            {
                if (!_statuses[i].skipsTurn)
                {
                    continue;
                }

                _statuses[i].remainingTurns--;
                if (_statuses[i].IsExpired)
                {
                    RemoveStatusAt(i);
                }
            }
        }

        // Applies a skip status's own per-turn damage directly, bypassing
        // ModifyIncomingDamage, so a coma's damage is never re-taxed by its own
        // bonusDamageTakenPerHit/incomingDamageMultiplier (prevents a confusing
        // double-dip if a status ever authors both fields).
        public void ApplyStatusTickDamage(int amount)
        {
            ApplyDamageCore(amount);
        }

        // No AP pool (MaxAp 0, e.g. enemies): cards are free.
        public bool UsesAp => GetCurrentStats().MaxAp.Value > 0;

        public bool CanPayAp(SkillCardDefinition card) => !UsesAp || currentAp >= card.MinApToPlay;

        // AP playing card would spend now; 0 for characters without AP.
        public int ApCostOf(SkillCardDefinition card) => UsesAp ? card.ApToSpend(currentAp) : 0;

        public void SetAp(int amount)
        {
            var before = currentAp;
            currentAp = Mathf.Clamp(amount, 0, GetCurrentStats().MaxAp.Value);
            if (currentAp != before)
            {
                ApChanged?.Invoke(this);
            }
        }

        public void GainAp(int amount)
        {
            SetAp(currentAp + amount);
        }

        public bool TrySpendAp(int amount)
        {
            if (amount < 0 || currentAp < amount)
            {
                return false;
            }

            SetAp(currentAp - amount);
            return true;
        }

        // Gives back a card's AP — used only when a skill card opts into
        // refundOnAbort and its input minigame was aborted. Clamped, so an
        // AP-less character never gains any.
        public void RefundAp(int amount)
        {
            GainAp(amount);
        }

        // Called once the character's prefab has been instantiated for this
        // battle. Separate from the factories above because party/roster
        // composition is data-only and can happen before any prefab exists —
        // this is also the one place live CharacterStates get resolved, so
        // a misauthored prefab (missing component) fails fast, once, here.
        public void BindToSceneInstance(GameObject instantiatedRoot)
        {
            SceneRoot = instantiatedRoot;
            ResolveCharacterStates(instantiatedRoot);
        }

        private void ResolveCharacterStates(GameObject instantiatedRoot)
        {
            var liveStates = instantiatedRoot.GetComponentsInChildren<CharacterState>(true);
            foreach (var assetSideRef in definition.EnumerateCharacterStateReferences())
            {
                if (assetSideRef == null || _liveStateByAssetReference.ContainsKey(assetSideRef))
                {
                    continue;
                }

                // A skill card's state is matched by its card; any other by type.
                var live = assetSideRef.SkillCard != null
                    ? Array.Find(liveStates, state => state.SkillCard == assetSideRef.SkillCard)
                    : instantiatedRoot.GetComponentInChildren(assetSideRef.GetType(), true) as CharacterState;
                _liveStateByAssetReference[assetSideRef] = live;
            }
        }

        // Asset-side state that plays card on this character.
        public CharacterState SkillCardStateOf(SkillCardDefinition card)
        {
            return definition.FindSkillCardState(card);
        }

        public CharacterState ResolveLiveState(CharacterState assetSideReference)
        {
            return _liveStateByAssetReference.TryGetValue(assetSideReference, out var live) ? live : null;
        }

        // Notifies every passive on this participant that a skill card has
        // finished resolving (its effects have run) — once per card, from
        // either the one-shot or the live skill-card path.
        public void NotifyBattleStarted(IBattleQuery battle)
        {
            Passives.NotifyBattleStarted(new PassiveContext(battle, this, null, null, default));
        }

        public void NotifySkillCardResolved(IBattleQuery battle, SkillCardDefinition card, IReadOnlyList<ICombatTarget> targets, SkillPerformance performance)
        {
            Passives.NotifySkillCardResolved(new PassiveContext(battle, this, card, targets, performance));
        }

        // A passive's free action (e.g. the Gambler's slot machine); its
        // damage counts as this participant's.
        public bool TryUsePassiveAction(IBattleQuery battle)
        {
            DamageSource = this;
            try
            {
                return Passives.TryUseAction(new PassiveContext(battle, this, null, null, default));
            }
            finally
            {
                DamageSource = null;
            }
        }

        FactionTag ICombatTarget.Faction => Allegiance;
        bool ICombatTarget.IsDefeated => IsDefeated;
        StatBlock ICombatTarget.CurrentStats => GetCurrentStats();
        void ICombatTarget.ApplyDamage(int amount) => ApplyDamage(amount);
        int ICombatTarget.CurrentHp => currentHp;
        void ICombatTarget.Heal(int amount) => Heal(amount);
        PassiveRuntimeSet ICombatTarget.Passives => Passives;
        void ICombatTarget.ApplyStatus(StatusEffectInstance status) => ApplyStatus(status);
        bool ICombatTarget.HasStatus(StatusEffectKind kind) => HasStatus(kind);
        bool ICombatTarget.IsUntargetable => IsUntargetable;
        bool ICombatTarget.IsTaunting => IsTaunting;
        bool ICombatTarget.Avoids(ICombatTarget target) => Avoids(target);
        CharacterDefinition ICombatTarget.Definition => definition;
        IReadOnlyList<SkillCardDefinition> ICombatTarget.SkillCards => SkillCards;
        SkillCardDefinition ICombatTarget.LastUsedSkillCard => LastUsedSkillCard;
        void ICombatTarget.AddSkillCard(SkillCardDefinition card) => AddSkillCard(card);
        bool ICombatTarget.RemoveSkillCard(SkillCardDefinition card) => RemoveSkillCard(card);
        IReadOnlyList<SkillCardDefinition> ICombatTarget.ExtraSkillCards => ExtraSkillCards;
        void ICombatTarget.SetExtraSkillCard(int slot, SkillCardDefinition card) => SetExtraSkillCard(slot, card);
        bool ICombatTarget.ReplaceSkillCard(SkillCardDefinition card, SkillCardDefinition replacement) => ReplaceSkillCard(card, replacement);
    }
}
