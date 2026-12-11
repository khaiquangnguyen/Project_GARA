using System;
using System.Collections.Generic;
using GARA.Characters;
using GARA.Rhythm;
using NaughtyAttributes;
using UnityEngine;

namespace GARA.SkillCards.Rhythm
{
    // A skill card whose input minigame is a rhythm sequence, played through
    // the host's RhythmSequencePlayer driver. The card authors its bars
    // (notes, plus the move and effects each plays when cleared); lead-in,
    // tail-out, judging windows and tiering come from the character using
    // it (TimingFor, TieringFor). Notes are authored in beats and played at
    // that character's bpm. Always live; the finale is the card's
    // animationSpec and finaleEffects, gated on the whole run.
    public abstract class RhythmSkillCard : SkillCardDefinition
    {
        // Drawn by RhythmSkillCardEditor as a flat timeline instead.
        [HideInInspector]
        [SerializeField]
        private RhythmCardBar[] bars = Array.Empty<RhythmCardBar>();

        [Tooltip("Gated on the whole run; the triggered ones apply on the finale's hit. None triggered = no finale.")]
        [BoxGroup(FinaleGroup)]
        [SerializeReference]
        [SubclassPicker]
        public RhythmStepEffect[] finaleEffects = Array.Empty<RhythmStepEffect>();

        [NonSerialized]
        private RhythmSequenceDefinition _sequence;

        // The bars of the current (or last) use: the authored ones, or for a
        // costs-X card, X of them (see BuildBars).
        [NonSerialized]
        private RhythmCardBar[] _runtimeBars;

        // Cards already warned about overlapping judging windows.
        [NonSerialized]
        private bool _warnedWindowOverlap;

        // The sequence of the current (or last) use.
        public RhythmSequenceDefinition Sequence => _sequence;
        public IReadOnlyList<RhythmCardBar> Bars => _runtimeBars ?? bars;

        protected override bool IsLive => true;

        protected override bool HasCardEffects => false;

        protected override bool HasPerfectEffects => false;

        // The move of the earliest-played bar that has one.
        public AttackAnimationSpec OpeningMove
        {
            get
            {
                AttackAnimationSpec opening = null;
                var openingTime = float.MaxValue;
                foreach (var bar in bars)
                {
                    if (bar.move == null || bar.notes == null)
                    {
                        continue;
                    }

                    foreach (var note in bar.notes)
                    {
                        if (note.beat < openingTime)
                        {
                            openingTime = note.beat;
                            opening = bar.move;
                        }
                    }
                }

                return opening;
            }
        }

        protected abstract RhythmSequenceTiming TimingFor(CharacterDefinition actor);

        protected abstract SkillPerformanceTiering TieringFor(CharacterDefinition actor);

        // Shows a bar draining over the whole sequence while it plays.
        protected virtual bool ShowsTimer => false;

        // Played as a whiff for a bar with a move whose gates all fail; null
        // = nothing plays for it.
        protected virtual AttackAnimationSpec MissMoveFor(CharacterDefinition actor)
        {
            return null;
        }

        public override ISkillInputSession CreateInputSession(ISkillInputHost host)
        {
            if (_sequence != null)
            {
                Destroy(_sequence);
            }

            _runtimeBars = BuildBars(costsX ? host.XAp : 0);
            var timing = TimingFor(host.Actor);
            var secondsPerBeat = timing.SecondsPerBeat;
            var sequenceBars = Array.ConvertAll(_runtimeBars, bar => new RhythmBar
            {
                notes = Array.ConvertAll(bar.notes ?? Array.Empty<RhythmCardNote>(), note => note.ToSeconds(secondsPerBeat))
            });
            _sequence = RhythmSequenceDefinition.CreateRuntime(timing, sequenceBars);
            WarnIfWindowsOverlap(timing);
            _sequence.ShowsTimer = ShowsTimer;
            var player = host.GetDriver<RhythmSequencePlayer>();
            return new RhythmLiveSkillInputSession(player, this, TieringFor(host.Actor), MissMoveFor(host.Actor));
        }

        // count bars, cycling through the authored ones: each later cycle
        // replays them shifted past the last, at the authored spacing (one
        // beat for a single note). 0 (not a costs-X card, or played without
        // paying) = the authored bars. All in beats.
        private RhythmCardBar[] BuildBars(int count)
        {
            if (count <= 0 || bars.Length == 0)
            {
                return bars;
            }

            var first = float.MaxValue;
            var last = float.MinValue;
            var times = new List<float>();
            foreach (var bar in bars)
            {
                foreach (var note in bar.notes ?? Array.Empty<RhythmCardNote>())
                {
                    first = Mathf.Min(first, note.beat);
                    last = Mathf.Max(last, note.beat);
                    times.Add(note.beat);
                }
            }

            times.Sort();
            var spacing = times.Count > 1 ? times[1] - times[0] : 1f;
            var cycle = times.Count > 0 ? last - first + spacing : 0f;
            var built = new RhythmCardBar[count];
            for (var i = 0; i < count; i++)
            {
                var source = bars[i % bars.Length];
                var shift = cycle * (i / bars.Length);
                var notes = (source.notes ?? Array.Empty<RhythmCardNote>()).Clone() as RhythmCardNote[];
                for (var n = 0; n < notes.Length; n++)
                {
                    notes[n].beat += shift;
                }

                built[i] = new RhythmCardBar { notes = notes, move = source.move, effects = source.effects };
            }

            return built;
        }

        // Notes closer than twice the ok window share presses: one press can
        // be judged against either note. Warned once per card.
        private void WarnIfWindowsOverlap(RhythmSequenceTiming timing)
        {
            if (_warnedWindowOverlap)
            {
                return;
            }

            var notes = _sequence.Notes;
            for (var i = 1; i < notes.Count; i++)
            {
                var gap = notes[i].time - notes[i - 1].time;
                if (gap > 0f && gap < timing.windows.ok * 2f)
                {
                    _warnedWindowOverlap = true;
                    Debug.LogWarning($"{name}: notes {gap:0.###}s apart at {timing.bpm:0.#} bpm overlap the ok window ({timing.windows.ok:0.###}s each side). Keep ok under {gap / 2f:0.###}s or space the notes out.", this);
                    return;
                }
            }
        }

        protected virtual void OnValidate()
        {
            if (bars.Length == 0)
            {
                Debug.LogWarning($"{name}: RhythmSkillCard has no bars.", this);
            }

            for (var b = 0; b < bars.Length; b++)
            {
                var hasEffects = bars[b].effects != null && bars[b].effects.Length > 0;
                if (bars[b].move == null && hasEffects)
                {
                    Debug.LogWarning($"{name}: bar {b + 1} has effects but no move — they never resolve.", this);
                }
                else if (bars[b].move != null && !hasEffects)
                {
                    Debug.LogWarning($"{name}: bar {b + 1} has a move but no effects — it never plays.", this);
                }
            }
        }
    }
}
