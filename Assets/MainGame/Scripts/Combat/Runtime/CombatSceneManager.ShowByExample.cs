using System.Collections;
using System.Collections.Generic;
using GARA.Characters;
using UnityEngine;

namespace GARA.Combat
{
    // Show by Example (StatusEffectInstance.countersPerfectParry): a
    // defender with it who perfectly parried the AI card just played takes
    // its user's form and plays the card straight back at it (like the
    // Mimic's copies), before the AI's turn ends. The defender borrows the
    // actor slot meanwhile.
    public partial class CombatSceneManager
    {
        private IEnumerator PlayShowByExampleCounters(CombatParticipant attacker, SkillCardDefinition card, List<CombatParticipant> parriers)
        {
            foreach (var defender in parriers)
            {
                if (attacker.IsDefeated || defender.IsDefeated
                    || defender.TakeStatuses(status => status.countersPerfectParry).Count == 0)
                {
                    continue;
                }

                var source = card is FormReplaySkillCard replay ? replay.SourceCard : card;
                var form = card is FormReplaySkillCard formReplay ? formReplay.Form : attacker.definition;
                var copy = FormReplaySkillCard.Create(source, form, FormReplayMode.AssumeForm, oneTimeUse: true);
                if (copy == null)
                {
                    continue;
                }

                var targets = PicksIncluding(defender, copy, attacker);
                var savedActor = _actor;
                var savedExecutor = _actorExecutor;
                var savedAiAction = _aiActionInProgress;
                _aiActionInProgress = false;
                _actor = defender;
                _actorExecutor = _executors[defender];

                StartSkillCard(copy, targets);
                yield return new WaitUntil(() => _phaseActionState == PhaseActionState.Regular);

                _actor = savedActor;
                _actorExecutor = savedExecutor;
                _aiActionInProgress = savedAiAction;
                ResetSortingOrder(defender);
                ResetSortingOrder(_actor);
                AnnounceActiveActor(_actor, true);
                RefreshSkillCardSlots(_actor);
            }
        }
    }
}
