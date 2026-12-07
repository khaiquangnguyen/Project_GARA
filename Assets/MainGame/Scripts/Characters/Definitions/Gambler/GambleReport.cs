namespace GARA.Characters.Gambler
{
    // SkillPerformance.Details of a Gambler card. Outcome is null if aborted
    // before anything was dealt.
    public sealed class GambleReport
    {
        public GambleOutcome Outcome { get; }

        public GambleReport(GambleOutcome outcome)
        {
            Outcome = outcome;
        }
    }
}
