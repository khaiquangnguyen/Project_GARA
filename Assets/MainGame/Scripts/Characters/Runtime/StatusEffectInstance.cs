using System.Collections.Generic;

namespace GARA.Characters
{
    public enum StatusEffectKind
    {
        FoodComa,
        Noirified,
        Charmed,
        Slowed,
        Weakened,
        Evasive,
        Invulnerable,
        Powered,
        Exorcised,
        Shielded,
        Vulnerable,
        Hardened,
        WellFed,
        Taunting,
        Invisible,
        FriendlyForm,
        FoeForm,
        ActingAgain,
        CallingCut,
        ShowingByExample,
        Unfocused,
        Rush,
        Marked,
        Rehearsed,
        Satiety,
        Clamor,
        CookingMaster
    }

    // One active status inflicted on a participant. Deliberately data-only and
    // generic: the combat loop reads the flags/values, statuses never contain
    // behaviour. Owned and ticked by ICombatTarget's implementor
    // (CombatParticipant), exactly like TimedStatModifier.
    public sealed class StatusEffectInstance : IStatModifierSource
    {
        public StatusEffectKind kind;
        public int remainingTurns;

        // Reapplying never takes the active status past this many turns
        // (stacks); 0 = no cap, stacks keep adding up.
        public int maxTurns;
        public bool permanent;
        public bool skipsTurn;
        public int damagePerSkippedTurn;

        // HP restored at the start of each of the owner's turns while it lasts
        // (see CombatParticipant.TickStatuses).
        public int healPerTurn;

        // The owner can't be healed while it lasts (e.g. Food Coma).
        public bool blocksHealing;
        public int bonusDamageTakenPerHit;
        public float incomingDamageMultiplier = 1f;
        public float speedMultiplier = 1f;

        // Scale the Attack / Defense stats (against their base values).
        public float attackMultiplier = 1f;
        public float defenseMultiplier = 1f;

        // Negates the next incoming hit, then is used up (one per stack).
        public bool evadesNextHit;

        // Blocks the next incoming hit, then is used up (one per stack).
        public bool blocksNextHit;

        // Negates every incoming hit while it lasts.
        public bool negatesHits;

        // Scales the damage this character's own skills deal.
        public float outgoingDamageMultiplier = 1f;

        // Set on a charm: the side the character fights for (and whose
        // player/AI picks its cards) while it lasts. Counts down per turn
        // taken charmed, not at turn start.
        public FactionTag? charmedTo;

        // Applied to the owner when this runs out on its own (a turn-start
        // tick), not when it's removed early (cleansed, swapped, ...).
        public StatusEffectInstance thenApplies;

        // Opponents' cards can't pick this character; hit-all cards still land.
        public bool untargetable;

        // Lost once the character plays a card, takes damage or gains
        // another status.
        public bool endsOnInteraction;

        // Opponents' target-picking cards must pick this character.
        public bool taunts;

        // This character's target-picking cards skip it while any other
        // pick is left.
        public ICombatTarget avoids;

        // Counts down at the end of each of the owner's turns, so it covers
        // exactly that many of them.
        public bool ticksAtTurnEnd;

        // While it lasts, each opponent's hit past this many (counted per
        // opponent) is interrupted along with the rest of its attack; 0 = off.
        public int cutsAfterHits;

        // The owner's next perfect parry of an AI card plays that card back
        // at its user, in the user's form; used up then.
        public bool countersPerfectParry;

        // The owner can't apply statuses while it lasts (see
        // CombatParticipant.ApplyStatus).
        public bool blocksApplyingStatuses;

        // On its next turn the owner replays forcedCard on forcedTarget,
        // whoever else taunts.
        public SkillCardDefinition forcedCard;
        public ICombatTarget forcedTarget;

        // While it lasts, a target-picking card played by someone the owner
        // poses as a friendly of may pick the owner instead (0-1 chance).
        public float drawsFriendlyTargetingChance;

        // Poses as one of its opponents rather than one of its own side.
        public bool posesAsOpponent;

        // The owner's next card is replayed by a mirror figure of the owner once
        // it resolves (Mirror Practice); used up when that card starts (see
        // CombatParticipant.TakeDoublesNextCard).
        public bool doublesNextCard;

        // A counter status's stack count (see IsCounter); unused otherwise.
        public int stacks;

        public string sourceId;

        public StatusEffectInstance(StatusEffectKind kind, int remainingTurns, string sourceId)
        {
            this.kind = kind;
            this.remainingTurns = remainingTurns;
            this.sourceId = sourceId;
        }

        // Lasts until the battle ends; never ticks down.
        public static StatusEffectInstance Permanent(StatusEffectKind kind, string sourceId)
        {
            return new StatusEffectInstance(kind, 0, sourceId) { permanent = true };
        }

        // A passive's tally (Satiety, Clamor, ...): permanent, stacks add up.
        public static StatusEffectInstance Counter(StatusEffectKind kind, int stacks, string sourceId)
        {
            return new StatusEffectInstance(kind, 0, sourceId) { permanent = true, stacks = stacks };
        }

        public static StatusEffectInstance Charm(FactionTag side, int turns, string sourceId)
        {
            return new StatusEffectInstance(StatusEffectKind.Charmed, turns, sourceId) { charmedTo = side };
        }

        public static StatusEffectInstance Invisible(string sourceId)
        {
            var invisible = Permanent(StatusEffectKind.Invisible, sourceId);
            invisible.untargetable = true;
            invisible.endsOnInteraction = true;
            return invisible;
        }

        // The Mimic's disguise: lasts until it's replaced on its next card.
        public static StatusEffectInstance Form(bool asOpponent, float redirectChance, string sourceId)
        {
            var form = Permanent(asOpponent ? StatusEffectKind.FoeForm : StatusEffectKind.FriendlyForm, sourceId);
            form.posesAsOpponent = asOpponent;
            form.drawsFriendlyTargetingChance = redirectChance;
            return form;
        }

        public static StatusEffectInstance Taunt(int turns, string sourceId)
        {
            return new StatusEffectInstance(StatusEffectKind.Taunting, turns, sourceId) { taunts = true };
        }

        // Shown as Suspect: deals less damage and steers clear of the detective.
        public static StatusEffectInstance Suspect(ICombatTarget detective, int turns, float damageMultiplier, string sourceId)
        {
            return new StatusEffectInstance(StatusEffectKind.Noirified, turns, sourceId)
            {
                avoids = detective,
                outgoingDamageMultiplier = damageMultiplier,
                ticksAtTurnEnd = true
            };
        }

        public static StatusEffectInstance Cut(int hits, int turns, string sourceId)
        {
            return new StatusEffectInstance(StatusEffectKind.CallingCut, turns, sourceId) { cutsAfterHits = hits };
        }

        public static StatusEffectInstance ShowByExample(int turns, string sourceId)
        {
            return new StatusEffectInstance(StatusEffectKind.ShowingByExample, turns, sourceId) { countersPerfectParry = true };
        }

        // Covers the owner's next turn.
        public static StatusEffectInstance FocusFocus(int turns, string sourceId)
        {
            return new StatusEffectInstance(StatusEffectKind.Unfocused, turns, sourceId)
            {
                blocksApplyingStatuses = true,
                ticksAtTurnEnd = true
            };
        }

        public static StatusEffectInstance ActAgain(SkillCardDefinition card, ICombatTarget target, string sourceId)
        {
            return new StatusEffectInstance(StatusEffectKind.ActingAgain, 1, sourceId)
            {
                forcedCard = card,
                forcedTarget = target,
                ticksAtTurnEnd = true
            };
        }

        // A separate copy, e.g. to give another character the same status.
        public StatusEffectInstance Clone()
        {
            return (StatusEffectInstance)MemberwiseClone();
        }

        // Ticks at the end of the owner's turn rather than the start.
        public bool CountsDownAtTurnEnd => ticksAtTurnEnd || charmedTo.HasValue;

        public bool IsExpired => !permanent && remainingTurns <= 0;

        public IEnumerable<StatModifier> GetModifiers()
        {
            if (IsExpired)
            {
                yield break;
            }

            if (speedMultiplier != 1f)
            {
                yield return new StatModifier<SpeedStat> { Mode = ModifierMode.PercentOfBase, Value = speedMultiplier - 1f };
            }

            if (attackMultiplier != 1f)
            {
                yield return new StatModifier<AttackStat> { Mode = ModifierMode.PercentOfBase, Value = attackMultiplier - 1f };
            }

            if (defenseMultiplier != 1f)
            {
                yield return new StatModifier<DefenseStat> { Mode = ModifierMode.PercentOfBase, Value = defenseMultiplier - 1f };
            }
        }
    }
}
