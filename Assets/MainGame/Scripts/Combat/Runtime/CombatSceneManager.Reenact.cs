using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GARA.Characters;
using UnityEngine;

namespace GARA.Combat
{
    // Reenact (PassiveDefinition.ForcesHarmlessReplay): the AI actor plays
    // the card a defender just perfectly parried again, at its living
    // targets, harmlessly (CombatParticipant.IsReenacting). The replay can
    // still be parried and countered (Show by Example).
    public partial class CombatSceneManager
    {
        private IEnumerator PlayReenactment(CombatParticipant actor, SkillCardDefinition card, IReadOnlyList<ICombatTarget> targets, List<CombatParticipant> parriers)
        {
            if (actor.IsDefeated || !parriers.Any(parrier => !parrier.IsDefeated && parrier.Passives.ForcesHarmlessReplay(parrier, actor, card)))
            {
                yield break;
            }

            var livingTargets = targets.Where(target => !target.IsDefeated).ToList();
            if (livingTargets.Count == 0)
            {
                yield break;
            }

            actor.IsReenacting = true;
            _aiActionInProgress = true;
            _aiActionCard = card;
            _parriedEveryHit.Clear();
            StartSkillCard(card, livingTargets);
            yield return new WaitUntil(() => _phaseActionState == PhaseActionState.Regular);
            actor.IsReenacting = false;

            var counterers = NotifyPerfectParries(actor, card);
            yield return PlayShowByExampleCounters(actor, card, counterers);
        }
    }
}
