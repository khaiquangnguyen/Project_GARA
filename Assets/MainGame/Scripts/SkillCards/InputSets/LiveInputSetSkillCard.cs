using System;
using System.Collections.Generic;
using GARA.Characters;
using GARA.InputSets;
using NaughtyAttributes;
using Spine.Unity;
using UnityEngine;

namespace GARA.SkillCards.InputSets
{
    // Live input-set card: each step's set plays its move when finished; the
    // finale (animationSpec + finaleEffects) is gated on the whole run.
    // Scoring, tiering and retries come from the character using it.
    public abstract class LiveInputSetSkillCard : SkillCardDefinition
    {
        [SerializeField]
        private InputSetCardStep[] steps = Array.Empty<InputSetCardStep>();

        [Tooltip("Every set's move waits until the run ends (all sets done, or the timer out), then one swing (the first's move) lands all of them at once, each on its own targets; a move with no effects is dropped (setClearedClips covers the sets). Off: each plays the moment its set finishes.")]
        [SerializeField]
        private bool movesWaitForRun;

        [Tooltip("Only feeds the Set Cleared Clips dropdowns below: the user's skeleton.")]
        [SerializeField]
        private SkeletonDataAsset clipSkeleton;

        [Tooltip("Animation only: one of these clips (picked at random, never the same twice in a row) plays on the user each time a set is cleared, while the run goes on. Pick which clips the card uses; one = always that one. A step with a Clip Set plays its own clip instead.")]
        [SpineAnimation(dataField: nameof(clipSkeleton))]
        [SerializeField]
        private string[] setClearedClips = Array.Empty<string>();

        [Tooltip("Seconds for the whole run; 0 = no limit.")]
        [SerializeField]
        [Min(0)]
        private float totalTimeLimit;

        [Tooltip("Gated on the whole run; the triggered ones apply on the finale's hit. None triggered = no finale.")]
        [BoxGroup(FinaleGroup)]
        [SerializeReference]
        [SubclassPicker]
        public InputSetStepEffect[] finaleEffects = Array.Empty<InputSetStepEffect>();

        [Tooltip("Landed ungated on whatever the card's staging strikes before input (e.g. Field Cooking's cut on the foe); the steps' effects still land after input, on their own targets.")]
        [SerializeReference]
        [SubclassPicker]
        public InputSetStepEffect[] stagingEffects = Array.Empty<InputSetStepEffect>();

        [NonSerialized]
        private InputSetCollectionDefinition _collection;

        // The steps of the current (or last) use; null until first used.
        [NonSerialized]
        private InputSetCardStep[] _runtimeSteps;

        // The set collection of the current (or last) use.
        public InputSetCollectionDefinition Collection => _collection;
        public IReadOnlyList<InputSetCardStep> Steps => _runtimeSteps ?? steps;

        // The steps as authored, whatever a use built from them.
        public IReadOnlyList<InputSetCardStep> AuthoredSteps => steps;
        public IReadOnlyList<string> SetClearedClips => setClearedClips;

        protected override bool IsLive => true;

        public override IReadOnlyList<ISkillEffect> StagingEffects => stagingEffects;

        protected override bool HasCardEffects => false;

        protected override bool HasPerfectEffects => false;

        public AttackAnimationSpec OpeningMove
        {
            get
            {
                for (var i = 0; i < Steps.Count; i++)
                {
                    var move = MoveFor(i);
                    if (move != null)
                    {
                        return move;
                    }
                }

                return null;
            }
        }

        // True: each step's move waits for the last one's to finish instead
        // of cutting it off.
        protected virtual bool StepsPlayInOrder => false;

        // False: clearing a set cues no clip; only step moves play.
        protected internal virtual bool CuesClearedClips => true;

        protected abstract SkillPerformanceTiering TieringFor(CharacterDefinition actor);

        protected abstract InputSetScoreModel ScoreModelFor(CharacterDefinition actor);

        protected abstract InputSetRetryPolicy RetryPolicyFor(CharacterDefinition actor);

        // The move step index plays when its set finishes; null = none.
        protected internal virtual AttackAnimationSpec MoveFor(int index)
        {
            return Steps[index].move;
        }

        // A step's set finished with these effects triggered; called after
        // its MoveFor, before they land (e.g. to track a pending mood flip).
        protected internal virtual void OnStepTriggered(int index, IReadOnlyList<ISkillEffect> triggered)
        {
        }

        // The finale's move instead of animationSpec; null = animationSpec.
        protected internal virtual AttackAnimationSpec FinaleMove()
        {
            return null;
        }

        // The steps one use asks for, e.g. one per AP spent.
        protected virtual InputSetCardStep[] StepsFor(ISkillInputHost host)
        {
            return steps;
        }

        // Seconds between one set finishing and the next starting.
        protected virtual float SetGapFor(CharacterDefinition actor)
        {
            return 0f;
        }

        // True: one timer for the whole run, the sets' own limits summed into
        // it (unless Total Time Limit is set), instead of a timer per set.
        protected virtual bool SharesTimerAcrossSets => false;

        // Fraction of the total time limit a cleared set gives back.
        protected virtual float SetClearedTimeRefillFor(CharacterDefinition actor)
        {
            return 0f;
        }

        public override ISkillInputSession CreateInputSession(ISkillInputHost host)
        {
            if (_collection != null)
            {
                Destroy(_collection);
            }

            _runtimeSteps = StepsFor(host);
            var sets = Array.ConvertAll(_runtimeSteps, step => step.Set);
            var timeLimit = totalTimeLimit;
            if (SharesTimerAcrossSets)
            {
                var summed = 0f;
                for (var i = 0; i < sets.Length; i++)
                {
                    summed += Mathf.Max(0f, sets[i].timeLimit);
                    sets[i].timeLimit = 0f;
                }

                if (timeLimit <= 0f)
                {
                    timeLimit = summed;
                }
            }

            _collection = InputSetCollectionDefinition.CreateRuntime(sets, timeLimit, RetryPolicyFor(host.Actor), SetGapFor(host.Actor), SetClearedTimeRefillFor(host.Actor));
            var player = host.GetDriver<InputSetCollectionPlayer>();
            // Held moves arrive together at the end, so they have to queue.
            return StepsPlayInOrder || movesWaitForRun
                ? new SequentialInputSetLiveSkillInputSession(player, this, FinaleEffectsFor(host), TieringFor(host.Actor), ScoreModelFor(host.Actor), movesWaitForRun)
                : new InputSetLiveSkillInputSession(player, this, FinaleEffectsFor(host), TieringFor(host.Actor), ScoreModelFor(host.Actor), false);
        }

        // The finale effects this use runs, e.g. plus its user's card-level
        // upgrades.
        protected virtual InputSetStepEffect[] FinaleEffectsFor(ISkillInputHost host)
        {
            return finaleEffects;
        }

        // Report covers one step's set or the whole run.
        protected internal virtual SkillPerformance BuildPerformance(InputSetCompletionReport report, SkillPerformanceTiering tiering, InputSetScoreModel scoreModel)
        {
            var score = scoreModel.Evaluate(report);
            var tier = report.WasAborted ? SkillPerformanceTier.Miss : tiering.Evaluate(score);
            return new SkillPerformance(score, tier, report.WasAborted, report);
        }

        protected virtual void OnValidate()
        {
            if (steps.Length == 0)
            {
                Debug.LogWarning($"{name}: LiveInputSetSkillCard has no steps.", this);
            }

            var skeletonData = clipSkeleton != null ? clipSkeleton.GetSkeletonData(true) : null;
            if (skeletonData != null)
            {
                foreach (var clip in setClearedClips)
                {
                    if (!string.IsNullOrEmpty(clip) && skeletonData.FindAnimation(clip) == null)
                    {
                        Debug.LogWarning($"{name}: set-cleared clip '{clip}' isn't on {clipSkeleton.name}.", this);
                    }
                }
            }

            for (var s = 0; s < steps.Length; s++)
            {
                var inputs = steps[s].Set.inputs;
                if (inputs == null || inputs.Length == 0)
                {
                    Debug.LogWarning($"{name}: step {s + 1} has no inputs.", this);
                }

                var hasEffects = steps[s].effects != null && steps[s].effects.Length > 0;
                if (steps[s].move == null && hasEffects)
                {
                    Debug.LogWarning($"{name}: step {s + 1} has effects but no move — they never resolve.", this);
                }
            }
        }
    }
}
