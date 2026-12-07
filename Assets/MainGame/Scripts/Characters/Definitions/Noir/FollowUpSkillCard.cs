using UnityEngine;

namespace GARA.Characters.Noir
{
    // The second face of a two-faced Noir card (Catch, Good Cop, Case
    // Closed, Backstab): must pick the foe its first face was played on. At Noir's turn start it turns
    // back into that first face if the foe is down, or, when it needs
    // invisibility, if Noir has been seen (see NoirPassive).
    [CreateAssetMenu(menuName = "GARA/Skill Cards/Noir/Follow-Up", fileName = "FollowUpSkillCard")]
    public class FollowUpSkillCard : SkillCardDefinition
    {
        [Tooltip("Only playable while Noir is still invisible (Catch).")]
        [SerializeField] private bool needsInvisibility;

        public bool NeedsInvisibility => needsInvisibility;

        public override ICombatTarget GetForcedTarget(ICombatTarget user)
        {
            return NoirPassive.LastTargetOf(user, turnsInto);
        }
    }
}
