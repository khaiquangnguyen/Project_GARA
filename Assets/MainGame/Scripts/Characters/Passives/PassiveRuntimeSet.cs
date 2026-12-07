using System;
using System.Collections.Generic;
using UnityEngine;

namespace GARA.Characters
{
    // Per-participant collection of live PassiveRuntimeStates, one per
    // PassiveDefinition the owner's CharacterDefinition authors. Built once
    // (see CombatParticipant.Passives) and lives for the whole battle.
    public sealed class PassiveRuntimeSet
    {
        private readonly Dictionary<PassiveDefinition, PassiveRuntimeState> _statesByDefinition = new Dictionary<PassiveDefinition, PassiveRuntimeState>();
        private readonly List<PassiveDefinition> _passives = new List<PassiveDefinition>();

        public PassiveRuntimeSet(IReadOnlyList<PassiveDefinition> passives)
        {
            if (passives == null)
            {
                return;
            }

            foreach (var passive in passives)
            {
                if (passive == null || _statesByDefinition.ContainsKey(passive))
                {
                    continue;
                }

                var state = passive.CreateRuntimeState();
                state.CounterChanged += RaiseCounterChanged;
                _statesByDefinition[passive] = state;
                _passives.Add(passive);
            }
        }

        public IReadOnlyList<PassiveDefinition> Passives => _passives;

        public event Action CounterChanged;

        public bool LetsPartyParry
        {
            get
            {
                foreach (var passive in _passives)
                {
                    if (passive.LetsPartyParry)
                    {
                        return true;
                    }
                }

                return false;
            }
        }

        // The first passive's counter, if any passive shows one.
        public bool TryGetCounter(out int value)
        {
            foreach (var passive in _passives)
            {
                if (passive.TryGetCounter(_statesByDefinition[passive], out value))
                {
                    return true;
                }
            }

            value = 0;
            return false;
        }

        // Uses the first passive whose action is available right now.
        public bool TryUseAction(in PassiveContext context)
        {
            foreach (var passive in _passives)
            {
                var state = _statesByDefinition[passive];
                if (!passive.CanUseAction(context.Self, state))
                {
                    continue;
                }

                try
                {
                    passive.UseAction(in context, state);
                }
                catch (Exception ex)
                {
                    Debug.LogException(ex);
                }

                return true;
            }

            return false;
        }

        private void RaiseCounterChanged()
        {
            CounterChanged?.Invoke();
        }

        public PassiveRuntimeState GetState(PassiveDefinition passive)
        {
            return _statesByDefinition.TryGetValue(passive, out var state) ? state : null;
        }

        public TState GetState<TState>(PassiveDefinition passive) where TState : PassiveRuntimeState
        {
            return GetState(passive) as TState;
        }

        // The first state of type TState, whichever passive owns it.
        public bool TryGetState<TState>(out TState state) where TState : PassiveRuntimeState
        {
            foreach (var passive in _passives)
            {
                if (_statesByDefinition[passive] is TState typed)
                {
                    state = typed;
                    return true;
                }
            }

            state = null;
            return false;
        }

        public void NotifySkillCardResolved(in PassiveContext context)
        {
            foreach (var passive in _passives)
            {
                var state = _statesByDefinition[passive];
                try
                {
                    passive.OnSkillCardResolved(in context, state);
                }
                catch (Exception ex)
                {
                    Debug.LogException(ex);
                }
            }
        }

        public void NotifyParticipantDefeated(in PassiveContext context, ICombatTarget defeated, ICombatTarget killer)
        {
            foreach (var passive in _passives)
            {
                var state = _statesByDefinition[passive];
                try
                {
                    passive.OnParticipantDefeated(in context, defeated, killer, state);
                }
                catch (Exception ex)
                {
                    Debug.LogException(ex);
                }
            }
        }

        public void NotifyHitLanded(ICombatTarget self, ICombatTarget target, int damage)
        {
            foreach (var passive in _passives)
            {
                var state = _statesByDefinition[passive];
                try
                {
                    passive.OnHitLanded(self, target, damage, state);
                }
                catch (Exception ex)
                {
                    Debug.LogException(ex);
                }
            }
        }

        public void NotifyHealed(ICombatTarget self, ICombatTarget target, int amount)
        {
            foreach (var passive in _passives)
            {
                var state = _statesByDefinition[passive];
                try
                {
                    passive.OnHealed(self, target, amount, state);
                }
                catch (Exception ex)
                {
                    Debug.LogException(ex);
                }
            }
        }

        public void NotifyStatusInflicted(ICombatTarget self, ICombatTarget target, StatusEffectInstance status, bool isNew)
        {
            foreach (var passive in _passives)
            {
                var state = _statesByDefinition[passive];
                try
                {
                    passive.OnStatusInflicted(self, target, status, isNew, state);
                }
                catch (Exception ex)
                {
                    Debug.LogException(ex);
                }
            }
        }

        public void NotifyHitTaken(ICombatTarget self, ICombatTarget attacker, int damage)
        {
            foreach (var passive in _passives)
            {
                var state = _statesByDefinition[passive];
                try
                {
                    passive.OnHitTaken(self, attacker, damage, state);
                }
                catch (Exception ex)
                {
                    Debug.LogException(ex);
                }
            }
        }

        public void NotifyParried(ICombatTarget self, ICombatTarget attacker)
        {
            foreach (var passive in _passives)
            {
                var state = _statesByDefinition[passive];
                try
                {
                    passive.OnParried(self, attacker, state);
                }
                catch (Exception ex)
                {
                    Debug.LogException(ex);
                }
            }
        }

        public void NotifyHitBlocked(ICombatTarget self, ICombatTarget attacker, StatusEffectInstance shield)
        {
            foreach (var passive in _passives)
            {
                var state = _statesByDefinition[passive];
                try
                {
                    passive.OnHitBlocked(self, attacker, shield, state);
                }
                catch (Exception ex)
                {
                    Debug.LogException(ex);
                }
            }
        }

        public void NotifySkillPerfectlyParried(ICombatTarget self, ICombatTarget attacker, SkillCardDefinition card)
        {
            foreach (var passive in _passives)
            {
                var state = _statesByDefinition[passive];
                try
                {
                    passive.OnSkillPerfectlyParried(self, attacker, card, state);
                }
                catch (Exception ex)
                {
                    Debug.LogException(ex);
                }
            }
        }

        public void NotifyStatusApplied(ICombatTarget self, ICombatTarget target, StatusEffectInstance status)
        {
            foreach (var passive in _passives)
            {
                var state = _statesByDefinition[passive];
                try
                {
                    passive.OnStatusApplied(self, target, status, state);
                }
                catch (Exception ex)
                {
                    Debug.LogException(ex);
                }
            }
        }

        public bool TryGetSkillCardOffer(ICombatTarget self, ICollection<SkillCardDefinition> offered, out SkillCardOffer offer)
        {
            foreach (var passive in _passives)
            {
                if (passive.TryGetSkillCardOffer(self, offered, _statesByDefinition[passive], out offer))
                {
                    return true;
                }
            }

            offer = default;
            return false;
        }

        public void ResolveSkillCardOffer(ICombatTarget self, in SkillCardOffer offer, SkillCardOfferChoice choice)
        {
            if (offer.passive != null && _statesByDefinition.TryGetValue(offer.passive, out var state))
            {
                offer.passive.ResolveSkillCardOffer(self, in offer, choice, state);
            }
        }

        public void NotifyTurnStarted(ICombatTarget self)
        {
            foreach (var passive in _passives)
            {
                var state = _statesByDefinition[passive];
                try
                {
                    passive.OnTurnStarted(self, state);
                }
                catch (Exception ex)
                {
                    Debug.LogException(ex);
                }
            }
        }

        public void NotifyBattleStarted(in PassiveContext context)
        {
            foreach (var passive in _passives)
            {
                var state = _statesByDefinition[passive];
                try
                {
                    passive.OnBattleStarted(in context, state);
                }
                catch (Exception ex)
                {
                    Debug.LogException(ex);
                }
            }
        }

        public void NotifySkillHitNotParried(ICombatTarget self, ICombatTarget attacker, SkillCardDefinition card)
        {
            foreach (var passive in _passives)
            {
                var state = _statesByDefinition[passive];
                try
                {
                    passive.OnSkillHitNotParried(self, attacker, card, state);
                }
                catch (Exception ex)
                {
                    Debug.LogException(ex);
                }
            }
        }

        // Asks passives in order; the first that forces the replay uses it.
        public bool ForcesHarmlessReplay(ICombatTarget self, ICombatTarget attacker, SkillCardDefinition card)
        {
            foreach (var passive in _passives)
            {
                try
                {
                    if (passive.ForcesHarmlessReplay(self, attacker, card, _statesByDefinition[passive]))
                    {
                        return true;
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogException(ex);
                }
            }

            return false;
        }

        // Sum of every passive's parry window bonus against card, in seconds.
        public float ParryWindowBonus(ICombatTarget self, SkillCardDefinition card)
        {
            var bonus = 0f;
            foreach (var passive in _passives)
            {
                try
                {
                    bonus += passive.GetParryWindowBonus(self, card, _statesByDefinition[passive]);
                }
                catch (Exception ex)
                {
                    Debug.LogException(ex);
                }
            }

            return bonus;
        }

        // Product of every passive's damage multiplier against target.
        public float DamageMultiplierAgainst(ICombatTarget self, ICombatTarget target)
        {
            var multiplier = 1f;
            foreach (var passive in _passives)
            {
                try
                {
                    multiplier *= passive.GetDamageMultiplierAgainst(self, target, _statesByDefinition[passive]);
                }
                catch (Exception ex)
                {
                    Debug.LogException(ex);
                }
            }

            return multiplier;
        }

        public bool TryGetRangeRoller(out IValueRangeRoller roller)
        {
            foreach (var passive in _passives)
            {
                var candidate = passive.GetRangeRoller(_statesByDefinition[passive]);
                if (candidate != null)
                {
                    roller = candidate;
                    return true;
                }
            }

            roller = null;
            return false;
        }

        // Asks every passive (no short-circuit) so each clears its own pending
        // flag; multiple grants still collapse into one extra turn.
        public bool TryConsumeExtraTurn()
        {
            var granted = false;
            foreach (var passive in _passives)
            {
                granted |= passive.TryConsumeExtraTurn(_statesByDefinition[passive]);
            }

            return granted;
        }

        public void ResetAll()
        {
            foreach (var state in _statesByDefinition.Values)
            {
                state.Reset();
            }
        }
    }
}
