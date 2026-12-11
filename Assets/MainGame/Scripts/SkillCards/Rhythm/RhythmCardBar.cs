using System;
using GARA.Characters;
using GARA.Rhythm;
using NaughtyAttributes;
using UnityEngine;

namespace GARA.SkillCards.Rhythm
{
    /// <summary>One bar of a rhythm card: its notes, the attack it plays, and the effects whose gates decide whether it plays.</summary>
    [Serializable]
    public struct RhythmCardBar
    {
        [Tooltip("Note beats are absolute (beats after the lead-in, at the playing character's bpm), not relative to their bar.")]
        public RhythmCardNote[] notes;

        [Tooltip("Played once the bar's notes are judged, if any effect's gate passes. Empty = nothing plays for this bar.")]
        [Expandable]
        public AttackAnimationSpec move;

        [Tooltip("Gated on this bar's notes; the triggered ones apply on the move's hit. Needs a move.")]
        [SerializeReference]
        [SubclassPicker]
        public RhythmStepEffect[] effects;
    }
}
