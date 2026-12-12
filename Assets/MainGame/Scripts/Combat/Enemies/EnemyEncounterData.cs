using System.Collections.Generic;
using GARA.Characters;
using UnityEngine;
using UnityEngine.Serialization;

namespace GARA.Combat
{
    public enum PromotionPolicy
    {
        None,
        RecruitableOnDefeat,
        RivalPersistsAcrossEncounters,
        SpecialStoryUnit
    }

    // Encounter-scoped enemy spawn data. Direct CharacterDefinition
    // reference is fine here — this is design-time authored content, not
    // save data. Most enemies never become a ManagedCharacter; PromotionPolicy
    // is the seam for the ones that eventually will.
    [CreateAssetMenu(menuName = "GARA/Combat/Enemy Encounter Entry", fileName = "NewEnemyEncounter")]
    public class EnemyEncounterData : ScriptableObject
    {
        [FormerlySerializedAs("Definition")]
        public CharacterDefinition definition;
        [FormerlySerializedAs("Level")]
        public int level = 1;

        [Tooltip("Optional. Turn-order icon on its turn in this encounter; empty keeps the character's own icons.")]
        public Sprite portrait;

        [Tooltip("Optional. Turn-order icon while waiting for its turn; falls back to the portrait above.")]
        public Sprite queuedPortrait;

        [Tooltip("Max HP in this encounter. 0 keeps the character's own.")]
        [Min(0)]
        public int maxHp;

        [Tooltip("Size of the spawned character, as a multiple of its prefab's.")]
        [Min(0.01f)]
        public float sizeMultiplier = 1f;

        [Tooltip("Multiplies every hit's damage. Fractions carry over to the next hit, so small hits add up right.")]
        [Min(0f)]
        public float damageMultiplier = 1f;

        [Tooltip("The only cards it plays in this encounter. Empty = all of the character's own.")]
        public List<SkillCardDefinition> skillCards = new();

        [FormerlySerializedAs("PromotionPolicy")]
        public PromotionPolicy promotionPolicy = PromotionPolicy.None;

        public List<SkillCardDefinition> ResolveSkillCards()
        {
            return skillCards.Count > 0 ? new List<SkillCardDefinition>(skillCards) : definition.ResolveCombatLoadout();
        }

        public StatBlock CreateStats()
        {
            if (maxHp <= 0)
            {
                return definition.GetStatsAtLevel(level);
            }

            var values = definition.baseStats;
            values.maxHp = maxHp;
            return values.CreateStats();
        }
    }
}
