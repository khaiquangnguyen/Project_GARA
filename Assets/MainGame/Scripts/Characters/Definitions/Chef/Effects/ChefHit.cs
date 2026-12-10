using System;
using GARA.SkillCards.InputSets;
using UnityEngine;

namespace GARA.Characters.Chef
{
    // Hits each target for damage (+ the Chef's Cooking Master) and adds
    // Satiety to it (see MasterchefPassive).
    [Serializable]
    public class ChefHit : ChefEffect
    {
        [Min(0)]
        public int damage = 2;

        [Min(0)]
        public int satiety;

        public override void ApplyEffect(in SkillEffectContext context)
        {
            var amount = damage + MasterchefPassive.CookingMasterOf(context.Self);
            foreach (var target in context.Targets)
            {
                if (target.IsDefeated)
                {
                    continue;
                }

                if (damage > 0)
                {
                    target.ApplyDamage(amount);
                }

                MasterchefPassive.AddSatiety(context.Self, target, satiety);
            }
        }
    }
}
