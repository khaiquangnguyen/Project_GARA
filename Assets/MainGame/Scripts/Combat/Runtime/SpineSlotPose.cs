using System.Collections.Generic;
using Spine;
using Spine.Unity;
using UnityEngine;

namespace GARA.Combat
{
    // Shows a piece of a character's Spine art on its own: plays a stretch
    // of one animation, looping, and hides every slot except Shown Slots.
    // E.g. the rainbow or storm cloud out of the Bard's specials, for
    // Shared Feelings' StatusCarrier. Poses itself on Awake and moves so
    // the shown art is centred on its parent. MatchSkeleton mirrors it like
    // the character it came from, so it can sit exactly on that art.
    [RequireComponent(typeof(SkeletonAnimation))]
    public class SpineSlotPose : MonoBehaviour
    {
        [SerializeField] private SkeletonAnimation skeletonAnimation;

        [SpineAnimation(dataField = nameof(skeletonAnimation))]
        [SerializeField] private string animationName;

        [Tooltip("Seconds into the animation the loop starts.")]
        [Min(0f)]
        [SerializeField] private float loopStart;

        [Tooltip("Seconds into the animation the loop ends. At or before Loop Start, it holds Loop Start still.")]
        [Min(0f)]
        [SerializeField] private float loopEnd;

        [SpineSlot(dataField = nameof(skeletonAnimation))]
        [SerializeField] private string[] shownSlots;

        [Tooltip("Moves this object so the shown art's centre sits on its parent.")]
        [SerializeField] private bool centreOnParent = true;

        private readonly List<Slot> _hidden = new();
        private bool _isPosed;

        // Centre of the shown art in skeleton space (this object's local
        // space before centring).
        public Vector3 SkeletonCentre { get; private set; }

        private void Reset()
        {
            skeletonAnimation = GetComponent<SkeletonAnimation>();
        }

        private void Awake()
        {
            Pose();
        }

        public void Pose()
        {
            if (_isPosed)
            {
                return;
            }

            _isPosed = true;
            if (skeletonAnimation == null)
            {
                skeletonAnimation = GetComponent<SkeletonAnimation>();
            }

            skeletonAnimation.Initialize(false);
            var shown = new HashSet<string>(shownSlots ?? System.Array.Empty<string>());
            foreach (var slot in skeletonAnimation.Skeleton.Slots)
            {
                if (!shown.Contains(slot.Data.Name))
                {
                    _hidden.Add(slot);
                }
            }

            skeletonAnimation.UpdateLocal += HideOthers;
            var entry = skeletonAnimation.AnimationState.SetAnimation(0, animationName, true);
            entry.AnimationStart = loopStart;
            entry.AnimationEnd = Mathf.Max(loopStart, loopEnd);
            if (loopEnd <= loopStart)
            {
                entry.TimeScale = 0f;
            }

            Refresh();
        }

        // Mirrors it like other (its skeleton's ScaleX/ScaleY flips), then
        // re-poses and re-centres.
        public void MatchSkeleton(Skeleton other)
        {
            Pose();
            var own = skeletonAnimation.Skeleton;
            own.ScaleX = Mathf.Sign(other.ScaleX) * Mathf.Abs(own.ScaleX);
            own.ScaleY = Mathf.Sign(other.ScaleY) * Mathf.Abs(own.ScaleY);
            Refresh();
        }

        private void Refresh()
        {
            skeletonAnimation.Update(0f);
            if (skeletonAnimation.Renderer is SkeletonRenderer skeletonRenderer)
            {
                skeletonRenderer.LateUpdate();
            }

            var mesh = GetComponent<MeshFilter>().sharedMesh;
            SkeletonCentre = mesh != null ? mesh.bounds.center : Vector3.zero;
            if (centreOnParent)
            {
                var centre = Vector3.Scale(SkeletonCentre, transform.localScale);
                transform.localPosition = new Vector3(-centre.x, -centre.y, transform.localPosition.z);
            }
        }

        private void HideOthers(ISkeletonRenderer skeletonRenderer)
        {
            foreach (var slot in _hidden)
            {
                slot.Pose.Attachment = null;
            }
        }

        private void OnDestroy()
        {
            if (skeletonAnimation != null)
            {
                skeletonAnimation.UpdateLocal -= HideOthers;
            }
        }
    }
}
