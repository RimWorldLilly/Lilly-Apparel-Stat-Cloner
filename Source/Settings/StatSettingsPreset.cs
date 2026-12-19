using System.Collections.Generic;
using Verse;

namespace Lilly.ApparelStatCloner.Settings
{
    /// <summary>
    /// Snapshot of the settings managed by StatSettingsWindow.
    /// </summary>
    public sealed class StatSettingsPreset : IExposable
    {
        public string Name;
        public List<StatValueSetting> StatBaseSettings = new List<StatValueSetting>();
        public List<StatValueSetting> StatFactorSettings = new List<StatValueSetting>();
        public List<StatValueSetting> StatOffsetSettings = new List<StatValueSetting>();
        public List<string> ApparelTags = new List<string>();
        public List<string> TradeTags = new List<string>();
        public List<string> DisabledTradeTags = new List<string>();
        public List<string> BodyPartGroupNames = new List<string>();
        public List<string> DisabledBodyPartGroupNames = new List<string>();
        public string SelectedStatModFilter;
        public string SearchText;
        public List<string> CollapsedCategoryDefNames = new List<string>();
        public List<string> CollapsedBodyPartModKeys = new List<string>();

        public void ExposeData()
        {
            Scribe_Values.Look(ref Name, "name");
            Scribe_Collections.Look(ref StatBaseSettings, "statBaseSettings", LookMode.Deep);
            Scribe_Collections.Look(ref StatFactorSettings, "statFactorSettings", LookMode.Deep);
            Scribe_Collections.Look(ref StatOffsetSettings, "statOffsetSettings", LookMode.Deep);
            Scribe_Collections.Look(ref ApparelTags, "apparelTags", LookMode.Value);
            Scribe_Collections.Look(ref TradeTags, "tradeTags", LookMode.Value);
            Scribe_Collections.Look(ref DisabledTradeTags, "disabledTradeTags", LookMode.Value);
            Scribe_Collections.Look(ref BodyPartGroupNames, "bodyPartGroupNames", LookMode.Value);
            Scribe_Collections.Look(ref DisabledBodyPartGroupNames, "disabledBodyPartGroupNames", LookMode.Value);
            Scribe_Values.Look(ref SelectedStatModFilter, "selectedStatModFilter");
            Scribe_Values.Look(ref SearchText, "searchText");
            Scribe_Collections.Look(ref CollapsedCategoryDefNames, "collapsedCategoryDefNames", LookMode.Value);
            Scribe_Collections.Look(ref CollapsedBodyPartModKeys, "collapsedBodyPartModKeys", LookMode.Value);

            StatBaseSettings ??= new List<StatValueSetting>();
            StatFactorSettings ??= new List<StatValueSetting>();
            StatOffsetSettings ??= new List<StatValueSetting>();
            ApparelTags ??= new List<string>();
            TradeTags ??= new List<string>();
            DisabledTradeTags ??= new List<string>();
            BodyPartGroupNames ??= new List<string>();
            DisabledBodyPartGroupNames ??= new List<string>();
            CollapsedCategoryDefNames ??= new List<string>();
            CollapsedBodyPartModKeys ??= new List<string>();
        }
    }
}
