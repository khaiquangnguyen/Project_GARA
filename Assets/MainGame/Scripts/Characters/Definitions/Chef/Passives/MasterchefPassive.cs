using UnityEngine;

namespace GARA.Characters.Chef
{
    // Chef passive: the Chef's dishes add Satiety (a status) to whoever they
    // feed. At max Satiety an ally turns Well Fed, a foe falls into a Food
    // Coma, and the Chef gains 1 Cooking Master: a bonus to its damage and
    // heals.
    [CreateAssetMenu(menuName = "GARA/Characters/Passives/Masterchef", fileName = "MasterchefPassive")]
    public class MasterchefPassive : PassiveDefinition<MasterchefState>
    {
        [Tooltip("Satiety that feeds a character.")]
        [Min(1)]
        [SerializeField] private int maxSatiety = 6;

        [Header("Well Fed (ally)")]
        [Tooltip("Stacks (turns of the ally's own); it heals at the start of each.")]
        [Min(1)]
        [SerializeField] private int wellFedStacks = 2;

        [Tooltip("Plus the Chef's Cooking Master.")]
        [Min(1)]
        [SerializeField] private int wellFedHealPerTurn = 10;

        [Header("Food Coma (foe)")]
        [Tooltip("Turns of the foe's own it can't be healed.")]
        [Min(1)]
        [SerializeField] private int foodComaTurns = 2;

        [Header("Cooking Master (Chef)")]
        [Tooltip("Added to each of the Chef's hits and heals, per stack.")]
        [Min(0)]
        [SerializeField] private int cookingMasterBonus = 2;

        public int MaxSatiety => maxSatiety;

        // Bonus to every hit and heal from self; 0 without Cooking Master.
        public static int CookingMasterOf(ICombatTarget self)
        {
            return TryFind(self, out var masterchef)
                ? self.StacksOf(StatusEffectKind.CookingMaster) * masterchef.cookingMasterBonus
                : 0;
        }

        // No-op when self has no Masterchef passive.
        public static void AddSatiety(ICombatTarget self, ICombatTarget target, int amount)
        {
            if (amount > 0 && TryFind(self, out var masterchef))
            {
                masterchef.Fill(self, target, amount);
            }
        }

        private void Fill(ICombatTarget self, ICombatTarget target, int amount)
        {
            if (target == null || target.IsDefeated)
            {
                return;
            }

            target.ApplyStatus(StatusEffectInstance.Counter(StatusEffectKind.Satiety, amount, passiveId));
            if (target.StacksOf(StatusEffectKind.Satiety) < maxSatiety)
            {
                return;
            }

            var wellFedHeal = wellFedHealPerTurn + CookingMasterOf(self);
            target.SpendStacks(StatusEffectKind.Satiety, int.MaxValue);
            target.ApplyStatus(target.Faction == self.Faction
                ? new StatusEffectInstance(StatusEffectKind.WellFed, wellFedStacks, passiveId) { healPerTurn = wellFedHeal }
                : new StatusEffectInstance(StatusEffectKind.FoodComa, foodComaTurns, passiveId) { blocksHealing = true });
            self.ApplyStatus(StatusEffectInstance.Counter(StatusEffectKind.CookingMaster, 1, passiveId));
        }

        protected override void OnSkillCardResolved(in PassiveContext context, MasterchefState state)
        {
        }

        private static bool TryFind(ICombatTarget character, out MasterchefPassive masterchef)
        {
            var passives = character?.Passives;
            if (passives != null)
            {
                foreach (var passive in passives.Passives)
                {
                    if (passive is MasterchefPassive found)
                    {
                        masterchef = found;
                        return true;
                    }
                }
            }

            masterchef = null;
            return false;
        }
    }
}
