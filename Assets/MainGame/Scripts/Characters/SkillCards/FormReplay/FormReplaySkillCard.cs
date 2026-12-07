using UnityEngine;

namespace GARA.Characters
{
    // A copy of another character's skill card, played in that character's
    // form (its prefab performs the source card's own state).
    // Built at runtime (see Create), never authored; effects apply as the
    // user of this card.
    public class FormReplaySkillCard : SkillCardDefinition
    {
        [SerializeField] private SkillCardDefinition sourceCard;
        [SerializeField] private CharacterDefinition form;
        [SerializeField] private FormReplayMode mode;
        [SerializeField] private bool oneTimeUse;
        [SerializeField] private bool playsByQte;

        public SkillCardDefinition SourceCard => sourceCard;
        public CharacterDefinition Form => form;
        public FormReplayMode Mode => mode;

        public override bool IsOneTimeUse => oneTimeUse;

        // Played as a QTE run over the source's steps (the Mimic's copies of
        // enemy cards).
        public bool PlaysByQte => playsByQte;

        public override bool ImpactOnEveryHit => sourceCard != null && sourceCard.ImpactOnEveryHit;

        // Null when form has no state playing sourceCard.
        public static FormReplaySkillCard Create(SkillCardDefinition sourceCard, CharacterDefinition form, FormReplayMode mode, bool oneTimeUse, bool playsByQte = false)
        {
            if (sourceCard == null || form == null || form.FindSkillCardState(sourceCard) == null)
            {
                return null;
            }

            var card = CreateInstance<FormReplaySkillCard>();
            card.hideFlags = HideFlags.DontSave;
            card.name = $"Replay_{sourceCard.name}";
            card.sourceCard = sourceCard;
            card.form = form;
            card.mode = mode;
            card.oneTimeUse = oneTimeUse;
            card.playsByQte = playsByQte;

            card.cardId = $"replay_{sourceCard.cardId}";
            card.displayName = oneTimeUse ? $"Replay: {sourceCard.displayName}" : sourceCard.displayName;
            card.description = sourceCard.description;
            card.icon = sourceCard.icon != null ? sourceCard.icon : form.portrait;
            card.targetMode = sourceCard.targetMode;
            card.multiTargetCount = sourceCard.multiTargetCount;
            card.stepTargeting = sourceCard.stepTargeting;
            card.teleportBetweenSteps = sourceCard.teleportBetweenSteps;
            card.alliesJoinFinale = sourceCard.alliesJoinFinale;
            card.allyDanceDuration = sourceCard.allyDanceDuration;
            card.finaleTargeting = sourceCard.finaleTargeting;
            card.positionMode = sourceCard.positionMode;
            card.finalePositionMode = sourceCard.finalePositionMode;
            card.effects = sourceCard.effects;
            card.perfectEffects = sourceCard.perfectEffects;
            card.endDelay = sourceCard.endDelay;
            card.finaleDelay = sourceCard.finaleDelay;
            card.animationSpec = sourceCard.animationSpec;
            return card;
        }

        public override ISkillInputSession CreateInputSession(ISkillInputHost host)
        {
            return playsByQte
                ? host.CreateQteStepsSession(sourceCard.PerfectSteps())
                : sourceCard.CreateInputSession(host);
        }
    }
}
