using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GARA.Characters;
using Spine.Unity;
using UnityEngine;
using UnityEngine.Serialization;

namespace GARA.Combat
{
    // Mirror Practice. The moment its status lands, a pane of glass rises
    // behind the owner and a black-and-white figure of the owner (its
    // own prefab, in Spine's grayscale look) fades in inside it, moving
    // exactly as the owner does until the owner's next card starts. Once
    // that card has resolved, the figure jumps out of the glass and replays
    // the steps that card landed, in order and with the same timing, at the
    // same targets, with the same results: a step that missed or whiffed
    // isn't replayed, nor is a live card's finale, and no input runs. The owner owns the replayed effects, as if it had played
    // them again. Then the figure goes back to where it landed, and after a
    // beat shatters like the glass did.
    public partial class CombatSceneManager
    {
        private static readonly int GrayPhaseId = Shader.PropertyToID("_GrayPhase");

        [Header("Mirror Practice")]
        [Tooltip("The mirror's shader (GARA/Mirror Pane).")]
        [SerializeField] private Shader mirrorShader;

        [Tooltip("The figure's look (Spine/Special/Skeleton Grayscale): black and white, no outline.")]
        [FormerlySerializedAs("shadowLookShader")]
        [SerializeField] private Shader mirrorFigureLookShader;

        [Tooltip("Where the glass and its figure stand from their owner: negative x is behind the owner, toward its side's edge of the screen (mirrored for the enemy side).")]
        [SerializeField] private Vector3 mirrorOffset = new(-1.4f, 0f, 0f);

        [Tooltip("World units of mirror past the owner's body on each side (x) and above and below it (y).")]
        [SerializeField] private Vector2 mirrorPadding = new(0.25f, 0.5f);

        [Tooltip("Sorting order the figure takes inside the mirror; the pane draws just below it, the glass just above.")]
        [SerializeField] private int mirrorFigureOrder = -5;

        [Tooltip("Seconds the figure takes to fade in once the mirror stands.")]
        [Min(0f)]
        [FormerlySerializedAs("shadowFadeIn")]
        [SerializeField] private float mirrorFigureFadeIn = 0.5f;

        [Tooltip("Seconds between the card's last move and the figure jumping out of the glass to replay it.")]
        [Min(0f)]
        [FormerlySerializedAs("shadowReplayDelay")]
        [SerializeField] private float mirrorReplayDelay = 1f;

        [Tooltip("Seconds the jump out of the mirror takes.")]
        [Min(0.05f)]
        [FormerlySerializedAs("shadowJumpDuration")]
        [SerializeField] private float mirrorFigureJumpDuration = 0.45f;

        [Tooltip("How high the jump out of the mirror arcs.")]
        [FormerlySerializedAs("shadowJumpHeight")]
        [SerializeField] private float mirrorFigureJumpHeight = 1.2f;

        [Tooltip("How far in front of the mirror (toward the stage centre) the figure lands.")]
        [FormerlySerializedAs("shadowLandingDistance")]
        [SerializeField] private float mirrorFigureLandingDistance = 1.2f;

        [Tooltip("Seconds the figure stands after landing out of the broken mirror before its first move.")]
        [Min(0f)]
        [SerializeField] private float mirrorFigureLandDelay = 0.5f;

        [Tooltip("Seconds the figure stands back at its spot, once its replay is done, before it shatters like the mirror.")]
        [Min(0f)]
        [SerializeField] private float mirrorFigureVanishDelay = 0.5f;

        [Tooltip("Seconds the figure stands turned to glass before that glass shatters.")]
        [Min(0f)]
        [SerializeField] private float mirrorFigureGlassHold = 0.3f;

        [Tooltip("How close (world units) a character must stand to where a replayed move's original target stood to take that move instead.")]
        [FormerlySerializedAs("shadowTargetRadius")]
        [SerializeField] private float mirrorReplayTargetRadius = 0.75f;

        // True while the card being played gets a mirror replay (the actor
        // had a doublesNextCard status). Set as each card starts.
        private bool _mirrorReplay;

        // One landed step of the card, as the mirror replays it.
        private readonly struct MirrorStep
        {
            public readonly SkillStep step;
            public readonly IReadOnlyList<ICombatTarget> targets;
            public readonly ActionPositionMode positionMode;

            // Where the user stood when the move landed, for a move it made
            // in front of a foe; the figure dashes to the same spot.
            public readonly Vector3? spot;

            // Where each of its targets stood when it landed; the replay
            // hits whoever stands there then. Null: the targets themselves.
            public readonly Vector3[] targetSpots;

            // Time.time the user's swing began; the replay keeps the same
            // spacing between swings.
            public readonly float swingTime;

            public MirrorStep(SkillStep step, IReadOnlyList<ICombatTarget> targets, ActionPositionMode positionMode, Vector3? spot = null, float swingTime = 0f)
            {
                this.step = step;
                this.targets = targets;
                this.positionMode = positionMode;
                this.spot = spot;
                this.swingTime = swingTime;
                targetSpots = spot.HasValue
                    ? targets.OfType<CombatParticipant>().Where(target => target.SceneTransform != null).Select(CombatSpacing.SlotPositionOf).ToArray()
                    : null;
            }
        }

        private sealed class MirrorFigure
        {
            public GameObject root;
            public AttackExecutor executor;
            public CombatParticipant participant;
            public SkeletonRenderer skeleton;
            public MirrorScreenEffect mirror;
            public PoseFollower follower;
            public readonly List<Material> looks = new();
            public bool replaying;
        }

        private readonly Dictionary<CombatParticipant, MirrorFigure> _mirrorFigures = new();

        // Raises a mirror for everyone holding Mirror Practice's status, and
        // takes down those no longer needed (owner down, or status gone and
        // not about to replay).
        private void SyncMirrorFigures()
        {
            if (_battle == null)
            {
                return;
            }

            foreach (var participant in _battle.AllParticipants)
            {
                if (!participant.IsDefeated && participant.HasDoublesNextCard)
                {
                    EnsureMirrorFigure(participant);
                }
            }

            foreach (var owner in _mirrorFigures.Keys.ToList())
            {
                var figure = _mirrorFigures[owner];
                var waitingToReplay = _mirrorReplay && owner == _actor;
                if (figure.root == null || owner.IsDefeated || (!figure.replaying && !waitingToReplay && !owner.HasDoublesNextCard))
                {
                    RemoveMirrorFigure(owner);
                }
            }
        }

        private MirrorFigure EnsureMirrorFigure(CombatParticipant owner)
        {
            if (_mirrorFigures.TryGetValue(owner, out var existing) && existing.root != null)
            {
                return existing;
            }

            if (owner.definition == null || owner.SceneTransform == null)
            {
                return null;
            }

            var instance = Instantiate(owner.definition.gameObject, combatCharactersParent);
            if (!instance.TryGetComponent<AttackExecutor>(out var executor))
            {
                Debug.LogWarning($"[{nameof(CombatSceneManager)}] {owner.definition.name} has no {nameof(AttackExecutor)} — no figure.", owner.definition);
                Destroy(instance);
                return null;
            }

            var ownerTransform = owner.SceneTransform;
            var ownerSkeleton = owner.SceneRoot != null ? owner.SceneRoot.GetComponentInChildren<SkeletonRenderer>() : null;
            var ownerRenderer = ownerSkeleton != null ? ownerSkeleton.GetComponent<MeshRenderer>() : null;
            var offset = MirrorOffsetFor(owner);

            // The figure stands where its owner stands (nudged by
            // mirrorOffset), so it sits inside the glass at the same height.
            instance.transform.SetPositionAndRotation(ownerTransform.position + offset, ownerTransform.rotation);

            var figure = new MirrorFigure { root = instance, executor = executor };
            figure.participant = CombatParticipant.CreateStandIn(owner.definition, owner.Allegiance);
            figure.participant.BindToSceneInstance(instance);
            executor.Initialize(figure.participant, _battle.QueryFor(owner));
            figure.skeleton = instance.GetComponentInChildren<SkeletonRenderer>();
            if (figure.skeleton != null)
            {
                figure.skeleton.Initialize(false);
            }

            // Sized from the figure's idle pose, as drawn, not whatever pose
            // its owner is caught in mid-card.
            var figureAnimation = figure.skeleton != null ? figure.skeleton.GetComponent<SkeletonAnimation>() : null;
            var body = IdleBounds(executor, figureAnimation, figure.skeleton, out var measured) && measured.size.y > 0.01f ? measured
                : ownerRenderer != null ? ownerRenderer.bounds
                : new Bounds(instance.transform.position + Vector3.up, new Vector3(1f, 2f, 0f));
            ApplyMirrorFigureLook(figure);
            SetMirrorFigureAlpha(figure, 0f);

            var ownerAnimation = ownerSkeleton != null ? ownerSkeleton.GetComponent<SkeletonAnimation>() : null;
            if (ownerAnimation != null && figureAnimation != null)
            {
                figure.follower = instance.AddComponent<PoseFollower>();
                figure.follower.Follow(ownerAnimation, figureAnimation);
            }

            var layer = ownerRenderer != null ? ownerRenderer.sortingLayerID : 0;
            figure.mirror = OpenMirrorAround(body, ownerTransform.position.z, layer, mirrorFigureOrder);
            if (figure.mirror == null)
            {
                Debug.LogWarning($"[{nameof(CombatSceneManager)}] No mirror shader — the figure waits without a mirror.", this);
            }

            SetSortingOrder(figure.participant, mirrorFigureOrder);
            _mirrorFigures[owner] = figure;
            StartCoroutine(FadeMirrorFigure(figure, 0f, 1f, mirrorFigureFadeIn, figure.mirror != null ? figure.mirror.OpenDuration : 0f));
            return figure;
        }

        // The figure stops copying its owner (the owner's next card is
        // starting) and stands idle in the glass until its replay.
        private void StopMirrorFigureFollowing(CombatParticipant owner)
        {
            if (!_mirrorFigures.TryGetValue(owner, out var figure) || figure.root == null)
            {
                return;
            }

            if (figure.follower != null)
            {
                figure.follower.Stop();
            }

            figure.executor.ReturnToIdle();
        }

        // World bounds of the figure as drawn in its idle pose: puts it in
        // idle, poses it at the clip's start and builds its mesh now.
        private static bool IdleBounds(AttackExecutor executor, SkeletonAnimation animation, SkeletonRenderer skeletonRenderer, out Bounds bounds)
        {
            bounds = default;
            var meshRenderer = skeletonRenderer != null ? skeletonRenderer.GetComponent<MeshRenderer>() : null;
            if (animation == null || meshRenderer == null)
            {
                return false;
            }

            executor.ReturnToIdle();
            animation.Update(0f);
            skeletonRenderer.LateUpdate();
            bounds = meshRenderer.bounds;
            return true;
        }

        private Vector3 MirrorOffsetFor(CombatParticipant owner)
        {
            var offset = mirrorOffset;
            if (owner.faction != FactionTag.Player)
            {
                offset.x = -offset.x;
            }

            return offset;
        }

        private void RemoveMirrorFigure(CombatParticipant owner)
        {
            if (!_mirrorFigures.TryGetValue(owner, out var figure))
            {
                return;
            }

            _mirrorFigures.Remove(owner);
            if (figure.mirror != null)
            {
                figure.mirror.Close();
            }

            if (figure.root != null)
            {
                Destroy(figure.root);
            }

            foreach (var look in figure.looks)
            {
                Destroy(look);
            }
        }

        private IEnumerator PlayMirrorReplay(SkillCardDefinition card, CombatParticipant actor, IReadOnlyList<MirrorStep> steps)
        {
            var mirrorFigure = EnsureMirrorFigure(actor);
            if (mirrorFigure == null)
            {
                yield break;
            }

            actor.ResetRollingDamage();
            mirrorFigure.replaying = true;
            var instance = mirrorFigure.root;
            var executor = mirrorFigure.executor;
            var battleQuery = _battle.QueryFor(actor);
            var state = mirrorFigure.participant.SkillCardStateOf(card is FormReplaySkillCard replay ? replay.SourceCard : card);

            if (mirrorReplayDelay > 0f)
            {
                yield return new WaitForSeconds(mirrorReplayDelay);
            }

            yield return JumpOutOfMirror(mirrorFigure, actor);
            if (mirrorFigureLandDelay > 0f)
            {
                yield return new WaitForSeconds(mirrorFigureLandDelay);
            }

            // Swings start on the user's own clock: each one as long after
            // the first as it was in the original.
            var firstSwing = steps.Count > 0 ? steps[0].swingTime : 0f;
            var replayStart = Time.time;
            executor.ActionFinished += executor.ReturnToIdle;

            foreach (var mirrorStep in steps)
            {
                if (instance == null)
                {
                    break;
                }

                // Every move is played where the user played it, even if
                // its target has gone down or moved: it lands on whoever
                // stands at that target's spot by then, friend or foe.
                var allTargets = mirrorStep.targets.Where(target => target != null).ToList();
                var targets = new List<ICombatTarget>();

                // A move made in front of a foe: dash to where the user made
                // it once the swing before it is done, then swing there. The
                // figure always dashes, even for a card that teleports.
                var positionMode = mirrorStep.positionMode;
                if (mirrorStep.spot.HasValue && positionMode == ActionPositionMode.MoveInFrontOfEnemy)
                {
                    yield return new WaitUntil(() => instance == null || !executor.IsBusy);
                    if (instance == null)
                    {
                        break;
                    }

                    executor.DashTo(mirrorStep.spot.Value);
                    yield return new WaitUntil(() => instance == null || !executor.IsBusy);
                    if (instance == null)
                    {
                        break;
                    }

                    positionMode = ActionPositionMode.None;
                }

                var swingAt = replayStart + (mirrorStep.swingTime - firstSwing);
                yield return new WaitUntil(() => instance == null || Time.time >= swingAt);
                if (instance == null)
                {
                    break;
                }

                executor.PlayAction(state, allTargets, positionMode, spec: mirrorStep.step.animation, onImpact: () =>
                {
                    targets = MirrorStepTargets(mirrorStep);
                    if (targets.Count == 0)
                    {
                        return;
                    }

                    var move = mirrorStep.step.animation != null ? mirrorStep.step.animation : card.animationSpec;
                    executor.PlayHitFeedback(move != null ? move.HitFeedback : null);
                    var landingTargets = targets;
                    ApplyOnStage(AffectedBy(mirrorStep.step, actor, landingTargets), () =>
                    {
                        CombatParticipant.DamageSource = actor;
                        try
                        {
                            foreach (var effect in mirrorStep.step.effects ?? System.Array.Empty<ISkillEffect>())
                            {
                                effect?.ApplyEffect(new SkillEffectContext(battleQuery, actor, landingTargets, mirrorStep.step.performance));
                            }
                        }
                        finally
                        {
                            CombatParticipant.DamageSource = null;
                        }
                    });
                });
            }

            if (instance != null)
            {
                yield return new WaitUntil(() => instance == null || !executor.IsBusy);
                executor.ActionFinished -= executor.ReturnToIdle;

                // Back to where it landed out of the mirror the way the user
                // goes back to its spot, a beat there, then it shatters.
                if (instance != null)
                {
                    executor.ReturnToStandardPosition();
                    yield return new WaitUntil(() => instance == null || !executor.IsBusy);
                }

                if (instance != null && mirrorFigureVanishDelay > 0f)
                {
                    yield return new WaitForSeconds(mirrorFigureVanishDelay);
                }

                if (instance != null)
                {
                    yield return ShatterMirrorFigure(mirrorFigure);
                }
            }

            RemoveMirrorFigure(actor);
        }

        // The figure breaks like its mirror did: it turns to glass in its
        // own shape, holds a beat, then that glass shatters from its middle.
        private IEnumerator ShatterMirrorFigure(MirrorFigure figure)
        {
            var figureRenderer = figure.skeleton != null ? figure.skeleton.GetComponent<MeshRenderer>() : null;
            var shader = MirrorPaneShader;
            if (figureRenderer == null || shader == null)
            {
                yield break;
            }

            var glass = MirrorScreenEffect.OpenFigure(shader, combatCharactersParent, figureRenderer, 0.1f, figureRenderer.sortingOrder + 1);
            SetMirrorFigureAlpha(figure, 0f);
            if (mirrorFigureGlassHold > 0f)
            {
                yield return new WaitForSeconds(mirrorFigureGlassHold);
            }

            if (glass != null)
            {
                glass.Shatter(glass.Centre);
            }
        }

        private Shader MirrorPaneShader => mirrorShader != null ? mirrorShader : Shader.Find("GARA/Mirror Pane");

        // A mirror pane standing around body (mirrorPadding past it); null
        // without a mirror shader.
        private MirrorScreenEffect OpenMirrorAround(Bounds body, float z, int sortingLayerId, int figureOrder)
        {
            var shader = MirrorPaneShader;
            if (shader == null)
            {
                return null;
            }

            var foot = new Vector3(body.center.x, body.min.y - mirrorPadding.y * 0.25f, z);
            var size = new Vector2(body.size.x + mirrorPadding.x * 2f, body.size.y + mirrorPadding.y * 1.25f);
            return MirrorScreenEffect.Open(shader, combatCharactersParent, foot, size, sortingLayerId, figureOrder);
        }

        // Whoever, still standing, is nearest each spot the step's targets
        // stood on (within mirrorReplayTargetRadius); without spots, its own
        // targets still standing.
        private List<ICombatTarget> MirrorStepTargets(MirrorStep mirrorStep)
        {
            if (mirrorStep.targetSpots == null)
            {
                return mirrorStep.targets.Where(target => target != null && !target.IsDefeated).ToList();
            }

            var found = new List<ICombatTarget>();
            foreach (var spot in mirrorStep.targetSpots)
            {
                CombatParticipant nearest = null;
                var best = mirrorReplayTargetRadius;
                foreach (var participant in _battle.AllParticipants)
                {
                    if (participant.IsDefeated || participant.SceneTransform == null)
                    {
                        continue;
                    }

                    var offset = CombatSpacing.SlotPositionOf(participant) - spot;
                    var distance = new Vector2(offset.x, offset.y).magnitude;
                    if (distance <= best)
                    {
                        best = distance;
                        nearest = participant;
                    }
                }

                if (nearest != null && !found.Contains(nearest))
                {
                    found.Add(nearest);
                }
            }

            return found;
        }

        // The glass shatters, and the figure leaps
        // out in an arc to land in front of the mirror, which is then its
        // home spot for the replay.
        private IEnumerator JumpOutOfMirror(MirrorFigure figure, CombatParticipant owner)
        {
            if (figure.root == null)
            {
                yield break;
            }

            // The figure breaks out: the glass shatters from its middle.
            if (figure.mirror != null)
            {
                var figureRenderer = figure.skeleton != null ? figure.skeleton.GetComponent<MeshRenderer>() : null;
                figure.mirror.Shatter(figureRenderer != null ? figureRenderer.bounds.center : figure.mirror.Centre);
            }

            if (figure.follower != null)
            {
                figure.follower.Stop();
            }

            SetMirrorFigureAlpha(figure, 1f);
            SetSortingOrder(figure.participant, ActingSortingOrder + 1);

            var from = figure.root.transform.position;
            var towardStage = owner.faction == FactionTag.Player ? 1f : -1f;
            var to = new Vector3(from.x + towardStage * mirrorFigureLandingDistance, owner.SceneTransform.position.y, from.z);
            for (var t = 0f; t < mirrorFigureJumpDuration && figure.root != null; t += Time.deltaTime)
            {
                var k = t / mirrorFigureJumpDuration;
                var position = Vector3.Lerp(from, to, k);
                position.y += 4f * mirrorFigureJumpHeight * k * (1f - k);
                figure.root.transform.position = position;
                yield return null;
            }

            if (figure.root == null)
            {
                yield break;
            }

            figure.root.transform.position = to;
            figure.executor.SetStandardPosition(to);
        }

        // Swaps the figure's atlas materials for Spine's grayscale look (no
        // outline pass). Without the shader, a dark tint.
        private void ApplyMirrorFigureLook(MirrorFigure figure)
        {
            var shader = mirrorFigureLookShader != null ? mirrorFigureLookShader : Shader.Find("Spine/Special/Skeleton Grayscale");
            var dataAsset = figure.skeleton != null ? figure.skeleton.SkeletonDataAsset : null;
            if (shader == null || dataAsset == null)
            {
                if (figure.skeleton != null && figure.skeleton.Skeleton != null)
                {
                    figure.skeleton.Skeleton.SetColor(new Color(0.15f, 0.15f, 0.15f, 1f));
                }

                return;
            }

            foreach (var atlasAsset in dataAsset.atlasAssets)
            {
                if (atlasAsset == null)
                {
                    continue;
                }

                foreach (var original in atlasAsset.Materials)
                {
                    if (original == null || figure.skeleton.CustomMaterialOverride.ContainsKey(original))
                    {
                        continue;
                    }

                    var look = new Material(shader) { name = original.name + " (Mirror Figure)" };
                    look.CopyPropertiesFromMaterial(original);
                    look.shaderKeywords = original.shaderKeywords;
                    look.SetFloat(GrayPhaseId, 1f);
                    figure.looks.Add(look);
                    figure.skeleton.CustomMaterialOverride[original] = look;
                }
            }
        }

        private static void SetMirrorFigureAlpha(MirrorFigure figure, float alpha)
        {
            var skeleton = figure.skeleton != null ? figure.skeleton.Skeleton : null;
            if (skeleton == null)
            {
                return;
            }

            var color = skeleton.GetColor();
            skeleton.SetColor(new Color(color.r, color.g, color.b, alpha));
        }

        private IEnumerator FadeMirrorFigure(MirrorFigure figure, float from, float to, float seconds, float delay)
        {
            if (delay > 0f)
            {
                yield return new WaitForSeconds(delay);
            }

            for (var t = 0f; t < seconds && figure.root != null; t += Time.deltaTime)
            {
                SetMirrorFigureAlpha(figure, Mathf.Lerp(from, to, t / seconds));
                yield return null;
            }

            if (figure.root != null)
            {
                SetMirrorFigureAlpha(figure, to);
            }
        }
    }
}
