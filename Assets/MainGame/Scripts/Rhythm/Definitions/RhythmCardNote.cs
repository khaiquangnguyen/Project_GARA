using System;
using GARA.Input;

namespace GARA.Rhythm
{
    /// <summary>A note as a card authors it: placed in beats, at the tempo of the character playing it (<see cref="RhythmSequenceTiming.bpm"/>).</summary>
    [Serializable]
    public struct RhythmCardNote
    {
        public InputToken input;
        public RhythmNoteKind kind;

        /// <summary>Beats after the sequence's lead-in when this note should be pressed.</summary>
        public float beat;

        /// <summary>Beats the note is held for. Only meaningful when <see cref="kind"/> is <see cref="RhythmNoteKind.Hold"/>.</summary>
        public float holdBeats;

        /// <summary>The note on the seconds timeline the runner judges against.</summary>
        public RhythmNote ToSeconds(float secondsPerBeat)
        {
            return new RhythmNote
            {
                input = input,
                kind = kind,
                time = beat * secondsPerBeat,
                holdDuration = holdBeats * secondsPerBeat
            };
        }
    }
}
