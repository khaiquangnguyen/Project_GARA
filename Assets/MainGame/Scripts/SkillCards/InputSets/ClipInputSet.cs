using GARA.InputSets;
using Spine.Unity;
using UnityEngine;

namespace GARA.SkillCards.InputSets
{
    // A user clip and the one input set that goes with it: a step using it
    // always asks for this set, and clearing it always plays this clip.
    [CreateAssetMenu(menuName = "GARA/Input Sets/Clip Input Set", fileName = "ClipInputSet")]
    public class ClipInputSet : ScriptableObject
    {
        [Tooltip("Only feeds the Clip dropdown: the user's skeleton.")]
        [SerializeField]
        private SkeletonDataAsset clipSkeleton;

        [Tooltip("Plays on the user when the set is cleared.")]
        [SpineAnimation(dataField: nameof(clipSkeleton))]
        [SerializeField]
        private string clip;

        [SerializeField]
        private InputSetDefinition set;

        public string Clip => clip;
        public InputSetDefinition Set => set;

        public int InputCount => set.inputs != null ? set.inputs.Length : 0;

        private void OnValidate()
        {
            if (string.IsNullOrEmpty(clip))
            {
                Debug.LogWarning($"{name}: no clip.", this);
            }

            var skeletonData = clipSkeleton != null ? clipSkeleton.GetSkeletonData(true) : null;
            if (skeletonData != null && !string.IsNullOrEmpty(clip) && skeletonData.FindAnimation(clip) == null)
            {
                Debug.LogWarning($"{name}: clip '{clip}' isn't on {clipSkeleton.name}.", this);
            }

            if (InputCount == 0)
            {
                Debug.LogWarning($"{name}: the set has no inputs.", this);
            }
        }
    }
}
