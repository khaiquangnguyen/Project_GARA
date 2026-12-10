using System.Collections.Generic;
using GARA.Characters;
using GARA.InputSets;
using GARA.SkillCards.InputSets;
using UnityEngine;

namespace GARA.Characters.Bard
{
    // A song: a fixed list of codes, each a clip set pairing its input set
    // with the clip (atk-1..4) clearing it cues; codes can share a clip. Like
    // the Chef's toss, the Bard's special for its mood plays only where an
    // effect lands: a step with effects, and the finale. Effects are Bard
    // effects (DualEmotionEffect, MoodChangeEffect or a BardEffect). A card
    // can swap in its own finale per mood (e.g. Shared Feelings flying a
    // copy of the Bard's sun or rain cloud to its targets).
    [CreateAssetMenu(menuName = "GARA/Characters/Bard/Song Card", fileName = "SongCard")]
    public class BardSkillCard : LiveInputSetSkillCard
    {
        [Tooltip("Costs-X cards: asks for one code per AP spent, going through the steps in order (and around again).")]
        [SerializeField]
        private bool stepPerXAp;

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

        // Every code's move plays out, even when the next is cleared first.
        protected override bool StepsPlayInOrder => true;

        // One timer for the whole song: the codes' limits summed.
        protected override bool SharesTimerAcrossSets => true;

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
            return effects != null && effects.Length > 0 ? CurrentSpecial() : null;
        }

        // Read at the finale, so it follows the mood the Bard is in then.
        protected override AttackAnimationSpec FinaleMove()
        {
            var own = MoodSwingPassive.EmotionOf(_passives) == Emotion.Joy ? joyFinale : sadnessFinale;
            return own != null ? own : CurrentSpecial();
        }

        private AttackAnimationSpec CurrentSpecial()
        {
            return _bard != null ? _bard.SpecialFor(MoodSwingPassive.EmotionOf(_passives)) : null;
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
