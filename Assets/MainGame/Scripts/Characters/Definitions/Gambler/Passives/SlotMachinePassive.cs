using System;
using UnityEngine;
using UnityEngine.Serialization;

namespace GARA.Characters.Gambler
{
    // Gambler passive: every card the Gambler finishes banks its coins
    // (GamblerSkillCard.coinsEarned), and so does every foe it defeats
    // (coinsPerKill + any bounty on the foe). On its own turn, between cards, the
    // Gambler can go all-in (PassiveAction) to spin the reels; the bigger the
    // pot, the better its bet tier pays. Each reel pays its symbol's reward;
    // all reels on one symbol pay its jackpot reward instead.
    [CreateAssetMenu(menuName = "GARA/Characters/Passives/Slot Machine", fileName = "SlotMachinePassive")]
    public class SlotMachinePassive : PassiveDefinition<SlotMachineState>
    {
        [Tooltip("Reels per spin; all of them on one symbol is a jackpot.")]
        [Min(2)]
        [SerializeField] private int reelCount = 3;

        [Tooltip("Most coins the Gambler can bank.")]
        [Min(1)]
        [SerializeField] private int maxCoins = 10;

        [Tooltip("Coins banked when the battle starts.")]
        [Min(0)]
        [SerializeField] private int startingCoins = 10;

        [Tooltip("Coins for every foe the Gambler defeats, on top of any bounty on it.")]
        [Min(0)]
        [SerializeField] private int coinsPerKill = 4;

        [Tooltip("Whether an aborted card still earns its coins.")]
        [FormerlySerializedAs("spinOnAbort")]
        [SerializeField] private bool coinsOnAbort;

        [Tooltip("A spin uses the highest tier its pot reaches; below the lowest, it can't spin.")]
        [SerializeField] private SlotBetTier[] betTiers =
        {
            new SlotBetTier { minCoins = 1, payoutMultiplier = 1f, matchChance = 0f },
            new SlotBetTier { minCoins = 3, payoutMultiplier = 1.5f, matchChance = 0.15f },
            new SlotBetTier { minCoins = 6, payoutMultiplier = 2.5f, matchChance = 0.3f },
            new SlotBetTier { minCoins = 10, payoutMultiplier = 4f, matchChance = 0.5f }
        };

        [SerializeField] private SlotSymbol[] symbols =
        {
            new SlotSymbol
            {
                symbolName = "Cherry",
                reward = new SelfHealSlotReward { amount = 8 },
                jackpotReward = new SelfHealSlotReward { amount = 40 }
            },
            new SlotSymbol
            {
                symbolName = "Bomb",
                reward = new DamageSlotReward { damage = 6 },
                jackpotReward = new DamageSlotReward { damage = 30 }
            },
            new SlotSymbol
            {
                symbolName = "Fist",
                reward = new PowerUpSlotReward { damageIncrease = 0.2f, turns = 2 },
                jackpotReward = new PowerUpSlotReward { damageIncrease = 1f, turns = 3 }
            },
            new SlotSymbol
            {
                symbolName = "Shield",
                reward = new SelfStatSlotReward { stat = StatKind.Defense, magnitude = 3, turns = 2 },
                jackpotReward = new SelfStatSlotReward { stat = StatKind.Defense, magnitude = 12, turns = 3 }
            }
        };

        private readonly IGambleRandom _rng = new UnityGambleRandom();

        public int MaxCoins => maxCoins;

        protected override void OnBattleStarted(in PassiveContext context, SlotMachineState state)
        {
            state.AddCoins(startingCoins);
        }

        protected override void OnSkillCardResolved(in PassiveContext context, SlotMachineState state)
        {
            if (context.Card is GamblerSkillCard card && (!context.Performance.WasAborted || coinsOnAbort))
            {
                state.AddCoins(card.coinsEarned);
            }
        }

        // A foe the Gambler defeats pays coinsPerKill plus its bounty; any
        // other defeat just clears the bounty.
        protected override void OnParticipantDefeated(in PassiveContext context, ICombatTarget defeated, ICombatTarget killer, SlotMachineState state)
        {
            var bounty = state.TakeBounty(defeated);
            if (killer == context.Self && defeated.Faction != context.Self.Faction)
            {
                state.AddCoins(coinsPerKill + bounty);
            }
        }

        protected override bool TryGetCounter(SlotMachineState state, out int value)
        {
            value = state.Coins;
            return true;
        }

        protected override bool CanUseAction(ICombatTarget self, SlotMachineState state)
        {
            return self != null && !self.IsDefeated && TierFor(state.Coins) != null;
        }

        protected override void UseAction(in PassiveContext context, SlotMachineState state)
        {
            var tier = TierFor(state.Coins);
            var spin = Spin(tier.matchChance);
            if (spin == null)
            {
                return;
            }

            var bet = state.TakeAllCoins();
            var jackpot = IsJackpot(spin);
            state.Record(spin, jackpot);
            GambleEvents.RaiseSlotSpun(context.Self, spin, jackpot, bet);
            Debug.Log($"[{nameof(SlotMachinePassive)}] {bet} coin(s), x{tier.payoutMultiplier}: {string.Join(" | ", Array.ConvertAll(spin, symbol => symbol.symbolName))}{(jackpot ? " — JACKPOT!" : "")}");

            if (jackpot)
            {
                spin[0].jackpotReward?.Apply(context, tier.payoutMultiplier);
                return;
            }

            foreach (var symbol in spin)
            {
                symbol.reward?.Apply(context, tier.payoutMultiplier);
            }
        }

        // The highest tier the pot reaches; null below the lowest.
        private SlotBetTier TierFor(int coins)
        {
            SlotBetTier best = null;
            foreach (var tier in betTiers)
            {
                if (tier != null && coins >= tier.minCoins && (best == null || tier.minCoins > best.minCoins))
                {
                    best = tier;
                }
            }

            return best;
        }

        // Null when there's nothing to land on.
        private SlotSymbol[] Spin(float matchChance)
        {
            var totalWeight = 0;
            foreach (var symbol in symbols)
            {
                totalWeight += symbol != null ? symbol.weight : 0;
            }

            if (totalWeight <= 0)
            {
                return null;
            }

            var spin = new SlotSymbol[reelCount];
            for (var reel = 0; reel < reelCount; reel++)
            {
                spin[reel] = reel > 0 && _rng.Value01() < matchChance ? spin[0] : Pick(_rng.Range(0, totalWeight));
            }

            return spin;
        }

        private SlotSymbol Pick(int roll)
        {
            foreach (var symbol in symbols)
            {
                if (symbol == null || symbol.weight <= 0)
                {
                    continue;
                }

                if (roll < symbol.weight)
                {
                    return symbol;
                }

                roll -= symbol.weight;
            }

            throw new InvalidOperationException("Roll exceeded the total symbol weight.");
        }

        private static bool IsJackpot(SlotSymbol[] spin)
        {
            for (var reel = 1; reel < spin.Length; reel++)
            {
                if (spin[reel] != spin[0])
                {
                    return false;
                }
            }

            return true;
        }

        private void OnValidate()
        {
            foreach (var symbol in symbols)
            {
                if (symbol != null && symbol.weight > 0 && (symbol.reward == null || symbol.jackpotReward == null))
                {
                    Debug.LogWarning($"{name}: slot symbol '{symbol.symbolName}' is missing its reward or jackpot reward.", this);
                }
            }

            if (TierFor(maxCoins) == null)
            {
                Debug.LogWarning($"{name}: no bet tier is reachable within {maxCoins} coins — the Gambler can never spin.", this);
            }
        }
    }
}
