using System.Collections.Generic;
using UnityEngine;

namespace GARA.Characters.Noir
{
    // Turns into its follow-up only when played on the same foe as last
    // time (Interrogate twice on one foe -> Case Closed).
    [CreateAssetMenu(menuName = "GARA/Skill Cards/Noir/Repeat Target", fileName = "RepeatTargetSkillCard")]
    public class RepeatTargetSkillCard : SkillCardDefinition
    {
        public override SkillCardDefinition TurnsIntoAfter(ICombatTarget user, IReadOnlyList<ICombatTarget> targets)
        {
            var repeat = targets.Count > 0 && targets[0] == NoirPassive.LastTargetOf(user, this);
            return repeat ? turnsInto : null;
        }
    }
}
