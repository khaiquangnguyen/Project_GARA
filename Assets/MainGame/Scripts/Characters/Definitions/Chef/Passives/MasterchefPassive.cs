using UnityEngine;

namespace GARA.Characters.Chef
{
    // Chef passive: healing or newly buffing allies, and hitting or newly
    // debuffing enemies, fills satiety. A full bar grants a Masterchef stack
    // (a random stat up) and feeds whoever filled it: Well Fed for an ally,
    // Food Coma for an enemy. Well Fed restores HP at the start of each of
    // the ally's turns while it lasts. Each stack also gives xp; a level-up lets the
    // Chef level up one special (see ChefSkillCard levels).
    [CreateAssetMenu(menuName = "GARA/Characters/Passives/Masterchef", fileName = "MasterchefPassive")]
    public class MasterchefPassive : PassiveDefinition<MasterchefState>
    {
        [Header("Satiety")]
        [Min(1)]
        [SerializeField] private int satietyCapacity = 100;

        [Min(0)]
        [SerializeField] private int satietyPerHeal = 15;

        [Tooltip("Per status an ally didn't have yet.")]
        [Min(0)]
        [SerializeField] private int satietyPerBuff = 25;

        [Tooltip("Per hit landed on an enemy.")]
        [Min(0)]
        [SerializeField] private int satietyPerHit = 10;

        [Tooltip("Per status an enemy didn't have yet.")]
        [Min(0)]
        [SerializeField] private int satietyPerDebuff = 25;

        [Header("Masterchef")]
        [Tooltip("Each stack raises one of these, picked at random.")]
        [SerializeField] private MasterchefStatGain[] statGains =
        {
            new MasterchefStatGain { stat = StatKind.Attack, amount = 2f },
            new MasterchefStatGain { stat = StatKind.Defense, amount = 2f },
            new MasterchefStatGain { stat = StatKind.Speed, amount = 2f },
            new MasterchefStatGain { stat = StatKind.MaxHp, amount = 10f }
        };

        [Header("Specials xp")]
        [Min(0)]
        [SerializeField] private int xpPerStack = 10;

        [Tooltip("Xp from level 1 to 2.")]
        [Min(1)]
        [SerializeField] private int xpToLevel2 = 30;

        [Tooltip("Extra xp each later level needs.")]
        [Min(0)]
        [SerializeField] private int xpGrowthPerLevel = 10;

        [Header("Food Coma (enemy)")]
        [Min(1)]
        [SerializeField] private int foodComaTurns = 2;

        [SerializeField] private float foodComaSpeedMultiplier = 0.8f;

        [Tooltip("Scales the damage the enemy's own skills deal.")]
        [SerializeField] private float foodComaDamageDealtMultiplier = 0.8f;

        [Header("Well Fed (ally)")]
        [Tooltip("Turns of the ally's own; it heals at the start of each.")]
        [Min(1)]
        [SerializeField] private int wellFedTurns = 2;

        [Min(1)]
        [SerializeField] private int wellFedHealPerTurn = 5;

        protected override void OnSkillCardResolved(in PassiveContext context, MasterchefState state)
        {
        }

        protected override void OnHealed(ICombatTarget self, ICombatTarget target, int amount, MasterchefState state)
        {
            if (IsAlly(self, target))
            {
                Fill(self, target, satietyPerHeal, state);
            }
        }

        protected override void OnHitLanded(ICombatTarget self, ICombatTarget target, int damage, MasterchefState state)
        {
            if (!IsAlly(self, target))
            {
                Fill(self, target, satietyPerHit, state);
            }
        }

        protected override void OnStatusInflicted(ICombatTarget self, ICombatTarget target, StatusEffectInstance status, bool isNew, MasterchefState state)
        {
            // Its own Well Fed / Food Coma never refills the bar.
            if (!isNew || status.sourceId == passiveId)
            {
                return;
            }

            var ally = IsAlly(self, target);
            if (ally && !status.kind.IsNegative())
            {
                Fill(self, target, satietyPerBuff, state);
            }
            else if (!ally && status.kind.IsNegative())
            {
                Fill(self, target, satietyPerDebuff, state);
            }
        }

        private static bool IsAlly(ICombatTarget self, ICombatTarget target)
        {
            return target.Faction == self.Faction;
        }

        private void Fill(ICombatTarget self, ICombatTarget target, int amount, MasterchefState state)
        {
            if (amount <= 0 || !state.AddSatiety(amount, satietyCapacity))
            {
                return;
            }

            if (statGains.Length > 0)
            {
                var gain = statGains[Random.Range(0, statGains.Length)];
                self.ApplyTimedModifier(TimedStatModifier.Permanent(gain.stat, gain.amount, passiveId));
            }

            self.CardMastery.AddXp(xpPerStack, XpToNext);

            if (!target.IsDefeated)
            {
                target.ApplyStatus(IsAlly(self, target) ? CreateWellFed() : CreateFoodComa());
            }
        }

        private int XpToNext(int level)
        {
            return xpToLevel2 + (level - 1) * xpGrowthPerLevel;
        }

        private StatusEffectInstance CreateFoodComa()
        {
            return new StatusEffectInstance(StatusEffectKind.FoodComa, foodComaTurns, passiveId)
            {
                speedMultiplier = foodComaSpeedMultiplier,
                outgoingDamageMultiplier = foodComaDamageDealtMultiplier
            };
        }

        private StatusEffectInstance CreateWellFed()
        {
            return new StatusEffectInstance(StatusEffectKind.WellFed, wellFedTurns, passiveId)
            {
                healPerTurn = wellFedHealPerTurn
            };
        }
    }
}
