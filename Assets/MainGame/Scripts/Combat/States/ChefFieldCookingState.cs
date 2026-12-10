using System.Collections;
using System.Collections.Generic;
using GARA.Characters;
using Spine;
using Spine.Unity;
using UnityEngine;

namespace GARA.Combat
{
    // Field Cooking, before the input set shows — the Chef teleports
    // to the foe to cut it (landing the card's staging effects) and back:
    //   1. The Chef holds its start pose (a wait clip, stove pot out; else
    //      potPose) for waitBeforeTeleport.
    //   2. It vanishes from the pot (flash white while fading out).
    //   3. A copy of it appears behind the foe (frozen on ghostClip's first
    //      frame, white fading back to colour), then plays ghostClip with
    //      its pot hidden. handoffTime in, the ingredients it's chopping
    //      leave it and curve into the Chef's own pot.
    //   4. The copy vanishes the same way, and the Chef appears back at the
    //      pot the way the copy appeared.
    // The input set shows once the Chef is back and the ingredients landed.
    public class ChefFieldCookingState : SkillCardState
    {
        [Header("Cooking the foe")]
        [Tooltip("Fallback clip the Chef loops at the pot, before and after the cut, if the card struck no start pose (see Chef's Skill Start Poses); must show the stove pot.")]
        [SerializeField]
        private string potPose = "wait-2";

        [Tooltip("Seconds the Chef waits at the pot before teleporting.")]
        [SerializeField, Min(0f)]
        private float waitBeforeTeleport = 0.2f;

        [Tooltip("Seconds to appear: frozen on the first frame, white fading back to colour.")]
        [SerializeField, Min(0f)]
        private float appearTime = 0.2f;

        [Tooltip("Seconds to vanish: flashing white while fading out.")]
        [SerializeField, Min(0f)]
        private float disappearTime = 0.2f;

        [Tooltip("The Chef's slots that stay at the pot while it's away: never faded or flashed.")]
        [SerializeField]
        private string[] potStaysSlots = { "pot", "pot_food", "pot_fire_1", "pot_smoke_1" };

        [Tooltip("Spine/Skeleton Fill, for the white flash.")]
        [SerializeField]
        private Shader flashShader;

        [Tooltip("Clip the copy of the Chef plays behind the foe.")]
        [SerializeField]
        private string ghostClip = "cooking-5";

        [Tooltip("The Chef's pot the ingredients fly into.")]
        [SerializeField]
        private string potSlot = "pot";

        [Tooltip("Slots hidden on the copy (its pot).")]
        [SerializeField]
        private string[] ghostHiddenSlots = { "pot", "pot2", "pot_food", "pot_fire_1", "pot_smoke_1" };

        [Tooltip("Slots, by name prefix, that fly to the pot.")]
        [SerializeField]
        private string[] ingredientPrefixes = { "carrot", "cucumber", "daikon", "bokchoy" };

        [Tooltip("Seconds into ghostClip when the ingredients leave it.")]
        [SerializeField, Min(0f)]
        private float handoffTime = 0.4f;

        [Tooltip("Seconds each ingredient takes to reach the pot.")]
        [SerializeField, Min(0.05f)]
        private float flightTime = 0.5f;

        [Tooltip("Extra delay per ingredient, so they don't all leave at once.")]
        [SerializeField, Min(0f)]
        private float stagger = 0.03f;

        [Tooltip("How high each curve rises, as a share of the distance to the pot.")]
        [SerializeField, Min(0f)]
        private float arcHeight = 0.6f;

        [Tooltip("How far each curve swings sideways at random, as a share of the distance to the pot.")]
        [SerializeField, Min(0f)]
        private float curveSpread = 0.35f;

        private GameObject _ghost;
        private readonly List<GameObject> _pieces = new List<GameObject>();
        private Flash _chefFlash;

        // Turns a skeleton white (fill shader over its own material) and
        // fades it, putting both back on Release. Slots in keep are left as
        // they are: drawn with a plain copy of the material (so the fill
        // misses them) and not faded — the rest fade slot by slot instead.
        private sealed class Flash
        {
            private static readonly int FillPhase = Shader.PropertyToID("_FillPhase");
            private static readonly int FillColor = Shader.PropertyToID("_FillColor");

            private readonly SkeletonAnimation _animation;
            private readonly SkeletonRenderer _renderer;
            private readonly Material _original;
            private readonly Material _fill;
            private readonly Color _color;

            private readonly HashSet<Slot> _keep;
            private readonly Material _plain;
            // Each faded slot's colour as the animation left it this frame.
            private readonly Dictionary<Slot, Color> _unfaded = new Dictionary<Slot, Color>();
            private float _alpha = 1f;

            public Flash(SkeletonAnimation animation, Shader shader, IEnumerable<string> keep = null)
            {
                _animation = animation;
                _renderer = animation.GetComponent<SkeletonRenderer>();
                _original = animation.GetComponent<MeshRenderer>().sharedMaterial;
                _color = animation.Skeleton.GetColor();
                if (shader != null && _renderer != null && _original != null)
                {
                    _fill = new Material(_original) { shader = shader, name = $"{_original.name} (flash)" };
                    _fill.SetColor(FillColor, Color.white);
                    _renderer.CustomMaterialOverride[_original] = _fill;
                }

                if (keep == null || _renderer == null || _original == null)
                {
                    return;
                }

                _keep = new HashSet<Slot>();
                _plain = new Material(_original) { name = $"{_original.name} (kept)" };
                foreach (var slotName in keep)
                {
                    var slot = animation.Skeleton.FindSlot(slotName);
                    if (slot != null)
                    {
                        _keep.Add(slot);
                        _renderer.CustomSlotMaterials[slot] = _plain;
                    }
                }

                // Un-keyed slots keep last frame's colour, so the fade is
                // undone before each apply and redone after, never compounded.
                _animation.BeforeApply += Unfade;
                _animation.UpdateLocal += Fade;
            }

            // white: 0 own colours, 1 solid white. alpha: 0 gone, 1 shown.
            public void Set(float white, float alpha)
            {
                if (_fill != null)
                {
                    _fill.SetFloat(FillPhase, white);
                }

                if (_keep != null)
                {
                    _alpha = alpha;
                }
                else if (_animation != null && _animation.Skeleton != null)
                {
                    _animation.Skeleton.SetColor(new Color(_color.r, _color.g, _color.b, _color.a * alpha));
                }
            }

            private void Unfade(ISkeletonAnimation _)
            {
                foreach (var pair in _unfaded)
                {
                    pair.Key.Pose.SetColor(pair.Value);
                }

                _unfaded.Clear();
            }

            private void Fade(ISkeletonRenderer _)
            {
                if (_alpha >= 1f || _animation == null || _animation.Skeleton == null)
                {
                    return;
                }

                foreach (var slot in _animation.Skeleton.Slots)
                {
                    if (_keep.Contains(slot))
                    {
                        continue;
                    }

                    var color = slot.Pose.GetColor();
                    _unfaded[slot] = color;
                    color.a *= _alpha;
                    slot.Pose.SetColor(color);
                }
            }

            public void Release()
            {
                if (_keep != null && _animation != null)
                {
                    _animation.BeforeApply -= Unfade;
                    _animation.UpdateLocal -= Fade;
                    Unfade(null);
                    if (_renderer != null)
                    {
                        foreach (var slot in _keep)
                        {
                            _renderer.CustomSlotMaterials.Remove(slot);
                        }
                    }

                    Destroy(_plain);
                }

                if (_renderer != null && _original != null)
                {
                    _renderer.CustomMaterialOverride.Remove(_original);
                }

                if (_fill != null)
                {
                    Destroy(_fill);
                }

                if (_animation != null && _animation.Skeleton != null)
                {
                    _animation.Skeleton.SetColor(_color);
                }
            }
        }

        public override IEnumerator BeforeLiveSession(AttackExecutor executor, IReadOnlyList<ICombatTarget> targets, System.Action<ICombatTarget> strike)
        {
            var chef = executor.Participant;
            var foe = FirstLivingFoe(chef, targets);
            var chefAnimation = chef.SceneRoot.GetComponentInChildren<SkeletonAnimation>();
            var foeRenderer = foe != null ? RendererOf(foe) : null;
            if (foe == null || chefAnimation == null || foeRenderer == null
                || chefAnimation.Skeleton.Data.FindAnimation(ghostClip) == null)
            {
                return null;
            }

            if (flashShader == null)
            {
                Debug.LogWarning($"[{nameof(ChefFieldCookingState)}] {name}: no flash shader — teleports fade without the white flash.", this);
            }

            // Keep the start pose the card struck (Chef.skillStartPoses);
            // potPose only if it struck none.
            var pose = executor.HeldClip;
            if (string.IsNullOrEmpty(pose))
            {
                pose = potPose;
                executor.PlayHeldLoop(pose);
            }

            return Cook(executor, chefAnimation, foe, foeRenderer, pose, strike);
        }

        public override void AfterLiveSkillCard()
        {
            foreach (var piece in _pieces)
            {
                DestroyPiece(piece);
            }

            _pieces.Clear();
            if (_ghost != null)
            {
                Destroy(_ghost);
                _ghost = null;
            }

            // Never leave the Chef invisible or white.
            if (_chefFlash != null)
            {
                _chefFlash.Release();
                _chefFlash = null;
            }
        }

        private IEnumerator Cook(AttackExecutor executor, SkeletonAnimation chefAnimation, CombatParticipant foe, MeshRenderer foeRenderer, string pose, System.Action<ICombatTarget> strike)
        {
            AfterLiveSkillCard(); // a previous play not cleaned up
            // Read before any flash swaps the renderer's material.
            var chefRenderer = chefAnimation.GetComponent<MeshRenderer>();
            var ingredientMaterial = chefRenderer.sharedMaterial;
            if (waitBeforeTeleport > 0f)
            {
                yield return new WaitForSeconds(waitBeforeTeleport);
            }

            // Out: the Chef vanishes from the pot. Its loop keeps running
            // unseen, so the pot is still there for the ingredients to aim at.
            _chefFlash = new Flash(chefAnimation, flashShader, potStaysSlots);
            yield return Vanish(_chefFlash, disappearTime);
            if (_chefFlash == null)
            {
                yield break; // cleaned up mid-way
            }

            // In: the copy appears at the foe, frozen on its first frame.
            var ghostAnimation = SpawnGhost(chefAnimation, foe, foeRenderer);
            // Cloned mid-flash: start from the real material, not the Chef's fill.
            ghostAnimation.GetComponent<MeshRenderer>().sharedMaterial = ingredientMaterial;
            var ghostFlash = new Flash(ghostAnimation, flashShader);
            var hidden = new List<Slot>();
            foreach (var slotName in ghostHiddenSlots)
            {
                var slot = ghostAnimation.Skeleton.FindSlot(slotName);
                if (slot != null)
                {
                    hidden.Add(slot);
                }
            }

            ghostAnimation.UpdateLocal += _ =>
            {
                foreach (var slot in hidden)
                {
                    slot.Pose.Attachment = null;
                }
            };

            var entry = ghostAnimation.AnimationState.SetAnimation(0, ghostClip, false);
            entry.TimeScale = 0f;
            ghostAnimation.Update(0f);
            yield return Appear(ghostFlash, appearTime);
            if (_ghost == null)
            {
                ghostFlash.Release();
                yield break;
            }

            // Then it cuts.
            entry.TimeScale = 1f;
            yield return new WaitUntil(() => _ghost == null || entry.TrackTime >= handoffTime);
            if (_ghost == null)
            {
                ghostFlash.Release();
                yield break;
            }

            // The cut lands: the card's staging effects (its damage) hit
            // the foe now, not after input.
            strike?.Invoke(foe);
            var flying = 0;
            var index = 0;
            foreach (var slot in ghostAnimation.Skeleton.Slots)
            {
                if (!IsIngredient(slot.Data.Name) || !(slot.AppliedPose.Attachment is MeshAttachment mesh))
                {
                    continue;
                }

                var piece = CutOut(ghostAnimation, slot, mesh, chefRenderer, ingredientMaterial);
                hidden.Add(slot);
                slot.Pose.Attachment = null; // gone from the copy this frame too
                _pieces.Add(piece);
                flying++;
                StartCoroutine(FlyToPot(piece, chefAnimation, index++ * stagger, () => flying--));
            }

            // Back: the copy vanishes once it's done cutting, and the Chef
            // appears at the pot the way the copy appeared.
            yield return new WaitUntil(() => _ghost == null || entry.IsComplete);
            if (_ghost != null)
            {
                yield return Vanish(ghostFlash, disappearTime);
            }

            ghostFlash.Release();
            if (_ghost != null)
            {
                Destroy(_ghost);
                _ghost = null;
            }

            if (_chefFlash == null)
            {
                yield break;
            }

            executor.PlayHeldLoop(pose);
            var chefEntry = chefAnimation.AnimationState.GetTrack(0);
            if (chefEntry != null)
            {
                chefEntry.TimeScale = 0f;
            }

            chefAnimation.Update(0f);
            yield return Appear(_chefFlash, appearTime);
            if (chefEntry != null)
            {
                chefEntry.TimeScale = 1f;
            }

            yield return new WaitUntil(() => flying <= 0);
            AfterLiveSkillCard();
        }

        // Solid white, fading back to its own colours.
        private static IEnumerator Appear(Flash flash, float seconds)
        {
            for (var t = 0f; t < seconds; t += Time.deltaTime)
            {
                flash.Set(1f - t / seconds, 1f);
                yield return null;
            }

            flash.Set(0f, 1f);
        }

        // Flashing white while fading out.
        private static IEnumerator Vanish(Flash flash, float seconds)
        {
            for (var t = 0f; t < seconds; t += Time.deltaTime)
            {
                var u = t / seconds;
                flash.Set(u, 1f - u);
                yield return null;
            }

            flash.Set(1f, 0f);
        }

        // A copy of the Chef's visual standing at the foe, drawn just behind it.
        private SkeletonAnimation SpawnGhost(SkeletonAnimation chefAnimation, CombatParticipant foe, MeshRenderer foeRenderer)
        {
            var source = chefAnimation.gameObject;
            _ghost = Instantiate(source, foe.SceneTransform.position, source.transform.rotation);
            _ghost.name = $"{source.name} (cooking {foe.SceneRoot.name})";
            _ghost.transform.localScale = source.transform.lossyScale;

            // The copy plays its own clip only, no pot layered on top.
            foreach (var overlay in _ghost.GetComponents<SpineOverlayAnimation>())
            {
                DestroyImmediate(overlay);
            }

            var ghostRenderer = _ghost.GetComponent<MeshRenderer>();
            ghostRenderer.sortingLayerID = foeRenderer.sortingLayerID;
            ghostRenderer.sortingOrder = foeRenderer.sortingOrder - 1;
            return _ghost.GetComponent<SkeletonAnimation>();
        }

        // The ingredient as its own mesh, exactly as the copy draws it now,
        // centred on its own transform so it can spin in place.
        private static GameObject CutOut(SkeletonAnimation ghostAnimation, Slot slot, MeshAttachment mesh, MeshRenderer chefRenderer, Material material)
        {
            var count = mesh.WorldVerticesLength >> 1;
            var world = new float[mesh.WorldVerticesLength];
            mesh.ComputeWorldVertices(ghostAnimation.Skeleton, slot, 0, mesh.WorldVerticesLength, world, 0);
            var sequence = mesh.Sequence;
            var uvs = sequence.GetUVs(sequence.ResolveIndex(slot.AppliedPose));

            var space = ghostAnimation.transform;
            var points = new Vector3[count];
            var centre = Vector3.zero;
            for (var i = 0; i < count; i++)
            {
                points[i] = space.TransformPoint(new Vector3(world[i * 2], world[i * 2 + 1], 0f));
                centre += points[i];
            }

            centre /= count;
            var vertices = new Vector3[count];
            var uv = new Vector2[count];
            var colors = new Color32[count];
            for (var i = 0; i < count; i++)
            {
                vertices[i] = points[i] - centre;
                uv[i] = new Vector2(uvs[i * 2], uvs[i * 2 + 1]);
                colors[i] = new Color32(255, 255, 255, 255);
            }

            var unityMesh = new Mesh { name = slot.Data.Name, vertices = vertices, uv = uv, colors32 = colors, triangles = mesh.Triangles };
            var piece = new GameObject($"Ingredient {slot.Data.Name}");
            piece.transform.position = new Vector3(centre.x, centre.y, space.position.z);
            piece.AddComponent<MeshFilter>().sharedMesh = unityMesh;
            var renderer = piece.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.sortingLayerID = chefRenderer.sortingLayerID;
            renderer.sortingOrder = chefRenderer.sortingOrder + 1;
            return piece;
        }

        // Arcs into the pot's mouth, tracking the pot as it moves, spinning
        // and shrinking a little on the way in.
        private IEnumerator FlyToPot(GameObject piece, SkeletonAnimation chefAnimation, float delay, System.Action landed)
        {
            if (delay > 0f)
            {
                yield return new WaitForSeconds(delay);
            }

            var start = piece != null ? piece.transform.position : Vector3.zero;
            var spin = Random.Range(-540f, 540f);
            var slot = chefAnimation.Skeleton.FindSlot(potSlot);
            var target = start;
            if (slot != null && TryGetWorldBounds(chefAnimation, slot, out var firstPot))
            {
                target = PotMouth(firstPot, start.z);
            }

            // Each piece its own curve: launched up and out to a random side,
            // then dropping into the pot from above. Sized by the distance so
            // it reads as a curve however far the pot is.
            var distance = Vector3.Distance(start, target);
            var rise = arcHeight * distance * Random.Range(0.8f, 1.2f);
            var launch = new Vector3(Random.Range(-curveSpread, curveSpread) * distance, rise, 0f);
            var drop = new Vector3(Random.Range(-curveSpread, curveSpread) * distance * 0.5f, rise * 0.9f, 0f);
            for (var t = 0f; piece != null && t < flightTime; t += Time.deltaTime)
            {
                if (slot != null && TryGetWorldBounds(chefAnimation, slot, out var pot))
                {
                    target = PotMouth(pot, start.z);
                }

                var u = t / flightTime;
                var v = 1f - u;
                var c1 = start + launch;
                var c2 = target + drop;
                piece.transform.position = v * v * v * start + 3f * v * v * u * c1 + 3f * v * u * u * c2 + u * u * u * target;
                piece.transform.rotation = Quaternion.Euler(0f, 0f, spin * t);
                piece.transform.localScale = Vector3.one * Mathf.Lerp(1f, 0.6f, u * u);
                yield return null;
            }

            _pieces.Remove(piece);
            DestroyPiece(piece);
            landed();
        }

        private static Vector3 PotMouth(Bounds pot, float z)
        {
            return new Vector3(pot.center.x, pot.max.y - pot.size.y * 0.3f, z);
        }

        private bool IsIngredient(string slotName)
        {
            foreach (var prefix in ingredientPrefixes)
            {
                if (!string.IsNullOrEmpty(prefix) && slotName.StartsWith(prefix))
                {
                    return true;
                }
            }

            return false;
        }

        private static void DestroyPiece(GameObject piece)
        {
            if (piece == null)
            {
                return;
            }

            var filter = piece.GetComponent<MeshFilter>();
            if (filter != null && filter.sharedMesh != null)
            {
                Destroy(filter.sharedMesh);
            }

            Destroy(piece);
        }

        private static CombatParticipant FirstLivingFoe(CombatParticipant chef, IReadOnlyList<ICombatTarget> targets)
        {
            foreach (var target in targets)
            {
                if (target is CombatParticipant participant && !participant.IsDefeated
                    && participant.Allegiance != chef.Allegiance && participant.SceneTransform != null)
                {
                    return participant;
                }
            }

            return null;
        }

        private static MeshRenderer RendererOf(CombatParticipant participant)
        {
            var skeleton = participant.SceneRoot.GetComponentInChildren<SkeletonRenderer>();
            return skeleton != null ? skeleton.GetComponent<MeshRenderer>() : null;
        }

        // World-space bounds of what slot shows now.
        private static bool TryGetWorldBounds(SkeletonAnimation skeleton, Slot slot, out Bounds bounds)
        {
            bounds = default;
            if (!(slot.AppliedPose.Attachment is VertexAttachment attachment))
            {
                return false;
            }

            var vertices = attachment.GetWorldVertices(skeleton.Skeleton, slot, null);
            if (vertices.Length == 0)
            {
                return false;
            }

            var space = skeleton.transform;
            bounds = new Bounds(space.TransformPoint(vertices[0]), Vector3.zero);
            for (var i = 1; i < vertices.Length; i++)
            {
                bounds.Encapsulate(space.TransformPoint(vertices[i]));
            }

            return true;
        }
    }
}
