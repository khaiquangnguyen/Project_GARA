using UnityEngine;

namespace GARA.Characters.Filmmaker
{
    // Filmmaker passive (Learn to Act): nobody can parry by default; with
    // the Filmmaker in the party, alive or defeated, every ally can.
    [CreateAssetMenu(menuName = "GARA/Characters/Passives/Learn to Act", fileName = "LearnToActPassive")]
    public class LearnToActPassive : PassiveDefinition<LearnToActState>
    {
        public override bool LetsPartyParry => true;

        protected override void OnSkillCardResolved(in PassiveContext context, LearnToActState state)
        {
        }
    }
}
