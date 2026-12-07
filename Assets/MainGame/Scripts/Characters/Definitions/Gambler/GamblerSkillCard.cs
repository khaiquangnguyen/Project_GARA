using System;
using GARA.Characters;
using NaughtyAttributes;
using UnityEngine;

namespace GARA.Characters.Gambler
{
    // Deals a hand (an IHandGame), then the player decides: take another
    // press or stand. The final hand gates which effects land on the card's
    // move (animationSpec).
    [CreateAssetMenu(menuName = "GARA/Characters/Gambler/Gamble Card", fileName = "GambleCard")]
    public class GamblerSkillCard : SkillCardDefinition
    {
        private const string GambleGroup = "Gamble";

        [BoxGroup(GambleGroup)]
        [SerializeReference]
        [SubclassPicker]
        public GamblingGame game;

        [Tooltip("Gated on the final hand; the triggered ones apply on the move's hit. None triggered = the move doesn't play.")]
        [SerializeReference]
        [SubclassPicker]
        public GambleEffect[] rollEffects = Array.Empty<GambleEffect>();

        [Tooltip("Seconds the timer bar takes to drain; alternating A/D puts some back.")]
        [BoxGroup(GambleGroup)]
        [Min(0.1f)]
        public float decisionSeconds = 5f;

        [Tooltip("Each press refills the timer bar, so the player always has the full time for the next one.")]
        [BoxGroup(GambleGroup)]
        public bool refillTimerOnPress;

        [Tooltip("What taking another press is called on the prompt (Hit, Throw, Pull...).")]
        [BoxGroup(GambleGroup)]
        public string moreLabel = "More";

        [Tooltip("Coins banked for the Slot Machine passive when this card resolves.")]
        [Min(0)]
        public int coinsEarned = 1;

        [Tooltip("Show the hand on GambleOutcomeView and hold the Gambler's reveal pause before striking.")]
        public bool showOutcome = true;

        protected override bool HasCardEffects => false;

        protected override bool HasPerfectEffects => false;

        public override ISkillInputSession CreateInputSession(ISkillInputHost host)
        {
            return new GambleHandLiveSkillInputSession(DecisionFor(host), this, TieringOf(host), RevealSecondsOf(host));
        }

        // How many times the move plays for this hand; 0 = it doesn't.
        public virtual int StrikesFor(GambleOutcome outcome)
        {
            return 1;
        }

        public virtual float SecondsBetweenStrikes => 0f;

        internal GambleDecision DecisionFor(ISkillInputHost host)
        {
            var input = host.Actor is Gambler gambler ? gambler.DecisionInput : new GambleDecisionInput();
            return new GambleDecision(input, host.CoroutineRunner, host.IsPlayerControlled, this, () => host.IsPerforming);
        }

        protected static SkillPerformanceTiering TieringOf(ISkillInputHost host)
        {
            return host.Actor is Gambler gambler ? gambler.SpecialTiering : SkillPerformanceTiering.Default;
        }

        protected static float RevealSecondsOf(ISkillInputHost host)
        {
            return host.Actor is Gambler gambler ? gambler.OutcomeRevealSeconds : 0f;
        }

        protected virtual void OnValidate()
        {
            if (game == null)
            {
                Debug.LogWarning($"{name}: GamblerSkillCard has no gambling game.", this);
            }

            if (rollEffects.Length == 0)
            {
                Debug.LogWarning($"{name}: GamblerSkillCard has no roll effects — it never plays.", this);
            }

            if (game == null)
            {
                return;
            }

            if (GetType() == typeof(GamblerSkillCard) && !(game is IHandGame))
            {
                Debug.LogWarning($"{name}: GamblerSkillCard needs an {nameof(IHandGame)} game.", this);
            }

            foreach (var effect in rollEffects)
            {
                if (effect != null && !effect.OutcomeType.IsAssignableFrom(game.OutcomeType))
                {
                    Debug.LogWarning($"{name}: {effect.GetType().Name} reads {effect.OutcomeType.Name}, but {game.GetType().Name} rolls {game.OutcomeType.Name} — it never triggers.", this);
                }
            }
        }
    }
}
