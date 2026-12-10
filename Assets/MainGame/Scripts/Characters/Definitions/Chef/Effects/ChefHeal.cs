using System;
using GARA.SkillCards.InputSets;
using UnityEngine;

namespace GARA.Characters.Chef
{
    // Heals each target for heal (+ the Chef's Cooking Master) and adds Satiety
    // to it (see MasterchefPassive).
    [Serializable]
    public class ChefHeal : ChefEffect
    {
        [Min(0)]
        public int heal = 5;

        [Min(0)]
        public int satiety;

        public override void ApplyEffect(in SkillEffectContext context)
        {
            var amount = heal + MasterchefPassive.CookingMasterOf(context.Self);
            foreach (var target in context.Targets)
            {
                if (target.IsDefeated)
                {
                    continue;
                }

                if (heal > 0)
                {
                    target.Heal(amount);
                }

                MasterchefPassive.AddSatiety(context.Self, target, satiety);
            }
        }
    }
}
