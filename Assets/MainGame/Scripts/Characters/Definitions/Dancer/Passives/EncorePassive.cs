using GARA.Rhythm;
using UnityEngine;

namespace GARA.Characters.Dancer
{
    // Dancer passive: each note hit (any judgement but a miss) adds a Clamor
    // stack (a status). At the threshold they're spent for an extra turn.
    [CreateAssetMenu(menuName = "GARA/Characters/Passives/Encore", fileName = "EncorePassive")]
    public class EncorePassive : PassiveDefinition<EncoreState>
    {
        [Tooltip("Stacks spent to earn an extra turn. At most one extra turn per turn; leftover stacks carry over.")]
        [SerializeField] private int stackThreshold = 30;

        public int StackThreshold => stackThreshold;

        protected override void OnSkillCardResolved(in PassiveContext context, EncoreState state)
        {
            if (!context.Performance.TryGetDetails<RhythmCompletionReport>(out var report))
            {
                return;
            }

            if (context.Performance.WasAborted || report.WasAborted)
            {
                return;
            }

            var self = context.Self;
            if (self == null || report.HitNotes <= 0)
            {
                return;
            }

            self.ApplyStatus(StatusEffectInstance.Counter(StatusEffectKind.Clamor, report.HitNotes, passiveId));
            if (!state.extraTurnPending && stackThreshold > 0 && self.StacksOf(StatusEffectKind.Clamor) >= stackThreshold)
            {
                self.SpendStacks(StatusEffectKind.Clamor, stackThreshold);
                state.extraTurnPending = true;
            }
        }

        protected override bool TryConsumeExtraTurn(EncoreState state)
        {
            if (!state.extraTurnPending)
            {
                return false;
            }

            state.extraTurnPending = false;
            return true;
        }
    }
}
