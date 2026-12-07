using System;

namespace GARA.Characters.Filmmaker
{
    // Each target replays, on its next turn, the last card it aimed at the
    // Filmmaker, on the Filmmaker.
    [Serializable]
    public class ActAgainOnSelf : FilmmakerEffect
    {
        public override void ApplyEffect(in SkillEffectContext context)
        {
            foreach (var target in context.Targets)
            {
                var card = context.Battle.CardHistory.LastCardOn(target, context.Self);
                if (card != null)
                {
                    target.ApplyStatus(StatusEffectInstance.ActAgain(card, context.Self, "act_again"));
                }
            }
        }
    }
}
