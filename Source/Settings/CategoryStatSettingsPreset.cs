using System.Collections.Generic;
using Verse;

namespace Lilly.ApparelStatCloner.Settings
{
    /// <summary>
    /// Stores only Base, Factor and Offset values for one StatCategoryDef group.
    /// </summary>
    public sealed class CategoryStatSettingsPreset : IExposable
    {
        public string Name;
        public string CategoryKey;
        public string CategoryLabel;
        public List<StatValueSetting> StatBaseSettings = new List<StatValueSetting>();
        public List<StatValueSetting> StatFactorSettings = new List<StatValueSetting>();
        public List<StatValueSetting> StatOffsetSettings = new List<StatValueSetting>();

        public void ExposeData()
        {
            Scribe_Values.Look(ref Name, "name");
            Scribe_Values.Look(ref CategoryKey, "categoryKey");
            Scribe_Values.Look(ref CategoryLabel, "categoryLabel");
            Scribe_Collections.Look(ref StatBaseSettings, "statBaseSettings", LookMode.Deep);
            Scribe_Collections.Look(ref StatFactorSettings, "statFactorSettings", LookMode.Deep);
            Scribe_Collections.Look(ref StatOffsetSettings, "statOffsetSettings", LookMode.Deep);

            StatBaseSettings ??= new List<StatValueSetting>();
            StatFactorSettings ??= new List<StatValueSetting>();
            StatOffsetSettings ??= new List<StatValueSetting>();
        }
    }
}
