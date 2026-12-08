using System;
using GARA.Characters;
using GARA.InputSets;
using NaughtyAttributes;
using UnityEngine;

namespace GARA.SkillCards.InputSets
{
    // One step of a live input-set card: its set, move and gated effects.
    [Serializable]
    public struct InputSetCardStep
    {
        [Tooltip("A clip and its fixed set. When assigned, the step asks for this set (Set below is ignored) and clearing it plays this clip instead of a random set-cleared clip.")]
        [Expandable]
        public ClipInputSet clipSet;

        [Tooltip("Used only when Clip Set is empty.")]
        public InputSetDefinition set;

        [Tooltip("Played once the set finishes, if any effect's gate passes (no effects: if the set was cleared). Empty = nothing plays for this step.")]
        [Expandable]
        public AttackAnimationSpec move;

        [Tooltip("Gated on this step's set; the triggered ones apply on the move's hit. Needs a move.")]
        [SerializeReference]
        [SubclassPicker]
        public InputSetStepEffect[] effects;

        // The set this step asks for.
        public InputSetDefinition Set => clipSet != null ? clipSet.Set : set;

        // The clip clearing this step plays; null = a set-cleared clip.
        public string ClearedClip => clipSet != null && !string.IsNullOrEmpty(clipSet.Clip) ? clipSet.Clip : null;
    }
}
