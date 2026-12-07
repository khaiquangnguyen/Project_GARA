using System.Collections.Generic;

namespace GARA.Characters.Filmmaker
{
    // Enemies already made to reenact this battle.
    public sealed class ReenactState : PassiveRuntimeState
    {
        public readonly HashSet<ICombatTarget> reenacted = new HashSet<ICombatTarget>();

        public override void Reset()
        {
            reenacted.Clear();
        }
    }
}
