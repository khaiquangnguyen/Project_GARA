using System.Collections.Generic;

namespace GARA.Characters.Gambler
{
    // Coins banked for the next spin, coins bountied on foes, and the last
    // spin for displays to read.
    public sealed class SlotMachineState : PassiveRuntimeState
    {
        private readonly Dictionary<ICombatTarget, int> _bounties = new Dictionary<ICombatTarget, int>();
        private SlotSymbol[] _lastSpin = System.Array.Empty<SlotSymbol>();

        public int Coins { get; private set; }

        public IReadOnlyList<SlotSymbol> LastSpin => _lastSpin;

        public bool LastSpinWasJackpot { get; private set; }

        public int JackpotCount { get; private set; }

        // The character's coin stack, if it has the Slot Machine passive.
        public static SlotMachineState Of(ICombatTarget character)
        {
            return character?.Passives != null && character.Passives.TryGetState<SlotMachineState>(out var state) ? state : null;
        }

        // Banks amount (negative = loses coins), within 0 and the passive's
        // max.
        public void AddCoins(int amount)
        {
            var max = Definition is SlotMachinePassive passive ? passive.MaxCoins : int.MaxValue;
            var coins = System.Math.Clamp(Coins + amount, 0, max);
            if (coins != Coins)
            {
                Coins = coins;
                RaiseCounterChanged();
            }
        }

        // Empties the pot; returns what was in it.
        public int TakeAllCoins()
        {
            var coins = Coins;
            Coins = 0;
            RaiseCounterChanged();
            return coins;
        }

        public int BountyOn(ICombatTarget target)
        {
            return _bounties.TryGetValue(target, out var coins) ? coins : 0;
        }

        public void AddBounty(ICombatTarget target, int coins)
        {
            _bounties[target] = BountyOn(target) + coins;
        }

        // Clears target's bounty; returns what it held.
        public int TakeBounty(ICombatTarget target)
        {
            var coins = BountyOn(target);
            _bounties.Remove(target);
            return coins;
        }

        public void Record(SlotSymbol[] spin, bool jackpot)
        {
            _lastSpin = spin;
            LastSpinWasJackpot = jackpot;
            if (jackpot)
            {
                JackpotCount++;
            }
        }

        public override void Reset()
        {
            _bounties.Clear();
            _lastSpin = System.Array.Empty<SlotSymbol>();
            Coins = 0;
            LastSpinWasJackpot = false;
            JackpotCount = 0;
        }
    }
}
