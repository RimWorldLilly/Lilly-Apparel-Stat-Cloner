using System.Collections.Generic;
using Verse;

namespace Lilly.ApparelStatCloner.Settings
{
    public sealed class ApparelFilterPreset : IExposable
    {
        public string Name;
        public List<string> ModKeys = new List<string>();
        public List<string> ApparelTags = new List<string>();
        public List<string> TradeTags = new List<string>();
        public List<string> CategoryNames = new List<string>();
        public List<string> BodyPartGroupNames = new List<string>();
        public List<string> LayerNames = new List<string>();
        public bool SelectedOnly;

        public void ExposeData()
        {
            Scribe_Values.Look(ref Name, "name");
            Scribe_Collections.Look(ref ModKeys, "modKeys", LookMode.Value);
            Scribe_Collections.Look(ref ApparelTags, "apparelTags", LookMode.Value);
            Scribe_Collections.Look(ref TradeTags, "tradeTags", LookMode.Value);
            Scribe_Collections.Look(ref CategoryNames, "categoryNames", LookMode.Value);
            Scribe_Collections.Look(ref BodyPartGroupNames, "bodyPartGroupNames", LookMode.Value);
            Scribe_Collections.Look(ref LayerNames, "layerNames", LookMode.Value);
            Scribe_Values.Look(ref SelectedOnly, "selectedOnly", false);

            ModKeys ??= new List<string>();
            ApparelTags ??= new List<string>();
            TradeTags ??= new List<string>();
            CategoryNames ??= new List<string>();
            BodyPartGroupNames ??= new List<string>();
            LayerNames ??= new List<string>();
        }
    }
}
