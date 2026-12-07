using System.Linq;
using UnityEngine;
using Random = UnityEngine.Random;

namespace GARA.Characters.Noir
{
    // Clears every clue off each target and scatters them one by one onto
    // random other standing opponents. With no one else left, they stay put.
    [CreateAssetMenu(menuName = "GARA/Skill Cards/Effects/Noir/You Are Innocent", fileName = "YouAreInnocentSkillEffect")]
    public class YouAreInnocentSkillEffect : SkillEffectDefinition
    {
        public override void Resolve(in SkillEffectContext context)
        {
            foreach (var target in context.Targets)
            {
                var self = context.Self;
                var others = context.Battle.Enemies
                    .Where(other => other != target && !other.IsDefeated && other.Faction != self.Faction)
                    .ToList();
                if (others.Count == 0)
                {
                    continue;
                }

                var clues = NoirPassive.TakeClues(self, target);
                for (var i = 0; i < clues; i++)
                {
                    NoirPassive.AddClues(context.Battle, self, others[Random.Range(0, others.Count)], 1);
                }
            }
        }
    }
}
