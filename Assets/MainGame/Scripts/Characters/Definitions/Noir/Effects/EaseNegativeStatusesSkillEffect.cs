using System.Linq;
using UnityEngine;

namespace GARA.Characters.Noir
{
    // Good Cop: takes one stack off each basic debuff (Weakened, Slowed,
    // Vulnerable) on each target, and plants clues for every kind it found.
    // Special statuses (Suspect, Charmed, ...) are left alone.
    [CreateAssetMenu(menuName = "GARA/Skill Cards/Effects/Noir/Ease Negative Statuses", fileName = "EaseNegativeStatusesSkillEffect")]
    public class EaseNegativeStatusesSkillEffect : SkillEffectDefinition
    {
        [Tooltip("Clues planted per kind of basic debuff on the target.")]
        [Min(0)]
        [SerializeField] private int cluesPerStatusKind = 1;

        public override void Resolve(in SkillEffectContext context)
        {
            foreach (var target in context.Targets)
            {
                var kinds = target.Statuses
                    .Where(status => status.kind.IsBasicDebuff())
                    .Select(status => status.kind)
                    .Distinct()
                    .ToList();
                foreach (var kind in kinds)
                {
                    target.RemoveStatusStack(kind);
                }

                if (kinds.Count > 0 && cluesPerStatusKind > 0)
                {
                    NoirPassive.AddClues(context.Battle, context.Self, target, kinds.Count * cluesPerStatusKind);
                }
            }
        }
    }
}
