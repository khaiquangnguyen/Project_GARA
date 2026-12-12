using System;

namespace GARA.Characters
{
    // Where a swing opens its parry reaction: LeadSeconds of game time before
    // its first hit (or at the clip's start if the hit comes sooner).
    public sealed class ParryWindow
    {
        private readonly Action<float> _open;
        private readonly Action _announce;
        private bool _announced;

        // announce (optional) runs announceSeconds before the window opens.
        public ParryWindow(float leadSeconds, Action<float> open, float announceSeconds = 0f, Action announce = null)
        {
            LeadSeconds = leadSeconds;
            _open = open;
            AnnounceSeconds = announce != null ? announceSeconds : 0f;
            _announce = announce;
        }

        public float LeadSeconds { get; }

        public float AnnounceSeconds { get; }

        // Seconds to hold back a swing secondsToHit from its hit so the
        // announcement fits before the window opens.
        public float HoldSeconds(float secondsToHit)
        {
            return Math.Max(0f, AnnounceSeconds - Math.Max(0f, secondsToHit - LeadSeconds));
        }

        // Only the first call counts.
        public void Announce()
        {
            if (_announced)
            {
                return;
            }

            _announced = true;
            _announce?.Invoke();
        }

        // Game-time seconds left until the hit, -1 when unknown.
        public void Open(float secondsToHit)
        {
            _open?.Invoke(secondsToHit);
        }
    }
}
