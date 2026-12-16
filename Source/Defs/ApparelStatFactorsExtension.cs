using System.Collections.Generic;
using RimWorld;
using Verse;

namespace Lilly.ApparelStatCloner.Defs
{
    /// <summary>
    /// RimWorld 1.7 ThingDef has equippedStatOffsets, but no native apparel stat-factor list.
    /// This extension stores optional factors for the Harmony StatWorker patch.
    /// </summary>
    public sealed class ApparelStatFactorsExtension : DefModExtension
    {
        public List<StatModifier> statFactors = new List<StatModifier>();
    }
}
