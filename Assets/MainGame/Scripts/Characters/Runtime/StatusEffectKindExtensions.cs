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
                StatusEffectKind.Satiety => "Satiety",
                StatusEffectKind.Clamor => "Clamor",
                StatusEffectKind.CookingMaster => "Cooking Master",
                _ => kind.ToString()
            };
        }

        // What it does, in a sentence or two, for detail popups.
        public static string Explanation(this StatusEffectKind kind)
        {
            return kind switch
            {
                StatusEffectKind.FoodComa => "Can't be healed. Reapplying adds turns.",
                StatusEffectKind.Noirified => "Deals 25% less dmg and avoids targeting Noir. Lasts 2 of its turns.",
                StatusEffectKind.Charmed => "Fights for the charmer's side, which picks its cards, for 2 of its turns.",
                StatusEffectKind.Slowed => "Less Speed, so it acts later. Reapplying adds turns, not strength.",
                StatusEffectKind.Weakened => "Deals less dmg. Reapplying adds turns, not strength.",
                StatusEffectKind.Evasive => "Dodges the next hit. Each stack dodges one hit and lasts until used.",
                StatusEffectKind.Invulnerable => "Takes no dmg from any hit. Reapplying adds turns.",
                StatusEffectKind.Powered => "Deals more dmg. Reapplying adds turns, not strength.",
                StatusEffectKind.Exorcised => "Skips its next turn and takes 50% more dmg until the turn after.",
                StatusEffectKind.Shielded => "Blocks the next hit. Each stack blocks one hit; fan shields fade at its next turn.",
                StatusEffectKind.Vulnerable => "Takes more dmg from every hit. Reapplying adds turns, not strength.",
                StatusEffectKind.Hardened => "Takes less dmg from every hit. Reapplying adds turns, not strength.",
                StatusEffectKind.WellFed => "Heals some HP at the start of each of its turns. Reapplying adds turns.",
                StatusEffectKind.Taunting => "Foes' cards must target it. Reapplying adds turns.",
                StatusEffectKind.Invisible => "Foes can't target it; hit-all cards still land. Ends when it plays a card, takes dmg or gains a status.",
                StatusEffectKind.FriendlyForm => "Disguised as an ally: allies' ally-targeted cards may land on it instead (30%). Ends on its next card.",
                StatusEffectKind.FoeForm => "Disguised as a foe: foes' ally-targeted cards may land on it instead (30%). Ends on its next card.",
                StatusEffectKind.ActingAgain => "On its next turn, replays its last card against the Filmmaker on the Filmmaker.",
                StatusEffectKind.CallingCut => "Each foe's hits past 3 are cut, ending that attack. Lasts until its next turn.",
                StatusEffectKind.ShowingByExample => "Its next perfect parry plays the foe's card right back at it. Lasts until its next turn.",
                StatusEffectKind.Unfocused => "Can't apply buffs or debuffs through its next turn.",
                StatusEffectKind.Rush => "More Speed, so it acts sooner. Reapplying adds turns, not strength.",
                StatusEffectKind.Marked => "Takes extra flat dmg from every hit, from any source. Reapplying adds turns.",
                StatusEffectKind.Rehearsed => "Its mirror figure replays its next card. Used up when that card is played.",
                StatusEffectKind.Satiety => "Filled by the Chef's dishes. At 6, an ally turns Well Fed and a foe falls into a Food Coma.",
                StatusEffectKind.Clamor => "The crowd's cheer, one per note hit. At 30, it's spent for an extra turn.",
                StatusEffectKind.CookingMaster => "+1 to all the Chef's damage and healing per stack. Lasts the battle.",
                _ => string.Empty
            };
        }

        // Words that name it in card text: its display name, then the
        // shorter forms descriptions use (e.g. "Taunt" for Taunting).
        public static string[] KeywordForms(this StatusEffectKind kind)
        {
            return kind switch
            {
                StatusEffectKind.Taunting => new[] { "Taunting", "Taunt" },
                StatusEffectKind.Shielded => new[] { "Shielded", "Shields", "Shield" },
                StatusEffectKind.Slowed => new[] { "Slowed", "Slow" },
                StatusEffectKind.Weakened => new[] { "Weakened", "Weaken" },
                _ => new[] { kind.DisplayName() }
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

        // Helpful to whoever has it; a Mimic form is a disguise and a counter
        // a passive's tally, so neither.
        public static bool IsPositive(this StatusEffectKind kind)
        {
            return !kind.IsNegative() && !kind.IsCounter()
                && kind is not (StatusEffectKind.FriendlyForm or StatusEffectKind.FoeForm);
        }

        // A passive's tally: permanent, counted in stacks, never cleansed,
        // copied or moved.
        public static bool IsCounter(this StatusEffectKind kind)
        {
            return kind is StatusEffectKind.Satiety
                or StatusEffectKind.Clamor
                or StatusEffectKind.CookingMaster;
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
            return !kind.IsCounter()
                && kind is not (StatusEffectKind.FriendlyForm or StatusEffectKind.FoeForm or StatusEffectKind.ActingAgain);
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
