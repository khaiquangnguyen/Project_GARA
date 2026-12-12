using UnityEngine;

namespace GARA.Combat
{
    // Broadcast via MoreMountains.Tools' MMEventManager whenever a
    // participant actually takes damage (see CombatParticipant.ApplyDamage).
    // Says nothing about what should happen as a result — that's entirely
    // up to whatever's listening (see OnHitEffect). Carries only
    // GameObjects (participants' SceneRoots), not CombatParticipants, so
    // listeners in the plain (non-GARA.Combat) assembly don't need to know
    // about GARA.Combat's runtime types beyond "which GameObject is this
    // about" — mirrors TargetedStateEvent.
    public readonly struct HitStateEvent
    {
        public readonly GameObject sceneRoot;
        public readonly int damage;

        // Null when no attacker is behind it (e.g. a status's tick damage).
        public readonly GameObject sourceRoot;

        public HitStateEvent(GameObject sceneRoot, int damage, GameObject sourceRoot)
        {
            this.sceneRoot = sceneRoot;
            this.damage = damage;
            this.sourceRoot = sourceRoot;
        }
    }
}
