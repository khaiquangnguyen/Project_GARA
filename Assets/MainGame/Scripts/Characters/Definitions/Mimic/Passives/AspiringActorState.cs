using System.Collections.Generic;

namespace GARA.Characters.Mimic
{
    // The skills copied at battle start.
    public sealed class AspiringActorState : PassiveRuntimeState
    {
        public readonly List<FormReplaySkillCard> copies = new List<FormReplaySkillCard>();

        public override void Reset()
        {
            copies.Clear();
        }
    }
}
