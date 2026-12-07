using System;
using System.Collections.Generic;

namespace GARA.Characters.Mermaid
{
    // The Mermaid's fans, and the shields standing in for them this turn.
    public sealed class FanbaseState : PassiveRuntimeState
    {
        private readonly List<StatusEffectInstance> _fanShields = new List<StatusEffectInstance>();

        public int Fans { get; private set; }

        public IReadOnlyList<StatusEffectInstance> FanShields => _fanShields;

        public void AddFans(int amount, int max)
        {
            Fans = Math.Clamp(Fans + amount, 0, max);
            RaiseCounterChanged();
        }

        public void RemoveFan()
        {
            if (Fans > 0)
            {
                Fans--;
                RaiseCounterChanged();
            }
        }

        public void AddFanShield(StatusEffectInstance shield)
        {
            _fanShields.Add(shield);
        }

        public bool RemoveFanShield(StatusEffectInstance shield)
        {
            return _fanShields.Remove(shield);
        }

        public void ClearFanShields()
        {
            _fanShields.Clear();
        }

        public override void Reset()
        {
            Fans = 0;
            _fanShields.Clear();
            RaiseCounterChanged();
        }
    }
}
