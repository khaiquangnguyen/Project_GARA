using System.Linq;
using UnityEngine;

namespace GARA.Characters.Noir
{
    // Noir passive: owns the clues Noir's cards plant (AddCluesSkillEffect).
    // Each clue makes Noir's skills hit that opponent harder; every few make it a Suspect (status
    // Noirified) for a few turns: it deals less damage and avoids targeting
    // Noir. Each Suspect named goes in the Case File. A full Case File, a
    // Suspect's defeat, or a Suspect defeating one of Noir's side pulls
    // everyone into the Noir World.
    [CreateAssetMenu(menuName = "GARA/Characters/Passives/Noir", fileName = "NoirPassive")]
    public class NoirPassive : PassiveDefinition<NoirState>
    {
        [Header("Clues")]
        [Tooltip("Extra damage Noir's skills deal a character per clue on it (0.05 = +5%).")]
        [Min(0f)]
        [SerializeField] private float damageBonusPerClue = 0.05f;

        [Header("Suspect")]
        [Tooltip("Clues on one character per Suspect: named again at each multiple.")]
        [Min(1)]
        [SerializeField] private int noirifyThreshold = 6;

        [Tooltip("Of the Suspect's own turns it lasts.")]
        [Min(1)]
        [SerializeField] private int suspectTurns = 2;

        [Tooltip("Cut to the damage a Suspect deals (0.25 = 25% less).")]
        [Range(0f, 1f)]
        [SerializeField] private float suspectDamageReduction = 0.25f;

        [Header("Case File")]
        [Tooltip("Suspects named that fill the Case File and open the Noir World.")]
        [Min(1)]
        [SerializeField] private int caseFileCapacity = 3;

        [Header("Noir World")]
        [Tooltip("Turns (anyone's) the Noir World lasts once entered.")]
        [Min(1)]
        [SerializeField] private int worldDurationTurns = 6;

        public int NoirifyThreshold => noirifyThreshold;
        public int CaseFileCapacity => caseFileCapacity;

        // Clues come from each card's own effects, not from resolving it.
        // Remembers each card's target for its follow-up; playing the
        // follow-up closes that out, so the chain starts over.
        protected override void OnSkillCardResolved(in PassiveContext context, NoirState state)
        {
            if (context.Card is FollowUpSkillCard played)
            {
                state.ClearLastTarget(played.turnsInto);
            }
            else if (context.Card != null && context.CardTargets is { Count: > 0 })
            {
                state.SetLastTarget(context.Card, context.CardTargets[0]);
            }
        }

        // A follow-up whose mark is down (or, for Catch, whose invisibility
        // broke) goes back to its first face.
        protected override void OnTurnStarted(ICombatTarget self, NoirState state)
        {
            var invisible = self.HasStatus(StatusEffectKind.Invisible);
            foreach (var card in self.SkillCards.ToList())
            {
                if (card is not FollowUpSkillCard followUp || followUp.turnsInto == null)
                {
                    continue;
                }

                var mark = state.LastTargetOf(followUp.turnsInto);
                if (mark == null || mark.IsDefeated || (followUp.NeedsInvisibility && !invisible))
                {
                    state.ClearLastTarget(followUp.turnsInto);
                    self.ReplaceSkillCard(followUp, followUp.turnsInto);
                }
            }
        }

        // Who self last played card on, or null.
        public static ICombatTarget LastTargetOf(ICombatTarget self, SkillCardDefinition card)
        {
            return TryFind(self, out _, out var state) ? state.LastTargetOf(card) : null;
        }

        public static int CluesOn(ICombatTarget self, ICombatTarget target)
        {
            return TryFind(self, out _, out var state) ? state.CluesOn(target) : 0;
        }

        // Removes every clue on target (see You Are Innocent); returns how many.
        public static int TakeClues(ICombatTarget self, ICombatTarget target)
        {
            return TryFind(self, out _, out var state) ? state.TakeClues(target) : 0;
        }

        // Stacks clues on target from a card effect (e.g. Interrogate).
        public static void AddClues(IBattleQuery battle, ICombatTarget self, ICombatTarget target, int amount)
        {
            if (TryFind(self, out var noir, out var state))
            {
                noir.Investigate(battle, self, target, amount, state);
            }
        }

        // A Suspect going down, or taking down one of Noir's side, cracks the
        // case open.
        protected override void OnParticipantDefeated(in PassiveContext context, ICombatTarget defeated, ICombatTarget killer, NoirState state)
        {
            var suspectDefeated = defeated.HasStatus(StatusEffectKind.Noirified);
            var suspectKilledAlly = killer != null
                && killer.HasStatus(StatusEffectKind.Noirified)
                && defeated.Faction == context.Self.Faction;
            if (suspectDefeated || suspectKilledAlly)
            {
                EnterWorld(context.Battle, context.Self, state);
            }
        }

        protected override float GetDamageMultiplierAgainst(ICombatTarget self, ICombatTarget target, NoirState state)
        {
            return 1f + damageBonusPerClue * state.CluesOn(target);
        }

        // Clues on an opponent; each new threshold's worth names it a Suspect
        // (unless it still is one) and adds it to the Case File.
        private void Investigate(IBattleQuery battle, ICombatTarget self, ICombatTarget target, int clues, NoirState state)
        {
            if (clues <= 0 || target == null || target.IsDefeated || target.Faction == self.Faction)
            {
                return;
            }

            var total = state.AddClues(target, clues);
            if (target.HasStatus(StatusEffectKind.Noirified) || total < noirifyThreshold * (state.TimesSuspected(target) + 1))
            {
                return;
            }

            state.MarkSuspected(target);
            target.ApplyStatus(StatusEffectInstance.Suspect(self, suspectTurns, 1f - suspectDamageReduction, passiveId));

            // The case is already open while inside the world.
            if (battle.NoirWorld.IsActive)
            {
                return;
            }

            state.AddToCaseFile(1);
            if (state.CaseFile >= caseFileCapacity)
            {
                EnterWorld(battle, self, state);
            }
        }

        private void EnterWorld(IBattleQuery battle, ICombatTarget self, NoirState state)
        {
            if (self.IsDefeated)
            {
                return;
            }

            if (battle.NoirWorld.TryEnter(self, worldDurationTurns))
            {
                state.CloseCaseFile();
            }
        }

        private static bool TryFind(ICombatTarget character, out NoirPassive noir, out NoirState state)
        {
            var passives = character?.Passives;
            if (passives != null)
            {
                foreach (var passive in passives.Passives)
                {
                    if (passive is NoirPassive found && passives.GetState(passive) is NoirState foundState)
                    {
                        noir = found;
                        state = foundState;
                        return true;
                    }
                }
            }

            noir = null;
            state = null;
            return false;
        }
    }
}
