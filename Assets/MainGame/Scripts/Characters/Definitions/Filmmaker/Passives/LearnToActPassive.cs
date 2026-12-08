using UnityEngine;

namespace GARA.Characters.Filmmaker
{
    // Filmmaker passive (Learn to Act). It used to be what let the party
    // parry; everyone can parry now, so it has no effect yet.
    [CreateAssetMenu(menuName = "GARA/Characters/Passives/Learn to Act", fileName = "LearnToActPassive")]
    public class LearnToActPassive : PassiveDefinition<LearnToActState>
    {
        protected override void OnSkillCardResolved(in PassiveContext context, LearnToActState state)
        {
        }
    }
}
