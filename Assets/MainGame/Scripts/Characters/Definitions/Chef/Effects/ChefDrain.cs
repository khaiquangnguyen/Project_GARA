using System;
using GARA.SkillCards.InputSets;
using UnityEngine;

namespace GARA.Characters.Chef
{
    // Drains the foes among the targets and feeds it to the allies among
    // them: each foe takes damage, each ally heals heal (both + the Chef's
    // Cooking Master). Meant for a two-stage card (a foe, then an ally).
    [Serializable]
    public class ChefDrain : ChefEffect
    {
        [Min(0)]
        public int damage = 10;

        [Min(0)]
        public int heal = 10;

        public override void ApplyEffect(in SkillEffectContext context)
        {
            var self = context.Self;
            var cookingMaster = MasterchefPassive.CookingMasterOf(self);
            foreach (var target in context.Targets)
            {
                if (target.IsDefeated || self == null)
                {
                    continue;
                }

                if (target.Faction != self.Faction)
                {
                    if (damage > 0)
                    {
                        target.ApplyDamage(damage + cookingMaster);
                    }
                }
                else if (heal > 0)
                {
                    target.Heal(heal + cookingMaster);
                }
            }
        }
    }
}
