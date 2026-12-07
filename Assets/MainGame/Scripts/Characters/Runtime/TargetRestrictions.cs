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
        // the pool is opponents only, a single pick (multiPick false) may
        // only choose those taunters (narrowedByTaunt). A multi pick keeps
        // the whole pool; IncludeTaunter then makes sure a taunter is among
        // its picks. Otherwise targets the picker avoids go, unless nothing
        // else is left.
        public static List<T> Pickable<T>(ICombatTarget picker, IEnumerable<T> pool, bool opponentsOnly, out bool narrowedByTaunt, bool multiPick = false)
            where T : ICombatTarget
        {
            var pickable = pool.Where(target => !(target.IsUntargetable && IsOpponent(picker, target))).ToList();
            var taunters = opponentsOnly && !multiPick ? pickable.Where(target => target.IsTaunting && IsOpponent(picker, target)).ToList() : null;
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

        // A multi pick of picker's opponents must include a taunting one, if
        // any is alive: one pick (a random one) is swapped for a random
        // taunter when none of the picks taunts. Other modes pass through.
        public static IReadOnlyList<T> IncludeTaunter<T>(ICombatTarget picker, SpecialTargetMode mode, IReadOnlyList<T> picks, IEnumerable<T> opponents)
            where T : ICombatTarget
        {
            if (!mode.IsMulti() || mode.GetPool() != TargetPool.Enemies || picks.Count == 0
                || picks.Any(pick => pick != null && pick.IsTaunting && IsOpponent(picker, pick)))
            {
                return picks;
            }

            var taunters = opponents.Where(target => target != null && !target.IsDefeated && target.IsTaunting && !target.IsUntargetable && IsOpponent(picker, target)).ToList();
            if (taunters.Count == 0)
            {
                return picks;
            }

            var included = picks.ToList();
            included[Random.Range(0, included.Count)] = taunters[Random.Range(0, taunters.Count)];
            return included;
        }

        private static bool IsOpponent(ICombatTarget picker, ICombatTarget target)
        {
            return picker == null || target.Faction != picker.Faction;
        }
    }
}
