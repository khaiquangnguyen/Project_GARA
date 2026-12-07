using UnityEngine;

namespace GARA.Characters.Filmmaker
{
    // Filmmaker passive (Reenact): once per enemy, an attack the Filmmaker
    // perfectly parries is played again at once, dealing no damage and
    // applying no statuses. The replay can still be parried and countered.
    [CreateAssetMenu(menuName = "GARA/Characters/Passives/Reenact", fileName = "ReenactPassive")]
    public class ReenactPassive : PassiveDefinition<ReenactState>
    {
        protected override bool ForcesHarmlessReplay(ICombatTarget self, ICombatTarget attacker, SkillCardDefinition card, ReenactState state)
        {
            return attacker != null && state.reenacted.Add(attacker);
        }

        protected override void OnSkillCardResolved(in PassiveContext context, ReenactState state)
        {
        }
    }
}
