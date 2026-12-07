using UnityEngine;

namespace GARA.Characters.Mermaid
{
    // Mermaid passive: she gains a fan each of her turns, up to a cap; fully
    // charming a foe brings every fan back. Cards spend fans for extra
    // effects (see ConsumeFanToHeal, FansShieldSelf).
    [CreateAssetMenu(menuName = "GARA/Characters/Passives/Fanbase", fileName = "FanbasePassive")]
    public class FanbasePassive : PassiveDefinition<FanbaseState>
    {
        [Min(1)]
        [SerializeField] private int maxFans = 6;

        [Min(0)]
        [SerializeField] private int fansPerTurn = 1;

        [Min(0)]
        [SerializeField] private int startingFans;

        public static int FansOf(ICombatTarget owner)
        {
            return TryGet(owner, out _, out var state) ? state.Fans : 0;
        }

        // Spends one fan, if any; a fan standing as a shield loses it too.
        public static bool TryConsumeFan(ICombatTarget owner)
        {
            if (!TryGet(owner, out _, out var state) || state.Fans == 0)
            {
                return false;
            }

            state.RemoveFan();
            if (state.FanShields.Count > state.Fans)
            {
                var shield = state.FanShields[state.FanShields.Count - 1];
                state.RemoveFanShield(shield);
                owner.TakeStatuses(status => status == shield);
            }

            Log(state);
            return true;
        }

        public static void RefillFans(ICombatTarget owner)
        {
            if (TryGet(owner, out var fanbase, out var state))
            {
                state.AddFans(fanbase.maxFans, fanbase.maxFans);
                Log(state);
            }
        }

        // Every fan blocks one hit until her next turn; a block spends it.
        public static void RaiseFanShields(ICombatTarget owner)
        {
            if (!TryGet(owner, out var fanbase, out var state))
            {
                return;
            }

            for (var i = state.FanShields.Count; i < state.Fans; i++)
            {
                var shield = new StatusEffectInstance(StatusEffectKind.Shielded, 1, fanbase.passiveId) { blocksNextHit = true };
                state.AddFanShield(shield);
                owner.ApplyStatus(shield);
            }
        }

        private static bool TryGet(ICombatTarget owner, out FanbasePassive fanbase, out FanbaseState state)
        {
            var passives = owner?.Passives;
            if (passives != null)
            {
                foreach (var passive in passives.Passives)
                {
                    if (passive is FanbasePassive match && passives.GetState(passive) is FanbaseState matchState)
                    {
                        fanbase = match;
                        state = matchState;
                        return true;
                    }
                }
            }

            fanbase = null;
            state = null;
            return false;
        }

        private static void Log(FanbaseState state)
        {
            Debug.Log($"[{nameof(FanbasePassive)}] fans {state.Fans}.");
        }

        protected override bool TryGetCounter(FanbaseState state, out int value)
        {
            value = state.Fans;
            return true;
        }

        protected override void OnSkillCardResolved(in PassiveContext context, FanbaseState state)
        {
        }

        protected override void OnBattleStarted(in PassiveContext context, FanbaseState state)
        {
            state.AddFans(startingFans, maxFans);
        }

        protected override void OnTurnStarted(ICombatTarget self, FanbaseState state)
        {
            // Last turn's fan shields have just expired.
            state.ClearFanShields();
            state.AddFans(fansPerTurn, maxFans);
            Log(state);
        }

        protected override void OnHitBlocked(ICombatTarget self, ICombatTarget attacker, StatusEffectInstance shield, FanbaseState state)
        {
            if (state.RemoveFanShield(shield))
            {
                state.RemoveFan();
                Log(state);
            }
        }
    }
}
