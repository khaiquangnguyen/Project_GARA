using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GARA.Characters.Mimic
{
    // Mimic passive: copies its opponents' skills at battle start as its
    // hand (played by QTE). Each copy leaves it in that card's form until its
    // next card: friendly form if the form's character fights on its side,
    // foe form otherwise. Disguised, it may draw cards aimed at the side it
    // poses as (see StatusEffectInstance.Form).
    [CreateAssetMenu(menuName = "GARA/Characters/Passives/Aspiring Actor", fileName = "AspiringActorPassive")]
    public class AspiringActorPassive : PassiveDefinition<AspiringActorState>
    {
        [Tooltip("Most skills copied; the hand shows up to 6.")]
        [Min(1)]
        [SerializeField] private int maxCopies = 6;

        [Tooltip("Chance a card aimed at a friendly of whoever it poses as picks the Mimic instead.")]
        [Range(0f, 1f)]
        [SerializeField] private float redirectChance = 0.3f;

        protected override void OnBattleStarted(in PassiveContext context, AspiringActorState state)
        {
            var seen = new HashSet<SkillCardDefinition>();
            foreach (var opponent in context.Battle.Enemies)
            {
                if (opponent.IsDefeated || opponent.Definition == null)
                {
                    continue;
                }

                foreach (var card in opponent.SkillCards)
                {
                    if (state.copies.Count >= maxCopies)
                    {
                        return;
                    }

                    // Never a copy of a copy.
                    if (card == null || card is FormReplaySkillCard || !seen.Add(card))
                    {
                        continue;
                    }

                    var copy = FormReplaySkillCard.Create(card, opponent.Definition, FormReplayMode.AssumeForm, oneTimeUse: false, playsByQte: true);
                    if (copy != null)
                    {
                        state.copies.Add(copy);
                        context.Self.AddSkillCard(copy);
                    }
                }
            }
        }

        protected override void OnSkillCardResolved(in PassiveContext context, AspiringActorState state)
        {
            var self = context.Self;
            if (context.Card == null || self == null || self.IsDefeated)
            {
                return;
            }

            // Its own cards drop the disguise.
            self.TakeStatuses(IsForm);
            if (!(context.Card is FormReplaySkillCard replay) || replay.Form == null)
            {
                return;
            }

            var form = replay.Form;
            var friendly = context.Battle.Allies.Any(ally => !ally.IsDefeated && ally.Definition == form);
            self.ApplyStatus(StatusEffectInstance.Form(!friendly, redirectChance, passiveId));
        }

        private static bool IsForm(StatusEffectInstance status)
        {
            return status.kind is StatusEffectKind.FriendlyForm or StatusEffectKind.FoeForm;
        }
    }
}
