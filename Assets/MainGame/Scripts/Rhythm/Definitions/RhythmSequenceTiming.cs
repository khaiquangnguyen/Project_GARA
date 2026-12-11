using System;
using UnityEngine;

namespace GARA.Rhythm
{
    /// <summary>A character's rhythm tempo and the timing around its notes: lead-in and tail-out in beats, judging windows in seconds.</summary>
    [Serializable]
    public struct RhythmSequenceTiming
    {
        private const float FallbackBpm = 120f;

        [Tooltip("Quarter-note beats per minute. Card note times, the lead-in and tail-out are counted in these beats.")]
        public float bpm;

        [Tooltip("Beats from the sequence starting to its first note (beat 0).")]
        public float leadInBeats;

        [Tooltip("Beats after the last note's window closes before the sequence ends.")]
        public float tailOutBeats;

        [Tooltip("Seconds, not beats: how far off a press can be doesn't change with tempo.")]
        public RhythmTimingWindows windows;

        public float SecondsPerBeat => 60f / (bpm > 0f ? bpm : FallbackBpm);

        public float LeadInSeconds => leadInBeats * SecondsPerBeat;

        public float TailOutSeconds => tailOutBeats * SecondsPerBeat;

        public static RhythmSequenceTiming Default => new RhythmSequenceTiming
        {
            bpm = FallbackBpm,
            leadInBeats = 2f,
            tailOutBeats = 0.5f,
            windows = new RhythmTimingWindows
            {
                perfect = 0.05f,
                good = 0.1f,
                ok = 0.15f,
                holdReleaseTolerance = 0.1f
            }
        };
    }
}
