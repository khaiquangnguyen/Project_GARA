using System;

namespace GARA.Characters
{
    // Where a swing opens its parry reaction: LeadSeconds of game time before
    // its first hit (or at the clip's start if the hit comes sooner).
    public sealed class ParryWindow
    {
        private readonly Action<float> _open;

        public ParryWindow(float leadSeconds, Action<float> open)
        {
            LeadSeconds = leadSeconds;
            _open = open;
        }

        public float LeadSeconds { get; }

        // Game-time seconds left until the hit, -1 when unknown.
        public void Open(float secondsToHit)
        {
            _open?.Invoke(secondsToHit);
        }
    }
}
