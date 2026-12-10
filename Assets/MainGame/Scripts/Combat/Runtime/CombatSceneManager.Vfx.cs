using System.Collections.Generic;
using Spine.Unity;
using UnityEngine;

namespace GARA.Combat
{
    // One-shot particle effects spawned in reaction to combat events: the
    // attacker's hit impact (CharacterDefinition.hitImpactVfx) on whoever a
    // hit lands on, and the heal effect on whoever gets healed.
    public partial class CombatSceneManager
    {
        [Header("VFX")]
        [Tooltip("Played on a character whenever a heal is applied to it, even at full HP.")]
        [SerializeField] private GameObject healVfx;

        [Tooltip("Scale healVfx plays at on every character, whatever its size (0.44 is the Dancer's). Its particle systems must use Hierarchy scaling.")]
        [Min(0.01f)]
        [SerializeField] private float healVfxScale = 0.44f;

        [Tooltip("How far healVfx's ground glow sits below its pivot at scale 1; each play is raised by this (scaled) so the glow sits at the character's feet.")]
        [SerializeField] private float healVfxGroundDepth = 0.8f;

        [Tooltip("How far from the body's centre a hit impact may land, as a fraction of the body's half-width/height.")]
        [Range(0f, 1f)]
        [SerializeField] private float hitImpactSpread = 0.4f;

        [Tooltip("Sorting layer every spawned effect's renderers are moved to, so it draws over the characters. Their sorting orders are kept.")]
        [SerializeField] private string vfxSortingLayer = "Character_FX";

        // Bodies measured in idle at battle start, relative to the root:
        // mid-animation mesh bounds can be far bigger (props, attachments).
        private readonly Dictionary<CombatParticipant, Bounds> _idleBodies = new();

        private void EnableVfx()
        {
            CombatParticipant.HitLanded += PlayHitImpact;
            CombatParticipant.HealApplied += PlayHeal;
            CombatParticipant.StatusApplied += PlayStatusApplied;
        }

        private void DisableVfx()
        {
            CombatParticipant.HitLanded -= PlayHitImpact;
            CombatParticipant.HealApplied -= PlayHeal;
            CombatParticipant.StatusApplied -= PlayStatusApplied;
        }

        private void PlayHitImpact(CombatParticipant target, CombatParticipant source)
        {
            var impacts = source.definition != null ? source.definition.hitImpactVfx : null;
            if (impacts == null || impacts.Length == 0 || target.SceneRoot == null || target.Allegiance == source.Allegiance)
            {
                return;
            }

            var prefab = impacts[Random.Range(0, impacts.Length)];
            if (prefab == null)
            {
                return;
            }

            var bounds = BodyBoundsOf(target);
            var offset = Vector2.Scale(Random.insideUnitCircle, (Vector2)bounds.extents * hitImpactSpread);
            var position = new Vector3(bounds.center.x + offset.x, bounds.center.y + offset.y, target.SceneTransform.position.z);
            SpawnVfx(prefab, position, null);
        }

        // Parented to the character so it follows if it moves.
        // Rises from the character's feet, at the same size on everyone.
        private void PlayHeal(CombatParticipant target)
        {
            if (healVfx == null || target.SceneRoot == null)
            {
                return;
            }

            var body = IdleBodyOf(target);
            var scale = healVfxScale;
            var feet = new Vector3(body.center.x, body.min.y + healVfxGroundDepth * scale, target.SceneTransform.position.z);
            var instance = SpawnVfx(healVfx, feet, target.SceneTransform);
            SetWorldScale(instance.transform, scale);
        }

        // Every participant is idle when the battle begins: build each mesh
        // now and keep its bounds, relative to the root.
        private void MeasureIdleBodies()
        {
            _idleBodies.Clear();
            foreach (var participant in _executors.Keys)
            {
                var animation = participant.SceneRoot != null ? participant.SceneRoot.GetComponentInChildren<SkeletonAnimation>() : null;
                if (animation == null
                    || !animation.TryGetComponent<SkeletonRenderer>(out var skeletonRenderer)
                    || !animation.TryGetComponent<MeshRenderer>(out var meshRenderer))
                {
                    continue;
                }

                animation.Update(0f);
                skeletonRenderer.LateUpdate();
                var bounds = meshRenderer.bounds;
                bounds.center -= participant.SceneTransform.position;
                _idleBodies[participant] = bounds;
            }
        }

        // World bounds of the idle body where the participant stands now;
        // the current pose for anyone not measured at start.
        private Bounds IdleBodyOf(CombatParticipant participant)
        {
            if (!_idleBodies.TryGetValue(participant, out var bounds))
            {
                return BodyBoundsOf(participant);
            }

            bounds.center += participant.SceneTransform.position;
            return bounds;
        }

        // Centred on target's body, parented so it follows if it moves.
        private void PlayTargetVfx(GameObject prefab, CombatParticipant target)
        {
            SpawnVfx(prefab, CentreOf(target), target.SceneTransform);
        }

        // A card's performVfx, looping behind its performer until
        // StopLoopingVfx: centred on the body, on its sorting layer one
        // order below, parented so it follows.
        private GameObject PlayBehindVfx(GameObject prefab, CombatParticipant performer)
        {
            if (performer.SceneRoot == null)
            {
                return null;
            }

            var centre = IdleBodyOf(performer).center;
            var instance = SpawnVfx(prefab, new Vector3(centre.x, centre.y, performer.SceneTransform.position.z), performer.SceneTransform, true);
            var skeleton = performer.SceneRoot.GetComponentInChildren<SkeletonRenderer>();
            var body = skeleton != null ? skeleton.GetComponent<MeshRenderer>() : null;
            if (body == null)
            {
                return instance;
            }

            foreach (var effectRenderer in instance.GetComponentsInChildren<Renderer>(true))
            {
                effectRenderer.sortingLayerID = body.sortingLayerID;
                effectRenderer.sortingOrder = body.sortingOrder - 1;
            }

            return instance;
        }

        // Stops a looping effect's emission; it's destroyed once its last
        // particles die out.
        private static void StopLoopingVfx(GameObject instance)
        {
            if (instance == null)
            {
                return;
            }

            var lifetime = 0f;
            foreach (var particles in instance.GetComponentsInChildren<ParticleSystem>(true))
            {
                particles.Stop(false, ParticleSystemStopBehavior.StopEmitting);
                lifetime = Mathf.Max(lifetime, particles.main.startLifetime.constantMax);
            }

            Destroy(instance, lifetime);
        }

        // Uniform world scale, undoing the parent's (e.g. a character root's).
        private static void SetWorldScale(Transform effect, float scale)
        {
            var parentScale = effect.parent != null ? Mathf.Abs(effect.parent.lossyScale.x) : 1f;
            effect.localScale = Vector3.one * (scale / Mathf.Max(parentScale, 0.0001f));
        }

        // Looping: every particle system loops and nothing is destroyed
        // here (see StopLoopingVfx); otherwise it plays once and goes.
        private GameObject SpawnVfx(GameObject prefab, Vector3 position, Transform parent, bool looping = false)
        {
            var instance = Instantiate(prefab, position, prefab.transform.rotation, parent);
            var lifetime = 0f;
            foreach (var particles in instance.GetComponentsInChildren<ParticleSystem>(true))
            {
                var main = particles.main;
                main.loop |= looping;
                lifetime = Mathf.Max(lifetime, main.startDelay.constantMax + main.duration + main.startLifetime.constantMax);
            }

            if (!string.IsNullOrEmpty(vfxSortingLayer))
            {
                foreach (var effectRenderer in instance.GetComponentsInChildren<Renderer>(true))
                {
                    effectRenderer.sortingLayerName = vfxSortingLayer;
                }
            }

            if (!looping)
            {
                Destroy(instance, lifetime > 0f ? lifetime : 2f);
            }

            return instance;
        }
    }
}
