using UnityEngine;

namespace GARA.Characters
{
    // The card's user gains shields, whatever it targets: each blocks one
    // incoming hit, lasting until used.
    [CreateAssetMenu(menuName = "GARA/Skill Cards/Effects/Shield Self", fileName = "ShieldSelfSkillEffect")]
    public class ShieldSelfSkillEffect : SkillEffectDefinition
    {
        [Min(1)]
        public int shields = 2;

        public override void Resolve(in SkillEffectContext context)
        {
            for (var i = 0; i < shields; i++)
            {
                var shield = StatusEffectInstance.Permanent(StatusEffectKind.Shielded, "shield");
                shield.blocksNextHit = true;
                context.Self?.ApplyStatus(shield);
            }
        }
    }
}
