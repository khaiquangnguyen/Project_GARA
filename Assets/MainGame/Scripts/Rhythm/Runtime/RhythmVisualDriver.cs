using System;
using System.Collections.Generic;
using GARA.Input;
using GARA.InputSets;
using MoreMountains.Feedbacks;
using MoreMountains.Tools;
using NaughtyAttributes;
using UnityEngine;

namespace GARA.Rhythm
{
    /// <summary>
    /// Drives the on-screen presentation of a <see cref="RhythmSequenceRunner"/>: spawns a
    /// traveling arrow per note ahead of its hit time, shrinks each note's approach circle
    /// to land on that note's hit time, and plays an optional <see cref="MMF_Player"/> at each key
    /// moment (sequence start/end, note spawn, window open, each judgement). Purely visual — all timing/judging stays in
    /// <see cref="RhythmSequenceRunner"/>; this only reads it. Lives in the scene, not on a
    /// character: whoever owns the scene's visuals calls <see cref="Show"/> and
    /// <see cref="Hide"/> as sequences start and end.
    /// </summary>
    public class RhythmVisualDriver : MonoBehaviour
    {
        [SerializeField]
        [Expandable]
        private RhythmVisualSpec spec;

        [Tooltip("Pool of RhythmNoteView objects (its GameObjectToPool is the note prefab). Notes return to it by disabling themselves at the end of their hit/miss feedback.")]
        [SerializeField]
        private MMSimpleObjectPooler notePool;

        [SerializeField]
        private Transform spawnPoint;

        [SerializeField]
        private Transform targetPoint;

        [Tooltip("Optional. Shown only while a sequence is being presented — enabled by Show, disabled by Hide.")]
        [SerializeField]
        private GameObject background;

        [Tooltip("Optional. Drains over the sequence's whole duration; shown only for sequences that ask for it (e.g. Dancer cards).")]
        [SerializeField]
        private InputSetTimerView timer;

        [Header("Feedbacks (optional)")]
        [Tooltip("Played at the target point when a sequence starts showing.")]
        [SerializeField]
        private MMF_Player sequenceStartedFeedback;

        [Tooltip("Played at the target point when a sequence finishes or is aborted.")]
        [SerializeField]
        private MMF_Player sequenceEndedFeedback;

        [Tooltip("Played at the spawn point each time a note appears.")]
        [SerializeField]
        private MMF_Player noteSpawnedFeedback;

        [Tooltip("Played at the target point when a note's timing window opens.")]
        [SerializeField]
        private MMF_Player windowOpenedFeedback;

        [Tooltip("Played where the note was on any hit (Perfect, Good or Ok), in addition to that judgement's own feedback.")]
        [SerializeField]
        private MMF_Player hitFeedback;

        [Tooltip("Played where the note was when it was judged Perfect.")]
        [SerializeField]
        private MMF_Player perfectFeedback;

        [Tooltip("Played where the note was when it was judged Good.")]
        [SerializeField]
        private MMF_Player goodFeedback;

        [Tooltip("Played where the note was when it was judged Ok.")]
        [SerializeField]
        private MMF_Player okFeedback;

        [Tooltip("Played where the note was when it was judged a Miss.")]
        [SerializeField]
        private MMF_Player missFeedback;

        /// <summary>Raised as the timer starts showing (true) or starts leaving (false) — e.g. to clear the top of the screen for it.</summary>
        public event Action<bool> TimerShownChanged;

        /// <summary>True while the timer is on screen or appearing.</summary>
        public bool IsTimerShown => timer != null && timer.IsShown;

        private readonly Dictionary<int, RhythmNoteView> _activeNotes = new Dictionary<int, RhythmNoteView>();
        private readonly HashSet<int> _warnedUnmappedTokenIds = new HashSet<int>();
        private RhythmSequenceRunner _boundRunner;
        private bool[] _spawned;

        public float TravelDuration => spec.TravelDuration;

        /// <summary>Runs feedbacks, notes, the timer and the background on unscaled time (e.g. a parry in slow motion).</summary>
        public bool UseUnscaledTime
        {
            get => _useUnscaledTime;
            set
            {
                _useUnscaledTime = value;
                if (timer != null)
                {
                    timer.SetUnscaledTime(value);
                }

                if (background != null && background.TryGetComponent<SlideInPanel>(out var panel))
                {
                    panel.UseUnscaledTime = value;
                }
            }
        }

        private bool _useUnscaledTime;

        private void Awake()
        {
            // Notes and their effects always run on real time, so slow-mo
            // and hit-stops never slow them.
            UseUnscaledTime = true;
            if (spec == null)
            {
                throw new InvalidOperationException($"{nameof(RhythmVisualDriver)} on '{name}' has no visual spec assigned.");
            }

            if (notePool == null)
            {
                throw new InvalidOperationException($"{nameof(RhythmVisualDriver)} on '{name}' has no note pool assigned.");
            }

            if (spawnPoint == null)
            {
                throw new InvalidOperationException($"{nameof(RhythmVisualDriver)} on '{name}' has no spawn point assigned.");
            }

            if (targetPoint == null)
            {
                throw new InvalidOperationException($"{nameof(RhythmVisualDriver)} on '{name}' has no target point assigned.");
            }

            SetBackgroundVisible(false, true);
            SetTimerVisible(false, true);
            if (timer != null)
            {
                timer.ShownChanged += HandleTimerShownChanged;
            }
        }

        private void OnDestroy()
        {
            Unbind(true);
            if (timer != null)
            {
                timer.ShownChanged -= HandleTimerShownChanged;
            }
        }

        private void HandleTimerShownChanged(bool shown)
        {
            TimerShownChanged?.Invoke(shown);
        }

        /// <summary>Starts presenting <paramref name="runner"/>, replacing whatever was shown before.</summary>
        public void Show(RhythmSequenceRunner runner)
        {
            Unbind();

            if (runner == null)
            {
                return;
            }

            _boundRunner = runner;
            _spawned = new bool[_boundRunner.Definition.Notes.Count];
            _boundRunner.NoteWindowOpened += HandleWindowOpened;
            _boundRunner.NoteJudged += HandleNoteJudged;
            SetBackgroundVisible(true);
            if (_boundRunner.Definition.ShowsTimer)
            {
                SetTimerVisible(true);
                UpdateTimer(_boundRunner);
            }

            PlayFeedback(sequenceStartedFeedback, targetPoint.position);
        }

        /// <summary>Brings the empty background in ahead of a sequence's <see cref="Show"/>.</summary>
        public void ShowBackground()
        {
            SetBackgroundVisible(true);
        }

        /// <summary>Takes back a <see cref="ShowBackground"/> no sequence followed.</summary>
        public void HideBackground()
        {
            if (_boundRunner == null)
            {
                SetBackgroundVisible(false);
            }
        }

        /// <summary>Clears every note still traveling.</summary>
        public void Hide()
        {
            if (_boundRunner != null)
            {
                PlayFeedback(sequenceEndedFeedback, targetPoint.position);
            }

            Unbind();
        }

        private void Update()
        {
            if (_boundRunner == null || !_boundRunner.IsRunning)
            {
                return;
            }

            SpawnDueNotes(_boundRunner);
            UpdateActiveNotePositions(_boundRunner);
            UpdateTimer(_boundRunner);
        }

        private void Unbind(bool instant = false)
        {
            if (_boundRunner != null)
            {
                _boundRunner.NoteWindowOpened -= HandleWindowOpened;
                _boundRunner.NoteJudged -= HandleNoteJudged;
                _boundRunner = null;
            }

            foreach (var view in _activeNotes.Values)
            {
                // Null during scene teardown, when the pooled notes may already be gone.
                if (view != null)
                {
                    view.gameObject.SetActive(false);
                }
            }

            _activeNotes.Clear();
            SetBackgroundVisible(false, instant);
            SetTimerVisible(false, instant);
        }

        private void UpdateTimer(RhythmSequenceRunner runner)
        {
            if (timer == null || !runner.Definition.ShowsTimer)
            {
                return;
            }

            var duration = runner.Definition.Duration;
            var normalized = duration > 0f ? Mathf.Clamp01(1f - runner.ElapsedTime / duration) : 0f;
            timer.SetFill(normalized, spec.TimerColor);
        }

        private void SetTimerVisible(bool visible, bool instant = false)
        {
            if (timer != null)
            {
                timer.SetVisible(visible, instant);
            }
        }

        private void SpawnDueNotes(RhythmSequenceRunner runner)
        {
            var notes = runner.Definition.Notes;
            for (var i = 0; i < notes.Count; i++)
            {
                if (_spawned[i])
                {
                    continue;
                }

                var hitTime = runner.Definition.LeadIn + notes[i].time;
                if (runner.ElapsedTime < hitTime - spec.TravelDuration)
                {
                    continue;
                }

                _spawned[i] = true;
                SpawnNote(i);
            }
        }

        private void SpawnNote(int noteIndex)
        {
            var pooled = notePool.GetPooledGameObject();
            if (pooled == null)
            {
                Debug.LogWarning($"{nameof(RhythmVisualDriver)} on '{name}': note pool is exhausted — note {noteIndex} not shown. Raise the pool size or let it expand.", this);
                return;
            }

            pooled.SetActive(true);
            var view = pooled.GetComponent<RhythmNoteView>();
            view.SetUnscaledTime(_useUnscaledTime);
            view.Place(spawnPoint.position, targetPoint.position, NoteRotationFor(_boundRunner.Definition.Notes[noteIndex].input));
            view.SetProgress(0f, spec.ApproachCircleScaleAt(0f), spec.IsApproachCircleShownAt(0f));
            _activeNotes[noteIndex] = view;
            PlayFeedback(noteSpawnedFeedback, spawnPoint.position);
        }

        private void UpdateActiveNotePositions(RhythmSequenceRunner runner)
        {
            var nextIndex = int.MaxValue;
            foreach (var noteIndex in _activeNotes.Keys)
            {
                nextIndex = Mathf.Min(nextIndex, noteIndex);
            }

            foreach (var pair in _activeNotes)
            {
                var t = TravelProgressOf(runner, pair.Key);
                pair.Value.SetProgress(spec.TravelPositionAt(t), spec.ApproachCircleScaleAt(t), spec.IsApproachCircleShownAt(t));
                pair.Value.SetNext(pair.Key == nextIndex);
            }
        }

        private void HandleWindowOpened(int noteIndex)
        {
            PlayFeedback(windowOpenedFeedback, targetPoint.position);
        }

        private void HandleNoteJudged(RhythmNoteResult result)
        {
            var feedbackPosition = targetPoint.position;
            if (_activeNotes.TryGetValue(result.NoteIndex, out var noteView))
            {
                feedbackPosition = noteView.transform.position;
                _activeNotes.Remove(result.NoteIndex);
                if (result.IsHit)
                {
                    noteView.PlayHit(NoteVelocity(result.NoteIndex));
                }
                else
                {
                    noteView.PlayMiss(NoteVelocity(result.NoteIndex));
                }
            }

            if (result.IsHit)
            {
                PlayFeedback(hitFeedback, feedbackPosition);
            }

            PlayFeedback(FeedbackFor(result.Judgement), feedbackPosition);
        }

        private Quaternion NoteRotationFor(InputToken token)
        {
            if (!spec.TryGetNoteRotation(token, out var rotation) && _warnedUnmappedTokenIds.Add(token.Id))
            {
                Debug.LogWarning($"{nameof(RhythmVisualDriver)} on '{name}': {token} has no direction in the visual spec — its notes keep the sprite's default facing.", this);
            }

            return rotation;
        }

        // Travel time of a note: 0 = spawned, 1 = its hit time.
        private float TravelProgressOf(RhythmSequenceRunner runner, int noteIndex)
        {
            var travelDuration = spec.TravelDuration;
            var hitTime = runner.Definition.LeadIn + runner.Definition.Notes[noteIndex].time;
            return travelDuration > 0f ? 1f - (hitTime - runner.ElapsedTime) / travelDuration : 1f;
        }

        // The note's current velocity, so its motion carries on unbroken
        // once it's judged.
        private Vector3 NoteVelocity(int noteIndex)
        {
            var travelDuration = spec.TravelDuration;
            if (travelDuration <= 0f)
            {
                return Vector3.zero;
            }

            var speed = _boundRunner != null ? spec.TravelSpeedAt(TravelProgressOf(_boundRunner, noteIndex)) : 1f;
            return (targetPoint.position - spawnPoint.position) / travelDuration * speed;
        }

        private MMF_Player FeedbackFor(RhythmJudgement judgement)
        {
            switch (judgement)
            {
                case RhythmJudgement.Perfect:
                    return perfectFeedback;
                case RhythmJudgement.Good:
                    return goodFeedback;
                case RhythmJudgement.Ok:
                    return okFeedback;
                default:
                    return missFeedback;
            }
        }

        // Slides in / out through its SlideInPanel when it has one; otherwise just toggles.
        private void SetBackgroundVisible(bool visible, bool instant = false)
        {
            if (background == null)
            {
                return;
            }

            if (background.TryGetComponent<SlideInPanel>(out var panel))
            {
                panel.SetVisible(visible, instant);
            }
            else
            {
                background.SetActive(visible);
            }
        }

        private void PlayFeedback(MMF_Player feedback, Vector3 position)
        {
            if (feedback != null)
            {
                feedback.ForceTimescaleMode = _useUnscaledTime;
                feedback.ForcedTimescaleMode = TimescaleModes.Unscaled;
                feedback.PlayFeedbacks(position);
            }
        }
    }
}
