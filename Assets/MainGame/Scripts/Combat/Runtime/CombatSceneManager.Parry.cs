using System.Collections.Generic;
using System.Linq;
using GARA.Characters;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GARA.Combat
{
    // Parry input during an AI-controlled swing: opens a parry window on
    // every living player-controlled defender and plays their ParryState. A missed window is followed by a
    // cooldown; a successful parry allows an immediate retry. Timings live on
    // ParrySpec; passives can lengthen a defender's window (ParryWindowBonus).
    // Only a party with a LetsPartyParry passive (the Filmmaker's Learn to
    // Act), alive or defeated, can parry at all.
    public partial class CombatSceneManager
    {
        private InputAction _parry;
        private bool _aiActionInProgress;

        // The AI card in play while _aiActionInProgress.
        private SkillCardDefinition _aiActionCard;

        private float _parryCooldownEndsAt = float.NegativeInfinity;
        private bool _parryRegistered;

        // Per defender hit by the AI card in play: whether it parried every
        // hit so far.
        private readonly Dictionary<CombatParticipant, bool> _parriedEveryHit = new();

        private void EnableParry()
        {
            _parry.performed += OnParry;
            CombatParticipant.ParrySucceeded += OnParrySucceeded;
            CombatParticipant.HitNotParried += OnHitNotParried;
        }

        private void DisableParry()
        {
            _parry.performed -= OnParry;
            CombatParticipant.ParrySucceeded -= OnParrySucceeded;
            CombatParticipant.HitNotParried -= OnHitNotParried;
        }

        private void OnParry(InputAction.CallbackContext ctx)
        {
            if (!_aiActionInProgress)
            {
                return;
            }

            if (parrySpec == null)
            {
                Debug.LogWarning($"[{nameof(CombatSceneManager)}] No {nameof(ParrySpec)} assigned — parry ignored.", this);
                return;
            }

            if (!_parryRegistered && Time.time < _parryCooldownEndsAt)
            {
                return;
            }

            var defenders = PlayerControlledDefenders();
            if (defenders.Count == 0)
            {
                return;
            }

            _parryRegistered = false;
            var longestWindow = parrySpec.WindowDurationSeconds;
            foreach (var member in defenders)
            {
                var window = parrySpec.WindowDurationSeconds + member.Passives.ParryWindowBonus(member, _aiActionCard);
                longestWindow = Mathf.Max(longestWindow, window);
                member.BeginParry(window);
                _executors[member].PlayParry();
            }

            _parryCooldownEndsAt = Time.time + longestWindow + parrySpec.MissCooldownSeconds;
        }

        // Living player-controlled characters on the side the AI actor
        // opposes, whose party can parry.
        private List<CombatParticipant> PlayerControlledDefenders()
        {
            return LivingEnemiesOf(_actor).Where(member => member.IsPlayerControlled && CanParry(member)).ToList();
        }

        // Whether anyone in member's party (by slot side, defeated members
        // included) lets the party parry.
        private bool CanParry(CombatParticipant member)
        {
            return _battle.AllParticipants.Any(other => other.faction == member.faction && other.Passives.LetsPartyParry);
        }

        private void OnParrySucceeded(CombatParticipant participant)
        {
            _parryRegistered = true;
            if (_aiActionInProgress && !_parriedEveryHit.ContainsKey(participant))
            {
                _parriedEveryHit[participant] = true;
            }
        }

        private void OnHitNotParried(CombatParticipant participant)
        {
            if (_aiActionInProgress)
            {
                _parriedEveryHit[participant] = false;
                participant.Passives.NotifySkillHitNotParried(participant, _actor, _aiActionCard);
            }
        }

        // Once attacker's card has resolved: tells every defender that
        // parried all of its hits (see Show by Example), and returns them.
        private List<CombatParticipant> NotifyPerfectParries(CombatParticipant attacker, SkillCardDefinition card)
        {
            var parriers = new List<CombatParticipant>();
            foreach (var entry in _parriedEveryHit)
            {
                if (entry.Value && !entry.Key.IsDefeated)
                {
                    parriers.Add(entry.Key);
                    entry.Key.Passives.NotifySkillPerfectlyParried(entry.Key, attacker, card);
                }
            }

            _parriedEveryHit.Clear();
            return parriers;
        }
    }
}
