using System.Collections.Generic;

namespace GARA.Characters
{
    // Generic convenience base for PassiveDefinition — handles the runtime
    // state creation/casting boilerplate so concrete passives just implement
    // the typed overloads below. Named without the <T> since a filename
    // can't carry it.
    public abstract class PassiveDefinition<TState> : PassiveDefinition
        where TState : PassiveRuntimeState, new()
    {
        public sealed override PassiveRuntimeState CreateRuntimeState()
        {
            var state = new TState();
            state.Definition = this;
            return state;
        }

        public sealed override void OnSkillCardResolved(in PassiveContext context, PassiveRuntimeState state)
        {
            if (state is TState typed)
            {
                OnSkillCardResolved(in context, typed);
            }
        }

        protected abstract void OnSkillCardResolved(in PassiveContext context, TState state);

        public sealed override void OnParticipantDefeated(in PassiveContext context, ICombatTarget defeated, ICombatTarget killer, PassiveRuntimeState state)
        {
            if (state is TState typed)
            {
                OnParticipantDefeated(in context, defeated, killer, typed);
            }
        }

        protected virtual void OnParticipantDefeated(in PassiveContext context, ICombatTarget defeated, ICombatTarget killer, TState state)
        {
        }

        public sealed override void OnHitLanded(ICombatTarget self, ICombatTarget target, int damage, PassiveRuntimeState state)
        {
            if (state is TState typed)
            {
                OnHitLanded(self, target, damage, typed);
            }
        }

        protected virtual void OnHitLanded(ICombatTarget self, ICombatTarget target, int damage, TState state)
        {
        }

        public sealed override void OnHealed(ICombatTarget self, ICombatTarget target, int amount, PassiveRuntimeState state)
        {
            if (state is TState typed)
            {
                OnHealed(self, target, amount, typed);
            }
        }

        protected virtual void OnHealed(ICombatTarget self, ICombatTarget target, int amount, TState state)
        {
        }

        public sealed override void OnStatusInflicted(ICombatTarget self, ICombatTarget target, StatusEffectInstance status, bool isNew, PassiveRuntimeState state)
        {
            if (state is TState typed)
            {
                OnStatusInflicted(self, target, status, isNew, typed);
            }
        }

        protected virtual void OnStatusInflicted(ICombatTarget self, ICombatTarget target, StatusEffectInstance status, bool isNew, TState state)
        {
        }

        public sealed override void OnHitTaken(ICombatTarget self, ICombatTarget attacker, int damage, PassiveRuntimeState state)
        {
            if (state is TState typed)
            {
                OnHitTaken(self, attacker, damage, typed);
            }
        }

        protected virtual void OnHitTaken(ICombatTarget self, ICombatTarget attacker, int damage, TState state)
        {
        }

        public sealed override void OnParried(ICombatTarget self, ICombatTarget attacker, PassiveRuntimeState state)
        {
            if (state is TState typed)
            {
                OnParried(self, attacker, typed);
            }
        }

        protected virtual void OnParried(ICombatTarget self, ICombatTarget attacker, TState state)
        {
        }

        public sealed override void OnHitBlocked(ICombatTarget self, ICombatTarget attacker, StatusEffectInstance shield, PassiveRuntimeState state)
        {
            if (state is TState typed)
            {
                OnHitBlocked(self, attacker, shield, typed);
            }
        }

        protected virtual void OnHitBlocked(ICombatTarget self, ICombatTarget attacker, StatusEffectInstance shield, TState state)
        {
        }

        public sealed override void OnSkillPerfectlyParried(ICombatTarget self, ICombatTarget attacker, SkillCardDefinition card, PassiveRuntimeState state)
        {
            if (state is TState typed)
            {
                OnSkillPerfectlyParried(self, attacker, card, typed);
            }
        }

        protected virtual void OnSkillPerfectlyParried(ICombatTarget self, ICombatTarget attacker, SkillCardDefinition card, TState state)
        {
        }

        public sealed override bool ForcesHarmlessReplay(ICombatTarget self, ICombatTarget attacker, SkillCardDefinition card, PassiveRuntimeState state)
        {
            return state is TState typed && ForcesHarmlessReplay(self, attacker, card, typed);
        }

        protected virtual bool ForcesHarmlessReplay(ICombatTarget self, ICombatTarget attacker, SkillCardDefinition card, TState state) => false;

        public sealed override void OnSkillHitNotParried(ICombatTarget self, ICombatTarget attacker, SkillCardDefinition card, PassiveRuntimeState state)
        {
            if (state is TState typed)
            {
                OnSkillHitNotParried(self, attacker, card, typed);
            }
        }

        protected virtual void OnSkillHitNotParried(ICombatTarget self, ICombatTarget attacker, SkillCardDefinition card, TState state)
        {
        }

        public sealed override float GetParryWindowBonus(ICombatTarget self, SkillCardDefinition card, PassiveRuntimeState state)
        {
            return state is TState typed ? GetParryWindowBonus(self, card, typed) : 0f;
        }

        protected virtual float GetParryWindowBonus(ICombatTarget self, SkillCardDefinition card, TState state) => 0f;

        public sealed override void OnStatusApplied(ICombatTarget self, ICombatTarget target, StatusEffectInstance status, PassiveRuntimeState state)
        {
            if (state is TState typed)
            {
                OnStatusApplied(self, target, status, typed);
            }
        }

        protected virtual void OnStatusApplied(ICombatTarget self, ICombatTarget target, StatusEffectInstance status, TState state)
        {
        }

        public sealed override bool TryGetSkillCardOffer(ICombatTarget self, ICollection<SkillCardDefinition> offered, PassiveRuntimeState state, out SkillCardOffer offer)
        {
            if (state is TState typed)
            {
                return TryGetSkillCardOffer(self, offered, typed, out offer);
            }

            offer = default;
            return false;
        }

        protected virtual bool TryGetSkillCardOffer(ICombatTarget self, ICollection<SkillCardDefinition> offered, TState state, out SkillCardOffer offer)
        {
            offer = default;
            return false;
        }

        public sealed override void ResolveSkillCardOffer(ICombatTarget self, in SkillCardOffer offer, SkillCardOfferChoice choice, PassiveRuntimeState state)
        {
            if (state is TState typed)
            {
                ResolveSkillCardOffer(self, in offer, choice, typed);
            }
        }

        protected virtual void ResolveSkillCardOffer(ICombatTarget self, in SkillCardOffer offer, SkillCardOfferChoice choice, TState state)
        {
        }

        public sealed override void OnTurnStarted(ICombatTarget self, PassiveRuntimeState state)
        {
            if (state is TState typed)
            {
                OnTurnStarted(self, typed);
            }
        }

        protected virtual void OnTurnStarted(ICombatTarget self, TState state)
        {
        }

        public sealed override void OnBattleStarted(in PassiveContext context, PassiveRuntimeState state)
        {
            if (state is TState typed)
            {
                OnBattleStarted(in context, typed);
            }
        }

        protected virtual void OnBattleStarted(in PassiveContext context, TState state)
        {
        }

        public sealed override IValueRangeRoller GetRangeRoller(PassiveRuntimeState state)
        {
            return state is TState typed ? GetRangeRoller(typed) : null;
        }

        protected virtual IValueRangeRoller GetRangeRoller(TState state) => null;

        public sealed override bool TryGetCounter(PassiveRuntimeState state, out int value)
        {
            if (state is TState typed)
            {
                return TryGetCounter(typed, out value);
            }

            value = 0;
            return false;
        }

        protected virtual bool TryGetCounter(TState state, out int value)
        {
            value = 0;
            return false;
        }

        public sealed override bool CanUseAction(ICombatTarget self, PassiveRuntimeState state)
        {
            return state is TState typed && CanUseAction(self, typed);
        }

        protected virtual bool CanUseAction(ICombatTarget self, TState state) => false;

        public sealed override void UseAction(in PassiveContext context, PassiveRuntimeState state)
        {
            if (state is TState typed)
            {
                UseAction(in context, typed);
            }
        }

        protected virtual void UseAction(in PassiveContext context, TState state)
        {
        }

        public sealed override bool TryConsumeExtraTurn(PassiveRuntimeState state)
        {
            return state is TState typed && TryConsumeExtraTurn(typed);
        }

        protected virtual bool TryConsumeExtraTurn(TState state) => false;

        public sealed override float GetDamageMultiplierAgainst(ICombatTarget self, ICombatTarget target, PassiveRuntimeState state)
        {
            return state is TState typed ? GetDamageMultiplierAgainst(self, target, typed) : 1f;
        }

        protected virtual float GetDamageMultiplierAgainst(ICombatTarget self, ICombatTarget target, TState state) => 1f;
    }
}
