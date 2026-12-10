using System.Collections.Generic;
using GARA.Characters;
using GARA.InputSets;
using GARA.SkillCards.InputSets;
using NaughtyAttributes;
using UnityEngine;

namespace GARA.Characters.Bard
{
    // A song: a fixed list of codes, each a clip set pairing its input set
    // with the clip (atk-1..4) clearing it cues; codes can share a clip. Like
    // the Chef's toss, the Bard's special for its mood plays only where an
    // effect lands: a step with effects, and the finale. Effects are Bard
    // effects (DualEmotionEffect, MoodChangeEffect or a BardEffect). A card
    // can swap in its own finale per mood (e.g. Shared Feelings flying a
    // copy of the Bard's sun or rain cloud to its targets), and its step
    // move per mood (e.g. Feelings Are Ephemeral throwing the old mood's).
    [CreateAssetMenu(menuName = "GARA/Characters/Bard/Song Card", fileName = "SongCard")]
    public class BardSkillCard : LiveInputSetSkillCard
    {
        [Tooltip("Costs-X cards: asks for one code per AP spent, going through the steps in order (and around again).")]
        [SerializeField]
        private bool stepPerXAp;

        [Header("Targets (optional, per mood)")]
        [Tooltip("The pick follows the Bard's mood: Joy Target Mode in Joy, Sadness Target Mode in Sadness, instead of Target Mode.")]
        [SerializeField]
        private bool targetsFollowMood;

        [ShowIf(nameof(targetsFollowMood))]
        [SerializeField]
        private SpecialTargetMode joyTargetMode = SpecialTargetMode.OneFriendly;

        [ShowIf(nameof(targetsFollowMood))]
        [SerializeField]
        private SpecialTargetMode sadnessTargetMode = SpecialTargetMode.OneEnemy;

        [Tooltip("Off: clearing a code plays no bar clip (atk-1..4); only step moves play (e.g. Feelings Are Ephemeral's idle-and-throw).")]
        [SerializeField]
        private bool playsBarClips = true;

        [Header("Step move (optional, per mood)")]
        [Tooltip("Played on a step with effects in Joy (the mood before that step's flip) instead of the Bard's shared joy special. Unset = the shared one.")]
        [SerializeField]
        private AttackAnimationSpec joyStepMove;

        [Tooltip("Played on a step with effects in Sadness (the mood before that step's flip) instead of the Bard's shared sadness special. Unset = the shared one.")]
        [SerializeField]
        private AttackAnimationSpec sadnessStepMove;

        [Header("Finale (optional, per mood)")]
        [Tooltip("Played as the finale in Joy instead of the Bard's shared joy special. Unset = the shared one.")]
        [SerializeField]
        private AttackAnimationSpec joyFinale;

        [Tooltip("Played as the finale in Sadness instead of the Bard's shared sadness special. Unset = the shared one.")]
        [SerializeField]
        private AttackAnimationSpec sadnessFinale;

        // The user of the current use, for its mood.
        [System.NonSerialized]
        private Bard _bard;

        [System.NonSerialized]
        private PassiveRuntimeSet _passives;

        // The mood once every triggered step so far has landed: steps queue,
        // so a later code can finish before an earlier flip lands.
        [System.NonSerialized]
        private Emotion _mood;

        // Every code's move plays out, even when the next is cleared first.
        protected override bool StepsPlayInOrder => true;

        protected override bool CuesClearedClips => playsBarClips;

        // One timer for the whole song: the codes' limits summed.
        protected override bool SharesTimerAcrossSets => true;

        public override SpecialTargetMode TargetModeFor(ICombatTarget user)
        {
            if (!targetsFollowMood)
            {
                return targetMode;
            }

            return MoodSwingPassive.EmotionOf(user) == Emotion.Joy ? joyTargetMode : sadnessTargetMode;
        }

        protected override SkillPerformanceTiering TieringFor(CharacterDefinition actor)
        {
            return actor is Bard bard ? bard.SpecialTiering : SkillPerformanceTiering.Default;
        }

        protected override InputSetScoreModel ScoreModelFor(CharacterDefinition actor)
        {
            return actor is Bard bard ? bard.SpecialScoreModel : InputSetScoreModel.Default;
        }

        protected override InputSetRetryPolicy RetryPolicyFor(CharacterDefinition actor)
        {
            return actor is Bard bard ? bard.SpecialRetryPolicy : InputSetRetryPolicy.Default;
        }

        public override IReadOnlyList<string> StartPosesFor(CharacterDefinition actor)
        {
            return actor is Bard bard ? bard.StartPosesFor(MoodSwingPassive.EmotionOf(_passives)) : null;
        }

        protected override float SetGapFor(CharacterDefinition actor)
        {
            return actor is Bard bard ? bard.SetGap : 0f;
        }

        protected override float SetClearedTimeRefillFor(CharacterDefinition actor)
        {
            return actor is Bard bard ? bard.SetClearedTimeRefill : 0f;
        }

        protected override InputSetCardStep[] StepsFor(ISkillInputHost host)
        {
            _bard = host.Actor as Bard;
            _passives = host.Passives;
            _mood = MoodSwingPassive.EmotionOf(_passives);
            var authored = base.StepsFor(host);
            if (!stepPerXAp || !costsX || authored.Length == 0)
            {
                return authored;
            }

            var steps = new InputSetCardStep[Mathf.Max(1, host.XAp)];
            for (var i = 0; i < steps.Length; i++)
            {
                steps[i] = authored[i % authored.Length];
            }

            return steps;
        }

        protected override AttackAnimationSpec MoveFor(int index)
        {
            var effects = Steps[index].effects;
            if (effects == null || effects.Length == 0)
            {
                return null;
            }

            var own = _mood == Emotion.Joy ? joyStepMove : sadnessStepMove;
            return own != null ? own : CurrentSpecial();
        }

        protected override void OnStepTriggered(int index, IReadOnlyList<ISkillEffect> triggered)
        {
            foreach (var effect in triggered)
            {
                if (effect is MoodChangeEffect moodChange)
                {
                    _mood = MoodSwingPassive.After(_mood, moodChange.change);
                }
            }
        }

        // Read at the finale, so it follows the mood after every step.
        protected override AttackAnimationSpec FinaleMove()
        {
            var own = _mood == Emotion.Joy ? joyFinale : sadnessFinale;
            return own != null ? own : CurrentSpecial();
        }

        private AttackAnimationSpec CurrentSpecial()
        {
            return _bard != null ? _bard.SpecialFor(_mood) : null;
        }

        protected override void OnValidate()
        {
            base.OnValidate();
            if (stepPerXAp && !costsX)
            {
                Debug.LogWarning($"{name}: Step Per X AP is on but the card doesn't cost X.", this);
            }

            for (var s = 0; s < AuthoredSteps.Count; s++)
            {
                if (AuthoredSteps[s].clipSet == null)
                {
                    Debug.LogWarning($"{name}: step {s + 1} has no code (Clip Set).", this);
                }

                WarnIfNotBardEffect(AuthoredSteps[s].effects, $"step {s + 1}");
            }

            WarnIfNotBardEffect(finaleEffects, "finale");
        }

        private void WarnIfNotBardEffect(InputSetStepEffect[] effects, string where)
        {
            if (effects == null)
            {
                return;
            }

            foreach (var effect in effects)
            {
                if (effect != null && !(effect is DualEmotionEffect) && !(effect is MoodChangeEffect) && !(effect is BardEffect))
                {
                    Debug.LogWarning($"{name}: {where} has a {effect.GetType().Name} — Bard effects should be DualEmotionEffect, MoodChangeEffect or a BardEffect.", this);
                }
            }
        }
    }
}
