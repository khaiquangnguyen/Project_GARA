using System.Collections.Generic;
using Spine;
using Spine.Unity;
using UnityEngine;

namespace GARA.Combat
{
    // Loops one clip on a higher Spine track, on top of whatever the
    // character states play on track 0 (e.g. the Chef's stove "pot"
    // bubbling). Bones the overlay keys replace the base clip's motion for
    // those bones. The overlay has no attachment keys, so visibility still
    // comes from the base clip: if it hides the pot, the pot stays hidden;
    // if it never keys the pot (cooking-1..5), the setup pose shows it.
    [RequireComponent(typeof(SkeletonAnimation))]
    public class SpineOverlayAnimation : MonoBehaviour
    {
        [SerializeField, SpineAnimation] private string clip = "pot";
        [SerializeField, Min(1)] private int track = 1;
        // Bones the clip keys that should stay with the base clip. The Chef's
        // "pot" also keys the stove (Bep), which "finish" scales to zero.
        [SerializeField, SpineBone] private string[] skipBones = { "Bep" };

        private SkeletonAnimation _skeletonAnimation;
        private bool _started;

        // Start, not Awake/OnEnable: SkeletonAnimation must have built its
        // AnimationState (and subscribed to its own rebuild) before we do.
        private void Start()
        {
            _started = true;
            Hook();
        }

        private void OnEnable()
        {
            if (_started)
            {
                Hook();
            }
        }

        private void OnDisable()
        {
            if (_skeletonAnimation == null)
            {
                return;
            }

            _skeletonAnimation.OnRebuild -= OnRebuild;
            if (_skeletonAnimation.IsValid)
            {
                _skeletonAnimation.AnimationState.SetEmptyAnimation(track, 0f);
            }
        }

        private void Hook()
        {
            _skeletonAnimation = GetComponent<SkeletonAnimation>();
            _skeletonAnimation.OnRebuild -= OnRebuild;
            _skeletonAnimation.OnRebuild += OnRebuild;
            if (_skeletonAnimation.IsValid)
            {
                OnRebuild(null);
            }
        }

        private void OnRebuild(ISkeletonRenderer _)
        {
            var data = _skeletonAnimation.Skeleton.Data;
            var source = data.FindAnimation(clip);
            if (source == null)
            {
                Debug.LogWarning($"[SpineOverlayAnimation] {name}: no animation '{clip}'", this);
                return;
            }

            var entry = _skeletonAnimation.AnimationState.SetAnimation(track, WithoutSkippedBones(source, data), true);
            entry.MixDuration = 0f;
        }

        // A copy of the clip minus the timelines for skipBones, so the base
        // clip keeps control of them (e.g. "finish" shrinking the stove).
        private Spine.Animation WithoutSkippedBones(Spine.Animation source, SkeletonData data)
        {
            var skip = new HashSet<int>();
            foreach (var boneName in skipBones)
            {
                var bone = data.FindBone(boneName);
                if (bone != null)
                {
                    skip.Add(bone.Index);
                }
            }

            if (skip.Count == 0)
            {
                return source;
            }

            var timelines = new ExposedList<Timeline>();
            var bones = new ExposedList<int>();
            foreach (var timeline in source.Timelines)
            {
                if (timeline is IBoneTimeline boneTimeline)
                {
                    if (skip.Contains(boneTimeline.BoneIndex))
                    {
                        continue;
                    }

                    if (!bones.Contains(boneTimeline.BoneIndex))
                    {
                        bones.Add(boneTimeline.BoneIndex);
                    }
                }

                timelines.Add(timeline);
            }

            var filtered = new Spine.Animation(source.Name);
            filtered.SetTimelines(timelines, bones);
            filtered.Duration = source.Duration;
            return filtered;
        }
    }
}
