namespace GARA.Characters.Dancer
{
    public sealed class EncoreState : PassiveRuntimeState
    {
        public bool extraTurnPending;

        public override void Reset()
        {
            extraTurnPending = false;
        }
    }
}
