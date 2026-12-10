namespace GARA.Characters
{
    // Mirrors the concrete Stat subclasses StatBlock exposes today
    // (MaxHpStat, MaxApStat, AttackStat, DefenseStat, SpeedStat).
    // Effects reference a stat by this enum (Inspector-friendly) rather than
    // by Type. Values are explicit: assets store the number, and 1 (the old
    // MaxMp) is retired.
    public enum StatKind
    {
        MaxHp = 0,
        MaxAp = 2,
        Attack = 3,
        Defense = 4,
        Speed = 5
    }
}
