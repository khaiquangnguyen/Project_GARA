using System;

namespace GARA.Characters.Gambler
{
    // The game a Gambler card plays, one decision at a time: a per-press
    // game (IPerPressGame) or a hand built up then scored (IHandGame).
    [Serializable]
    public abstract class GamblingGame
    {
        public abstract Type OutcomeType { get; }
    }

    [Serializable]
    public abstract class GamblingGame<TOutcome> : GamblingGame where TOutcome : GambleOutcome
    {
        public override Type OutcomeType => typeof(TOutcome);
    }
}
