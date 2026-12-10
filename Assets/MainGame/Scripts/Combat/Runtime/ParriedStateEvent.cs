using UnityEngine;

namespace GARA.Combat
{
    // Raised for the attacker whose swing was parried (see
    // CombatSceneManager.Parry).
    public readonly struct ParriedStateEvent
    {
        public readonly GameObject sceneRoot;

        public ParriedStateEvent(GameObject sceneRoot)
        {
            this.sceneRoot = sceneRoot;
        }
    }
}
