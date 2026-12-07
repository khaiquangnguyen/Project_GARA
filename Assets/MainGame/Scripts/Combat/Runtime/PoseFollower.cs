using Spine.Unity;
using UnityEngine;

namespace GARA.Combat
{
    // Makes a skeleton move exactly like another one built from the same
    // skeleton data (e.g. Mirror Practice's figure in the glass copying its
    // Dancer): every frame it takes the source's animation on each track at
    // the source's time, and poses itself from that, before it's drawn.
    // Mixing between clips isn't copied; each track jumps straight to the
    // source's clip.
    [DefaultExecutionOrder(-10)]
    public class PoseFollower : MonoBehaviour
    {
        private SkeletonAnimation _source;
        private SkeletonAnimation _target;

        public void Follow(SkeletonAnimation source, SkeletonAnimation target)
        {
            _source = source;
            _target = target;
            enabled = source != null && target != null;
        }

        public void Stop()
        {
            enabled = false;
        }

        // After every Update (the source has posed for this frame), before
        // the target's SkeletonRenderer builds its mesh (order 1).
        private void LateUpdate()
        {
            var from = _source != null ? _source.AnimationState : null;
            var to = _target != null ? _target.AnimationState : null;
            if (from == null || to == null || _target.Skeleton == null)
            {
                return;
            }

            var sourceTracks = from.Tracks;
            var trackCount = Mathf.Max(sourceTracks.Count, to.Tracks.Count);
            for (var i = 0; i < trackCount; i++)
            {
                var source = i < sourceTracks.Count ? sourceTracks.Items[i] : null;
                var current = to.GetTrack(i);
                if (source == null || source.Animation == null)
                {
                    if (current != null)
                    {
                        to.ClearTrack(i);
                    }

                    continue;
                }

                if (current == null || current.Animation != source.Animation)
                {
                    current = to.SetAnimation(i, source.Animation, source.Loop);
                    current.MixDuration = 0f;
                }

                current.Loop = source.Loop;
                current.TrackTime = source.TrackTime;
                current.Alpha = source.Alpha;
            }

            // Re-applies the copied tracks without advancing time.
            _target.Update(0f);
        }
    }
}
