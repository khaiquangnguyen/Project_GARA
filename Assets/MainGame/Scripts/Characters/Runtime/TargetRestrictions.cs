using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GARA.Characters
{
    // How statuses narrow what a target-picking card (or random pick) can
    // choose. Hit-all cards skip this entirely.
    public static class TargetRestrictions
    {
        // Drops untargetable opponents; if any opponent left is taunting and
        // the pool is opponents only, those taunters are the only choices
        // (narrowedByTaunt: multi picks then repeat on them to keep count).
        // Otherwise targets the picker avoids go, unless nothing else is left.
        public static List<T> Pickable<T>(ICombatTarget picker, IEnumerable<T> pool, bool opponentsOnly, out bool narrowedByTaunt)
            where T : ICombatTarget
        {
            var pickable = pool.Where(target => !(target.IsUntargetable && IsOpponent(picker, target))).ToList();
            var taunters = opponentsOnly ? pickable.Where(target => target.IsTaunting && IsOpponent(picker, target)).ToList() : null;
            narrowedByTaunt = taunters != null && taunters.Count > 0;
            if (narrowedByTaunt)
            {
                return taunters;
            }

            var unavoided = picker == null ? pickable : pickable.Where(target => !picker.Avoids(target)).ToList();
            return unavoided.Count > 0 ? unavoided : pickable;
        }

        // A card picking among picker's friendlies may land on a disguised
        // character posing as one of them (see Form statuses) instead of one
        // of its picks. At most one swap per card; picks out of everyone.
        public static IReadOnlyList<T> DrawFriendlyTargeting<T>(ICombatTarget picker, IReadOnlyList<T> targets, IEnumerable<T> everyone)
            where T : ICombatTarget
        {
            if (picker == null || targets.Count == 0)
            {
                return targets;
            }

            foreach (var candidate in everyone)
            {
                if (candidate == null || ReferenceEquals(candidate, picker) || candidate.IsDefeated || targets.Contains(candidate))
                {
                    continue;
                }

                foreach (var status in candidate.Statuses)
                {
                    var posesAsPickersFriendly = (candidate.Faction == picker.Faction) != status.posesAsOpponent;
                    if (status.IsExpired || status.drawsFriendlyTargetingChance <= 0f || !posesAsPickersFriendly
                        || Random.value >= status.drawsFriendlyTargetingChance)
                    {
                        continue;
                    }

                    var redirected = targets.ToList();
                    redirected[Random.Range(0, redirected.Count)] = candidate;
                    return redirected;
                }
            }

            return targets;
        }

        private static bool IsOpponent(ICombatTarget picker, ICombatTarget target)
        {
            return picker == null || target.Faction != picker.Faction;
        }
    }
}
