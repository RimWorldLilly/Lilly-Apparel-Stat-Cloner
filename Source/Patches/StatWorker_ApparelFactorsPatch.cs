using HarmonyLib;
using Lilly.ApparelStatCloner.Defs;
using RimWorld;
using Verse;

namespace Lilly.ApparelStatCloner.Patches
{
    /// <summary>Applies configured factor modifiers from apparel worn by the pawn.</summary>
    [HarmonyPatch(typeof(StatWorker), nameof(StatWorker.GetValueUnfinalized))]
    public static class StatWorker_ApparelFactorsPatch
    {
        [HarmonyPostfix]
        public static void Postfix(StatRequest req, StatDef ___stat, ref float __result)
        {
            Pawn pawn = req.Pawn;
            if (pawn?.apparel == null || ___stat == null || pawn.apparel.WornApparel == null)
                return;

            if (__result < 0f && !___stat.applyFactorsIfNegative)
                return;

            foreach (Apparel apparel in pawn.apparel.WornApparel)
            {
                if (apparel?.def == null) continue;
                ApparelStatFactorsExtension extension = apparel.def.GetModExtension<ApparelStatFactorsExtension>();
                if (extension?.statFactors == null) continue;

                foreach (StatModifier modifier in extension.statFactors)
                {
                    if (modifier != null && modifier.stat == ___stat)
                        __result *= modifier.value;
                }
            }
        }
    }
}
