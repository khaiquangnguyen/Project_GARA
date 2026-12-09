namespace GARA.Characters
{
    public static class StatusEffectKindExtensions
    {
        // Player-facing name; may differ from the code name (Noirified shows
        // as Suspect).
        public static string DisplayName(this StatusEffectKind kind)
        {
            return kind switch
            {
                StatusEffectKind.FoodComa => "Food Coma",
                StatusEffectKind.Noirified => "Suspect",
                StatusEffectKind.Charmed => "Charmed",
                StatusEffectKind.Slowed => "Slowed",
                StatusEffectKind.Weakened => "Weakened",
                StatusEffectKind.Evasive => "Evasive",
                StatusEffectKind.Invulnerable => "Invulnerable",
                StatusEffectKind.Powered => "Powerful",
                StatusEffectKind.Exorcised => "Exorcised",
                StatusEffectKind.Shielded => "Shielded",
                StatusEffectKind.Vulnerable => "Vulnerable",
                StatusEffectKind.Hardened => "Hardened",
                StatusEffectKind.WellFed => "Well Fed",
                StatusEffectKind.Taunting => "Taunting",
                StatusEffectKind.Invisible => "Invisible",
                StatusEffectKind.FriendlyForm => "Friendly Form",
                StatusEffectKind.FoeForm => "Foe Form",
                StatusEffectKind.ActingAgain => "Act Again",
                StatusEffectKind.CallingCut => "Cut!!!!",
                StatusEffectKind.ShowingByExample => "Show by Example",
                StatusEffectKind.Unfocused => "Focus!Focus!",
                StatusEffectKind.Rush => "Rush",
                StatusEffectKind.Marked => "Marked",
                StatusEffectKind.Rehearsed => "Rehearsed",
                _ => kind.ToString()
            };
        }

        // Harmful to whoever has it (what a cleanse removes).
        public static bool IsNegative(this StatusEffectKind kind)
        {
            return kind is StatusEffectKind.FoodComa
                or StatusEffectKind.Noirified
                or StatusEffectKind.Charmed
                or StatusEffectKind.Slowed
                or StatusEffectKind.Weakened
                or StatusEffectKind.Exorcised
                or StatusEffectKind.Vulnerable
                or StatusEffectKind.ActingAgain
                or StatusEffectKind.Unfocused
                or StatusEffectKind.Marked;
        }

        // Helpful to whoever has it; a Mimic form is a disguise, so neither.
        public static bool IsPositive(this StatusEffectKind kind)
        {
            return !kind.IsNegative() && kind is not (StatusEffectKind.FriendlyForm or StatusEffectKind.FoeForm);
        }

        // The common stat debuffs any class can inflict, as opposed to a
        // class's special statuses (Suspect, Charmed, Exorcised, Food Coma).
        public static bool IsBasicDebuff(this StatusEffectKind kind)
        {
            return kind is StatusEffectKind.Weakened
                or StatusEffectKind.Slowed
                or StatusEffectKind.Vulnerable;
        }

        // The generic buffs/debuffs any card can apply, as opposed to a
        // class's special statuses (Suspect, Charmed, Food Coma, stances, ...).
        public static bool IsRegular(this StatusEffectKind kind)
        {
            return kind.IsBasicDebuff()
                || kind is StatusEffectKind.Evasive
                    or StatusEffectKind.Invulnerable
                    or StatusEffectKind.Powered
                    or StatusEffectKind.Shielded
                    or StatusEffectKind.Hardened
                    or StatusEffectKind.Taunting
                    or StatusEffectKind.Invisible
                    or StatusEffectKind.Rush;
        }

        // Tied to its owner (its passive, or a card only it can replay), so
        // never moved to another character.
        public static bool IsTransferable(this StatusEffectKind kind)
        {
            return kind is not (StatusEffectKind.FriendlyForm or StatusEffectKind.FoeForm or StatusEffectKind.ActingAgain);
        }

        // Reapplying adds its turns to the active one instead of stacking
        // its effect. Every status but the per-hit stacks: each evasion or
        // shield is its own copy, used up by one hit.
        public static bool ExtendsOnReapply(this StatusEffectKind kind)
        {
            return kind is not (StatusEffectKind.Evasive or StatusEffectKind.Shielded);
        }
    }
}
