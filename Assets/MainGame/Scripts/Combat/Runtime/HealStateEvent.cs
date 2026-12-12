using UnityEngine;

namespace GARA.Combat
{
    // Broadcast whenever healing actually restores a participant's HP.
    // Mirrors HitStateEvent.
    public readonly struct HealStateEvent
    {
        public readonly GameObject sceneRoot;
        public readonly int amount;

        public HealStateEvent(GameObject sceneRoot, int amount)
        {
            this.sceneRoot = sceneRoot;
            this.amount = amount;
        }
    }
}
