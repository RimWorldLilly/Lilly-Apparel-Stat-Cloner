using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using RimWorld;
using Verse;
using Lilly.ApparelStatCloner.Generation;

namespace Lilly.ApparelStatCloner.Patches
{
    /// <summary>
    /// Existing stockpile filters serialize an explicit HashSet of allowed ThingDefs.
    /// They do not automatically include apparel generated after the original category
    /// tree was built. Migrate each loaded storage filter by inheriting the source
    /// apparel's allowance, while persisting explicit per-clone denials.
    /// </summary>
    [HarmonyPatch(typeof(StorageSettings), nameof(StorageSettings.ExposeData))]
    internal static class StorageSettings_ClonedApparelFilterPatch
    {
        private const string DeniedGeneratedApparelSaveKey =
            "lillyApparelStatClonerDeniedGeneratedApparel";

        private static readonly ConditionalWeakTable<ThingFilter, FilterState> States =
            new ConditionalWeakTable<ThingFilter, FilterState>();

        private sealed class FilterState
        {
            public List<ThingDef> DeniedGeneratedApparel = new List<ThingDef>();
        }

        private static FilterState StateFor(ThingFilter filter)
        {
            return States.GetValue(filter, _ => new FilterState());
        }

        private static void Postfix(StorageSettings __instance)
        {
            if (__instance == null || __instance.filter == null)
                return;

            ThingFilter filter = __instance.filter;
            FilterState state = StateFor(filter);

            if (Scribe.mode == LoadSaveMode.LoadingVars)
                state.DeniedGeneratedApparel = null;

            Scribe_Collections.Look(
                ref state.DeniedGeneratedApparel,
                DeniedGeneratedApparelSaveKey,
                LookMode.Def);

            if (state.DeniedGeneratedApparel == null)
                state.DeniedGeneratedApparel = new List<ThingDef>();

            if (Scribe.mode != LoadSaveMode.PostLoadInit)
                return;

            foreach (KeyValuePair<ThingDef, ThingDef> entry in ApparelDefGenerator.GeneratedApparelSourceEntries)
            {
                ThingDef generatedApparel = entry.Key;
                ThingDef sourceApparel = entry.Value;

                if (generatedApparel == null || sourceApparel == null)
                    continue;

                // A saved explicit denial takes precedence over the source apparel.
                if (state.DeniedGeneratedApparel.Contains(generatedApparel))
                    continue;

                // Already explicitly allowed, or source is not allowed by this filter.
                if (filter.Allows(generatedApparel) || !filter.Allows(sourceApparel))
                    continue;

                filter.SetAllow(generatedApparel, true);
            }
        }

        internal static void RecordExplicitAllowance(ThingFilter filter, ThingDef apparel, bool allow)
        {
            if (filter == null || !ApparelDefGenerator.TryGetGeneratedApparelSource(apparel, out _))
                return;

            FilterState state = StateFor(filter);
            if (state.DeniedGeneratedApparel == null)
                state.DeniedGeneratedApparel = new List<ThingDef>();

            if (allow)
                state.DeniedGeneratedApparel.Remove(apparel);
            else if (!state.DeniedGeneratedApparel.Contains(apparel))
                state.DeniedGeneratedApparel.Add(apparel);
        }

        internal static void CopyExplicitDenials(ThingFilter destination, ThingFilter source)
        {
            if (destination == null || source == null || object.ReferenceEquals(destination, source))
                return;

            FilterState sourceState = StateFor(source);
            FilterState destinationState = StateFor(destination);
            destinationState.DeniedGeneratedApparel = sourceState.DeniedGeneratedApparel == null
                ? new List<ThingDef>()
                : new List<ThingDef>(sourceState.DeniedGeneratedApparel);
        }
    }

    [HarmonyPatch(typeof(ThingFilter), "SetAllow", new Type[] { typeof(ThingDef), typeof(bool) })]
    internal static class ThingFilter_SetAllow_ClonedApparelPatch
    {
        private static void Postfix(ThingFilter __instance, ThingDef thingDef, bool allow)
        {
            StorageSettings_ClonedApparelFilterPatch.RecordExplicitAllowance(__instance, thingDef, allow);
        }
    }

    [HarmonyPatch(typeof(ThingFilter), nameof(ThingFilter.CopyAllowancesFrom))]
    internal static class ThingFilter_CopyAllowancesFrom_ClonedApparelPatch
    {
        private static void Postfix(ThingFilter __instance, ThingFilter other)
        {
            StorageSettings_ClonedApparelFilterPatch.CopyExplicitDenials(__instance, other);
        }
    }
}
