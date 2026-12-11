using GARA.Audio;
using UnityEngine;

namespace GARA.Characters
{
    // A live card's perfect-finale clip: an attack spec plus optional
    // finale-only presentation, each its own field and played on its own —
    // e.g. a light effect over the stage, an announcement dropped onto each
    // target to land on its hit frame, a carrier taking the user's statuses
    // over to the targets.
    [CreateAssetMenu(menuName = "GARA/Characters/Finale Attack Animation Spec", fileName = "FinaleAttackAnimationSpec")]
    public class FinaleAttackAnimationSpec : AttackAnimationSpec
    {
        [Tooltip("Optional. Prefab (AttackHitFeedback at its root) spawned on the attacker and played once the finale is done, with the cheer — e.g. disco lights.")]
        [SerializeField]
        private GameObject lightEffect;

        [Tooltip("Optional. Prefab (PerfectAnnouncementDropEffect at its root) dropped onto each target on the perfect finale. Leave empty for a finale without a drop.")]
        [SerializeField]
        private GameObject perfectAnnouncementDrop;

        [Tooltip("Optional. Particle prefab played on each target the finale lands on, centred on its body and following it.")]
        [SerializeField]
        private GameObject targetEffect;

        [Tooltip("Optional. Prefab (StatusCarrier at its root) that gathers the statuses the finale hands over out of the user, grows, and drops them onto each target; the effects land when they do. Takes over from the projectile. E.g. Shared Feelings' rainbow / storm cloud.")]
        [SerializeField]
        private GameObject statusCarrier;

        [Tooltip("Crowd reaction played with the light effect once the finale is done, e.g. applause.")]
        [SerializeField]
        private SoundCue cheerSound = new SoundCue();

        public GameObject LightEffect => lightEffect;
        public GameObject PerfectAnnouncementDrop => perfectAnnouncementDrop;
        public GameObject TargetEffect => targetEffect;
        public GameObject StatusCarrier => statusCarrier;
        public SoundCue CheerSound => cheerSound;
    }
}
