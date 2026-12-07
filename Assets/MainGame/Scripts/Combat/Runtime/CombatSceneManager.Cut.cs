using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GARA.Characters;

namespace GARA.Combat
{
    // Cut (StatusEffectInstance.cutsAfterHits, e.g. the Filmmaker's Cut!!!!):
    // while a character has it, every hit of each of its opponents counts,
    // and the one past the limit is interrupted with the rest of its attack;
    // whoever cut it plays a (random) parry animation.
    public partial class CombatSceneManager
    {
        // Hits per attacker, per Cut status (a new Cut counts afresh).
        private readonly Dictionary<StatusEffectInstance, Dictionary<CombatParticipant, int>> _hitsUnderCut = new();

        // Counts attacker's hit about to land; true when a Cut stops it.
        private bool IsHitCut(CombatParticipant attacker)
        {
            foreach (var expired in _hitsUnderCut.Keys.Where(status => status.IsExpired).ToList())
            {
                _hitsUnderCut.Remove(expired);
            }

            var isCut = false;
            foreach (var holder in LivingEnemiesOf(attacker))
            {
                foreach (var status in holder.Statuses)
                {
                    if (status.cutsAfterHits <= 0)
                    {
                        continue;
                    }

                    if (!_hitsUnderCut.TryGetValue(status, out var hits))
                    {
                        hits = new Dictionary<CombatParticipant, int>();
                        _hitsUnderCut[status] = hits;
                    }

                    hits.TryGetValue(attacker, out var count);
                    hits[attacker] = ++count;
                    if (count > status.cutsAfterHits)
                    {
                        isCut = true;
                        _executors[holder].PlayParry();
                    }
                }
            }

            return isCut;
        }

        // A frame later, so the hit event that asked has finished.
        private static IEnumerator InterruptNextFrame(AttackExecutor executor)
        {
            yield return null;
            executor.InterruptAction();
        }
    }
}
