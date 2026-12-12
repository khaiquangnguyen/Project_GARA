using UnityEngine;

namespace GARA.Combat
{
    // Broadcast when a thrown projectile (ProjectileThrow) lands on someone on
    // the thrower's own side. A foe's landing is a HitStateEvent instead.
    public readonly struct ThrowCaughtStateEvent
    {
        public readonly GameObject sceneRoot;

        public ThrowCaughtStateEvent(GameObject sceneRoot)
        {
            this.sceneRoot = sceneRoot;
        }
    }
}
