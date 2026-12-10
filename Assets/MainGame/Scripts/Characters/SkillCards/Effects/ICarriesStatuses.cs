using System.Collections.Generic;

namespace GARA.Characters
{
    // An effect that hands the user's statuses to its targets (e.g. Shared
    // Feelings copying the Bard's buffs). Lets a finale's StatusCarrier show
    // those statuses before the effect lands; it changes nothing.
    public interface ICarriesStatuses
    {
        // Adds each status kind applying this effect now would hand over.
        void CollectCarriedStatuses(ICombatTarget self, List<StatusEffectKind> kinds);
    }
}
