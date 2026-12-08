using UnityEngine;

namespace GARA.Characters.Chef
{
    // Chef passive: the Chef's cards add Satiety to whoever they feed (see
    // ChefHit, ChefHeal). At max Satiety the character is fed: an ally gets
    // Well Fed (heals each turn), a foe falls into a Food Coma (can't be
    // healed), and the Chef gains 1 Proficiency for the rest of the battle:
    // +1 to every hit and heal from the Chef, Well Fed included.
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

        [Tooltip("Plus the Chef's Proficiency.")]
        [Min(1)]
        [SerializeField] private int wellFedHealPerTurn = 5;

        [Header("Food Coma (foe)")]
        [Tooltip("Turns of the foe's own it can't be healed.")]
        [Min(1)]
        [SerializeField] private int foodComaTurns = 2;

        public int MaxSatiety => maxSatiety;

        // 0 when self has no Masterchef passive.
        public static int ProficiencyOf(ICombatTarget self)
        {
            return TryFind(self, out _, out var state) ? state.Proficiency : 0;
        }

        // No-op when self has no Masterchef passive.
        public static void AddSatiety(ICombatTarget self, ICombatTarget target, int amount)
        {
            if (amount > 0 && TryFind(self, out var masterchef, out var state))
            {
                masterchef.Fill(self, target, amount, state);
            }
        }

        private void Fill(ICombatTarget self, ICombatTarget target, int amount, MasterchefState state)
        {
            if (target == null || target.IsDefeated)
            {
                return;
            }

            var satiety = state.AddSatiety(target, amount);
            Debug.Log($"[{nameof(MasterchefPassive)}] satiety {Mathf.Min(satiety, maxSatiety)}/{maxSatiety}.");
            if (satiety < maxSatiety)
            {
                return;
            }

            var wellFedHeal = wellFedHealPerTurn + state.Proficiency;
            state.Feed(target);
            target.ApplyStatus(target.Faction == self.Faction
                ? new StatusEffectInstance(StatusEffectKind.WellFed, wellFedStacks, passiveId) { healPerTurn = wellFedHeal }
                : new StatusEffectInstance(StatusEffectKind.FoodComa, foodComaTurns, passiveId) { blocksHealing = true });
        }

        protected override void OnSkillCardResolved(in PassiveContext context, MasterchefState state)
        {
        }

        protected override bool TryGetCounter(MasterchefState state, out int value)
        {
            value = state.Proficiency;
            return true;
        }

        private static bool TryFind(ICombatTarget character, out MasterchefPassive masterchef, out MasterchefState state)
        {
            var passives = character?.Passives;
            if (passives != null)
            {
                foreach (var passive in passives.Passives)
                {
                    if (passive is MasterchefPassive found && passives.GetState(passive) is MasterchefState foundState)
                    {
                        masterchef = found;
                        state = foundState;
                        return true;
                    }
                }
            }

            masterchef = null;
            state = null;
            return false;
        }
    }
}
