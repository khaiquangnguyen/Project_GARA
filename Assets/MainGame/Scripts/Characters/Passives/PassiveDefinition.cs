using System.Collections.Generic;
using UnityEngine;

namespace GARA.Characters
{
    // Authored asset for one always-on class passive. Stateless by design —
    // any mutable state lives in the PassiveRuntimeState this creates, kept
    // on the owning participant's PassiveRuntimeSet, so the same asset can
    // be shared across every character with the passive.
    public abstract class PassiveDefinition : ScriptableObject
    {
        public string passiveId;

        public string displayName;

        [TextArea]
        public string description;

        public Sprite icon;

        public abstract PassiveRuntimeState CreateRuntimeState();

        // True lets every member of the owner's party parry, even once the
        // owner is defeated; without one, nobody in that party can.
        public virtual bool LetsPartyParry => false;

        public abstract void OnSkillCardResolved(in PassiveContext context, PassiveRuntimeState state);

        // Any participant on either side (never the owner itself) was just
        // defeated; killer is whose skill dealt the blow, or null.
        // context.Card is null.
        public virtual void OnParticipantDefeated(in PassiveContext context, ICombatTarget defeated, ICombatTarget killer, PassiveRuntimeState state)
        {
        }

        // The owner's skill just landed damage on target (not a parried,
        // evaded or blocked hit). Fires once per hit, mid-effect.
        public virtual void OnHitLanded(ICombatTarget self, ICombatTarget target, int damage, PassiveRuntimeState state)
        {
        }

        // The owner's skill just restored HP to target (the owner included).
        public virtual void OnHealed(ICombatTarget self, ICombatTarget target, int amount, PassiveRuntimeState state)
        {
        }

        // The owner's skill just gave target a status; isNew = it had none
        // of that kind yet.
        public virtual void OnStatusInflicted(ICombatTarget self, ICombatTarget target, StatusEffectInstance status, bool isNew, PassiveRuntimeState state)
        {
        }

        // The owner was hit by attacker's skill (the hit landed).
        public virtual void OnHitTaken(ICombatTarget self, ICombatTarget attacker, int damage, PassiveRuntimeState state)
        {
        }

        // The owner parried one hit of attacker's skill.
        public virtual void OnParried(ICombatTarget self, ICombatTarget attacker, PassiveRuntimeState state)
        {
        }

        // A blocking stack (see StatusEffectInstance.blocksNextHit) of the
        // owner's was just used up on attacker's hit; attacker may be null.
        public virtual void OnHitBlocked(ICombatTarget self, ICombatTarget attacker, StatusEffectInstance shield, PassiveRuntimeState state)
        {
        }

        // The owner parried every hit attacker's card aimed at them.
        public virtual void OnSkillPerfectlyParried(ICombatTarget self, ICombatTarget attacker, SkillCardDefinition card, PassiveRuntimeState state)
        {
        }

        // The owner perfectly parried attacker's card; true makes attacker
        // play it again at once, with no damage or statuses.
        public virtual bool ForcesHarmlessReplay(ICombatTarget self, ICombatTarget attacker, SkillCardDefinition card, PassiveRuntimeState state) => false;

        // A hit of attacker's card reached the owner outside a parry window.
        public virtual void OnSkillHitNotParried(ICombatTarget self, ICombatTarget attacker, SkillCardDefinition card, PassiveRuntimeState state)
        {
        }

        // Seconds added to the owner's parry window against card.
        public virtual float GetParryWindowBonus(ICombatTarget self, SkillCardDefinition card, PassiveRuntimeState state) => 0f;

        // Any participant (the owner included) just gained or extended a status.
        public virtual void OnStatusApplied(ICombatTarget self, ICombatTarget target, StatusEffectInstance status, PassiveRuntimeState state)
        {
        }

        // The next card to offer the owner as their turn starts, skipping
        // those already offered this turn (see SkillCardOffer).
        public virtual bool TryGetSkillCardOffer(ICombatTarget self, ICollection<SkillCardDefinition> offered, PassiveRuntimeState state, out SkillCardOffer offer)
        {
            offer = default;
            return false;
        }

        public virtual void ResolveSkillCardOffer(ICombatTarget self, in SkillCardOffer offer, SkillCardOfferChoice choice, PassiveRuntimeState state)
        {
        }

        // The owner's own turn just started, after its statuses ticked.
        public virtual void OnTurnStarted(ICombatTarget self, PassiveRuntimeState state)
        {
        }

        // Once, before the battle's first turn. context.Card is null.
        public virtual void OnBattleStarted(in PassiveContext context, PassiveRuntimeState state)
        {
        }

        public virtual IValueRangeRoller GetRangeRoller(PassiveRuntimeState state) => null;

        // A number the owner's status bar shows beside HP/MP (e.g. fans).
        public virtual bool TryGetCounter(PassiveRuntimeState state, out int value)
        {
            value = 0;
            return false;
        }

        // A free action the owner can take on its own turn (PassiveAction
        // key) without using a card. context.Card is null.
        public virtual bool CanUseAction(ICombatTarget self, PassiveRuntimeState state) => false;

        public virtual void UseAction(in PassiveContext context, PassiveRuntimeState state)
        {
        }

        // Asked once as the owner's turn ends; true grants them another turn.
        public virtual bool TryConsumeExtraTurn(PassiveRuntimeState state) => false;

        // Scales every hit the owner's skills land on target (1 = unchanged).
        public virtual float GetDamageMultiplierAgainst(ICombatTarget self, ICombatTarget target, PassiveRuntimeState state) => 1f;
    }
}
