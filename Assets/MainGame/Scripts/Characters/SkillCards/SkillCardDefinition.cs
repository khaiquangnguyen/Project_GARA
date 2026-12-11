using System;
using System.Collections.Generic;
using NaughtyAttributes;
using UnityEngine;
using UnityEngine.Serialization;

namespace GARA.Characters
{
    // Authored asset for one skill card: what it costs, what input minigame
    // gates it, and what effects it resolves once that minigame finishes.
    // The character state that plays it references the card
    // (CharacterState.SkillCard) — using the card means playing that state,
    // and the state owns timing, animation and on-hit. A card no state on
    // the character references is dropped from any combat loadout (see
    // CharacterDefinition.ResolveCombatLoadout). Used
    // as-is, a card has no minigame — it completes instantly with a
    // full-score performance and the state does the rest. Subclasses (per
    // input-system) override CreateInputSession to gate it behind one.
    [CreateAssetMenu(menuName = "GARA/Skill Cards/Skill Card", fileName = "SkillCard")]
    public class SkillCardDefinition : ScriptableObject
    {
        public string cardId;

        public string displayName;

        [TextArea]
        public string description;

        public Sprite icon;

        public SpecialTargetMode targetMode;

        [Tooltip("How many targets a Multi* mode hits. With repeat, the same character can take several of these; without, it's capped at how many in the pool are still alive.")]
        [ShowIf(nameof(IsMultiTarget))]
        [Min(1)]
        public int multiTargetCount = 2;

        [Tooltip("After picking from targetMode, the player picks again from secondTargetMode (e.g. a foe, then an ally). The card gets both picks, the first stage's first; effects tell them apart by side.")]
        public bool picksSecondTargets;

        [Tooltip("The second pick stage's mode. A Multi* mode picks multiTargetCount here too.")]
        [ShowIf(nameof(picksSecondTargets))]
        public SpecialTargetMode secondTargetMode = SpecialTargetMode.OneFriendly;

        [Tooltip("Live cards: which picks each step hits. The finale is set separately (finaleTargeting).")]
        [ShowIf(nameof(HasSeveralTargets))]
        [FormerlySerializedAs("stepsTakeTurnsAmongTargets")]
        public StepTargeting stepTargeting;

        [Tooltip("Random Living Pick: how many different living picks each step hits (fewer if fewer are alive).")]
        [ShowIf(nameof(PicksRandomPerStep))]
        [Min(1)]
        public int randomPicksPerStep = 1;

        [Tooltip("Live cards: which picks the finale hits.")]
        [ShowIf(nameof(HasSeveralTargets))]
        [FormerlySerializedAs("finaleHitsOneRandomPick")]
        public FinaleTargeting finaleTargeting;

        [Tooltip("Live cards: the user's allies step off stage for the card, then come back for the finale and dance along (a random clip each, until real dance clips exist).")]
        [BoxGroup(FinaleGroup)]
        [ShowIf(nameof(IsLive))]
        public bool alliesJoinFinale;

        [Tooltip("Seconds from the finale starting that the returning allies dance (random clips back to back), cut off when it runs out.")]
        [BoxGroup(FinaleGroup)]
        [ShowIf(nameof(alliesJoinFinale))]
        [Min(0f)]
        public float allyDanceDuration = 1f;

        [Tooltip("Live cards: the bar (0-based) at whose start the allies come back and dance, until the card ends, instead of only for the finale. -1: the finale (allyDanceDuration).")]
        [BoxGroup(FinaleGroup)]
        [ShowIf(nameof(alliesJoinFinale))]
        [Min(-1)]
        public int allyDanceFromBar = -1;

        [Tooltip("Beats (at the character's bpm) after allyDanceFromBar's bar is up (the bar before it done) that the allies come back on stage.")]
        [BoxGroup(FinaleGroup)]
        [ShowIf(nameof(alliesJoinFinale))]
        [Min(0f)]
        [FormerlySerializedAs("allyDanceDelay")]
        public float allyDanceDelayBeats;

        [Tooltip("Live rhythm cards: the user plays one of its clips named after beatClip, picked at random, on each note's beat. This is animation only; the bar's own move still lands after the bar. Bars of one note with a move of their own are left alone, since that move already plays on the note.")]
        [ShowIf(nameof(IsLive))]
        public bool movesOnBeats;

        [Tooltip("What the beat clips' names contain (e.g. \"atk\").")]
        [ShowIf(nameof(movesOnBeats))]
        public string beatClip = "atk";

        [Tooltip("Live cards: each step snaps in front of its target instead of walking there — for steps too fast to walk between.")]
        [ShowIf(nameof(IsLive))]
        public bool teleportBetweenSteps;

        private bool IsMultiTarget => targetMode.IsMulti();

        private bool HasSeveralTargets => targetMode.IsMulti() || targetMode.IsAll() || picksSecondTargets;

        private bool PicksRandomPerStep => HasSeveralTargets && stepTargeting == StepTargeting.RandomLivingPick;

        public int apCost;

        [Tooltip("Costs X: playing it spends all of the user's AP (at least 1, and at least apCost), and the card scales with the AP spent (see ISkillInputHost.XAp).")]
        public bool costsX;

        // The least AP the user needs to play it.
        public int MinApToPlay => costsX ? Mathf.Max(1, apCost) : apCost;

        // AP playing it would spend out of availableAp.
        public int ApToSpend(int availableAp) => costsX ? availableAp : apCost;

        [Tooltip("MoveInFrontOfEnemy stands at animationSpec's range; StayAtOriginalPosition returns to the actor's own spot first. On a live card this covers its bars; the finale uses finalePositionMode.")]
        public ActionPositionMode positionMode;

        [ShowIf(nameof(HasCardEffects))]
        [Expandable]
        public SkillEffectDefinition[] effects = Array.Empty<SkillEffectDefinition>();

        public bool refundOnAbort;

        [Tooltip("Plays the moment it's chosen, on its whole target pool (e.g. Self), with no target picking.")]
        public bool skipsTargetSelection;

        [Tooltip("Optional. Once played, this card turns into that one in its user's hand, in the same slot (e.g. Good Cop <-> Bad Cop). The user needs a state for it too; it's left out of the pool while this card is in it.")]
        public SkillCardDefinition turnsInto;

        [Tooltip("Optional. Prefab (EncoreSpotlightEffect at its root) whose beams sweep onto the targets the moment the card is used, flaring on its finale's hit (or when it ends).")]
        public GameObject spotlight;

        [Tooltip("Optional. Prefab (ShadowScreenEffect at its root) that blacks out the stage and silhouettes the user on a lit screen the moment the card is used, until its finale's hit (or it ends).")]
        public GameObject shadowScreen;

        [Tooltip("Optional. Particle prefab looped behind the user, centred on its body, from a live card's first effects landing (once its input is done) until the card resolves, after its finale.")]
        public GameObject performVfx;

        [Tooltip("Seconds the actor holds after the card's last swing before walking back, so the attack doesn't end abruptly.")]
        [Min(0f)]
        public float endDelay = 0.3f;

        [Tooltip("Clip played when the card resolves — a live card's perfect finale. Its range is where MoveInFrontOfEnemy stands.")]
        [BoxGroup(FinaleGroup)]
        [Expandable]
        [Required]
        public AttackAnimationSpec animationSpec;

        [Tooltip("Where a live card's finale plays, regardless of where its bars left the actor. MoveInFrontOfEnemy dashes in to animationSpec's range; StayAtOriginalPosition returns to the actor's own spot first.")]
        [BoxGroup(FinaleGroup)]
        [ShowIf(nameof(IsLive))]
        public ActionPositionMode finalePositionMode;

        [Tooltip("Seconds between the last step's swing finishing and the finale starting, so the actor can reposition or animate first.")]
        [BoxGroup(FinaleGroup)]
        [ShowIf(nameof(IsLive))]
        [Min(0f)]
        public float finaleDelay = 0.5f;

        [Tooltip("Resolved by a live card's perfect finale instead of effects.")]
        [BoxGroup(FinaleGroup)]
        [ShowIf(nameof(HasPerfectEffects))]
        [Expandable]
        public SkillEffectDefinition[] perfectEffects = Array.Empty<SkillEffectDefinition>();

        protected const string FinaleGroup = "Finale";

        public virtual ISkillInputSession CreateInputSession(ISkillInputHost host)
        {
            return new InstantSkillInputSession(new SkillPerformance(1f, SkillPerformanceTier.Perfect, false, null));
        }

        // True when the card plays moves as its input runs and ends on a
        // finale (an ILiveSkillInputSession); shows finalePositionMode.
        protected virtual bool IsLive => false;

        // False when a subclass resolves effects authored elsewhere (e.g. per
        // rhythm bar); hides effects.
        protected virtual bool HasCardEffects => true;

        // False when a subclass authors its own finale effects; hides
        // perfectEffects.
        protected virtual bool HasPerfectEffects => true;

        // True when the card leaves its user's hand once played (e.g. a
        // FormReplaySkillCard).
        public virtual bool IsOneTimeUse => false;

        // What this card turns into once user plays it on targets, or null to
        // stay as it is. Subclasses can make the flip conditional (e.g.
        // Interrogate only on a repeat target).
        public virtual SkillCardDefinition TurnsIntoAfter(ICombatTarget user, IReadOnlyList<ICombatTarget> targets) => turnsInto;

        // Who user picks from with this card now (e.g. the Bard's mood
        // deciding between an ally and a foe); targetMode by default.
        public virtual SpecialTargetMode TargetModeFor(ICombatTarget user) => targetMode;

        // The one character user must pick with this card while it's
        // pickable (e.g. Catch on the stalked foe), or null to pick freely.
        public virtual ICombatTarget GetForcedTarget(ICombatTarget user) => null;

        // False while user can't play the card, beyond AP (e.g. Coins
        // Throw with no coins banked).
        public virtual bool CanUse(ICombatTarget user) => true;

        // Live cards: clips actor strikes (one at random, looping) as the
        // card starts, before anything else plays. Null or empty for none.
        public virtual IReadOnlyList<string> StartPosesFor(CharacterDefinition actor) => null;

        // Live cards: effects landed, ungated, on whatever the card's
        // staging strikes before input (e.g. Field Cooking's cut).
        public virtual IReadOnlyList<ISkillEffect> StagingEffects => Array.Empty<ISkillEffect>();

        // True when every "hit" event of the card's clips lands an impact,
        // whatever the spec's own impactOnEveryHit says.
        public virtual bool ImpactOnEveryHit => false;

        // Highest level a SkillCardMastery pick can raise it to; 1 = none.
        public virtual int MaxLevel => 1;

        // What reaching level adds (level 2 and up), for the level-up pick.
        public virtual string LevelDescription(int level) => string.Empty;

        // This card as QTE steps, for a copy played by QTE (the Mimic's; see
        // QteSteps). By default one step: its move, resolving its effects.
        public virtual QteSteps PerfectSteps()
        {
            var resolved = new List<ISkillEffect>();
            foreach (var effect in effects)
            {
                if (effect != null)
                {
                    resolved.Add(new ResolveSkillEffect(effect));
                }
            }

            var step = new SkillStep(animationSpec, new SkillPerformance(1f, SkillPerformanceTier.Perfect, false, null), resolved, false, 0);
            return new QteSteps(new SkillStep?[] { step }, null);
        }

        // Completes the moment it begins.
        private class InstantSkillInputSession : ISkillInputSession
        {
            private readonly SkillPerformance _performance;

            public InstantSkillInputSession(SkillPerformance performance)
            {
                _performance = performance;
            }

            public void Begin(Action<SkillPerformance> onCompleted)
            {
                onCompleted?.Invoke(_performance);
            }

            public void Abort()
            {
            }
        }
    }
}
