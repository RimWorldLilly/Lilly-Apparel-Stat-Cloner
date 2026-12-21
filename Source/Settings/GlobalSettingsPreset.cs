using System;
using System.Collections.Generic;
using System.Linq;
using Verse;

namespace Lilly.ApparelStatCloner.Settings
{
    /// <summary>
    /// Snapshot of the active configuration across the main options and all settings windows.
    /// Independent per-window preset libraries are intentionally kept outside this snapshot.
    /// </summary>
    public sealed class GlobalSettingsPreset : IExposable
    {
        public string Name;
        public string DefNamePrefix;
        public string LabelSuffix;
        public List<string> SelectedThingDefNames = new List<string>();
        public List<StatValueSetting> StatBaseSettings = new List<StatValueSetting>();
        public List<StatValueSetting> StatFactorSettings = new List<StatValueSetting>();
        public List<StatValueSetting> StatOffsetSettings = new List<StatValueSetting>();
        public List<string> ApparelTags = new List<string>();
        public List<string> TradeTags = new List<string>();
        public List<string> DisabledTradeTags = new List<string>();
        public List<string> BodyPartGroupNames = new List<string>();
        public List<string> DisabledBodyPartGroupNames = new List<string>();
        public bool UseCustomCost = true;
        public List<ApparelCostSetting> CustomCostMaterials = new List<ApparelCostSetting>();
        public bool UseCustomWorkAmount;
        public int CustomWorkAmount = 1000;
        public bool UseCustomCostStuffCount;
        public int CustomCostStuffCount = 75;
        public bool UseCustomStuffCategories;
        public List<string> CustomStuffCategoryDefNames = new List<string>();
        public bool ReplaceThingCategoriesWithLillyCostumesCategory;
        public RecipeUserEditMode RecipeUserMode = RecipeUserEditMode.KeepOriginal;
        public List<string> RecipeUserDefNames = new List<string>();

        public void CaptureFrom(ApparelClonerSettings settings, string name)
        {
            if (settings == null) throw new ArgumentNullException(nameof(settings));
            Name = name;
            DefNamePrefix = settings.DefNamePrefix;
            LabelSuffix = settings.LabelSuffix;
            SelectedThingDefNames = CloneStrings(settings.SelectedThingDefNames);
            StatBaseSettings = CloneStats(settings.StatBaseSettings);
            StatFactorSettings = CloneStats(settings.StatFactorSettings);
            StatOffsetSettings = CloneStats(settings.StatOffsetSettings);
            ApparelTags = CloneStrings(settings.ApparelTags);
            TradeTags = CloneStrings(settings.TradeTags);
            DisabledTradeTags = CloneStrings(settings.DisabledTradeTags);
            BodyPartGroupNames = CloneStrings(settings.BodyPartGroupNames);
            DisabledBodyPartGroupNames = CloneStrings(settings.DisabledBodyPartGroupNames);
            UseCustomCost = settings.UseCustomCost;
            CustomCostMaterials = CloneCosts(settings.CustomCostMaterials);
            UseCustomWorkAmount = settings.UseCustomWorkAmount;
            CustomWorkAmount = settings.CustomWorkAmount;
            UseCustomCostStuffCount = settings.UseCustomCostStuffCount;
            CustomCostStuffCount = settings.CustomCostStuffCount;
            UseCustomStuffCategories = settings.UseCustomStuffCategories;
            CustomStuffCategoryDefNames = CloneStrings(settings.CustomStuffCategoryDefNames);
            ReplaceThingCategoriesWithLillyCostumesCategory = settings.ReplaceThingCategoriesWithLillyCostumesCategory;
            RecipeUserMode = settings.RecipeUserMode;
            RecipeUserDefNames = CloneStrings(settings.RecipeUserDefNames);
        }

        public void ApplyTo(ApparelClonerSettings settings)
        {
            if (settings == null) throw new ArgumentNullException(nameof(settings));
            settings.DefNamePrefix = DefNamePrefix ?? string.Empty;
            settings.LabelSuffix = LabelSuffix ?? string.Empty;
            ReplaceStrings(settings.SelectedThingDefNames, SelectedThingDefNames);
            ApplyStats(settings.StatBaseSettings, StatBaseSettings);
            ApplyStats(settings.StatFactorSettings, StatFactorSettings);
            ApplyStats(settings.StatOffsetSettings, StatOffsetSettings);
            ReplaceStrings(settings.ApparelTags, ApparelTags);
            ReplaceStrings(settings.TradeTags, TradeTags);
            ReplaceStrings(settings.DisabledTradeTags, DisabledTradeTags);
            ReplaceStrings(settings.BodyPartGroupNames, BodyPartGroupNames);
            ReplaceStrings(settings.DisabledBodyPartGroupNames, DisabledBodyPartGroupNames);
            settings.UseCustomCost = UseCustomCost;
            ReplaceCosts(settings.CustomCostMaterials, CustomCostMaterials);
            settings.UseCustomWorkAmount = UseCustomWorkAmount;
            settings.CustomWorkAmount = CustomWorkAmount > 0 ? CustomWorkAmount : 1000;
            settings.UseCustomCostStuffCount = UseCustomCostStuffCount;
            settings.CustomCostStuffCount = CustomCostStuffCount >= 0 ? CustomCostStuffCount : 75;
            settings.UseCustomStuffCategories = UseCustomStuffCategories;
            ReplaceStrings(settings.CustomStuffCategoryDefNames, CustomStuffCategoryDefNames);
            settings.ReplaceThingCategoriesWithLillyCostumesCategory =
                ReplaceThingCategoriesWithLillyCostumesCategory;
            settings.RecipeUserMode = RecipeUserMode;
            ReplaceStrings(settings.RecipeUserDefNames, RecipeUserDefNames);
        }

        public void ExposeData()
        {
            Scribe_Values.Look(ref Name, "name");
            Scribe_Values.Look(ref DefNamePrefix, "defNamePrefix", "LillyApparelStatCloner_");
            Scribe_Values.Look(ref LabelSuffix, "labelSuffix", " - Lilly Copy");
            Scribe_Collections.Look(ref SelectedThingDefNames, "selectedThingDefNames", LookMode.Value);
            Scribe_Collections.Look(ref StatBaseSettings, "statBaseSettings", LookMode.Deep);
            Scribe_Collections.Look(ref StatFactorSettings, "statFactorSettings", LookMode.Deep);
            Scribe_Collections.Look(ref StatOffsetSettings, "statOffsetSettings", LookMode.Deep);
            Scribe_Collections.Look(ref ApparelTags, "apparelTags", LookMode.Value);
            Scribe_Collections.Look(ref TradeTags, "tradeTags", LookMode.Value);
            Scribe_Collections.Look(ref DisabledTradeTags, "disabledTradeTags", LookMode.Value);
            Scribe_Collections.Look(ref BodyPartGroupNames, "bodyPartGroupNames", LookMode.Value);
            Scribe_Collections.Look(ref DisabledBodyPartGroupNames, "disabledBodyPartGroupNames", LookMode.Value);
            Scribe_Values.Look(ref UseCustomCost, "useCustomCost", true);
            Scribe_Collections.Look(ref CustomCostMaterials, "customCostMaterials", LookMode.Deep);
            Scribe_Values.Look(ref UseCustomWorkAmount, "useCustomWorkAmount", false);
            Scribe_Values.Look(ref CustomWorkAmount, "customWorkAmount", 1000);
            Scribe_Values.Look(ref UseCustomCostStuffCount, "useCustomCostStuffCount", false);
            Scribe_Values.Look(ref CustomCostStuffCount, "customCostStuffCount", 75);
            Scribe_Values.Look(ref UseCustomStuffCategories, "useCustomStuffCategories", false);
            Scribe_Collections.Look(ref CustomStuffCategoryDefNames, "customStuffCategoryDefNames", LookMode.Value);
            Scribe_Values.Look(ref ReplaceThingCategoriesWithLillyCostumesCategory,
                "replaceThingCategoriesWithLillyCostumesCategory", false);
            Scribe_Values.Look(ref RecipeUserMode, "recipeUserMode", RecipeUserEditMode.KeepOriginal);
            Scribe_Collections.Look(ref RecipeUserDefNames, "recipeUserDefNames", LookMode.Value);

            SelectedThingDefNames ??= new List<string>();
            StatBaseSettings ??= new List<StatValueSetting>();
            StatFactorSettings ??= new List<StatValueSetting>();
            StatOffsetSettings ??= new List<StatValueSetting>();
            ApparelTags ??= new List<string>();
            TradeTags ??= new List<string>();
            DisabledTradeTags ??= new List<string>();
            BodyPartGroupNames ??= new List<string>();
            DisabledBodyPartGroupNames ??= new List<string>();
            CustomCostMaterials ??= new List<ApparelCostSetting>();
            CustomStuffCategoryDefNames ??= new List<string>();
            RecipeUserDefNames ??= new List<string>();
        }

        private static List<string> CloneStrings(IEnumerable<string> source)
        {
            return source == null ? new List<string>() : source
                .Where(value => !string.IsNullOrWhiteSpace(value))
                .Select(value => value.Trim())
                .Distinct(StringComparer.Ordinal).ToList();
        }

        private static List<StatValueSetting> CloneStats(IEnumerable<StatValueSetting> source)
        {
            var result = new List<StatValueSetting>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            if (source == null) return result;
            foreach (StatValueSetting entry in source)
            {
                if (entry == null || string.IsNullOrWhiteSpace(entry.StatDefName)
                    || !seen.Add(entry.StatDefName)) continue;
                result.Add(new StatValueSetting(entry.StatDefName, entry.Value) { Enabled = entry.Enabled });
            }
            return result;
        }

        private static List<ApparelCostSetting> CloneCosts(IEnumerable<ApparelCostSetting> source)
        {
            var result = new List<ApparelCostSetting>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            if (source == null) return result;
            foreach (ApparelCostSetting entry in source)
            {
                if (entry == null || string.IsNullOrWhiteSpace(entry.ThingDefName)
                    || entry.Count <= 0 || !seen.Add(entry.ThingDefName)) continue;
                result.Add(new ApparelCostSetting(entry.ThingDefName, entry.Count));
            }
            return result;
        }

        private static void ReplaceStrings(List<string> target, IEnumerable<string> source)
        {
            target.Clear();
            target.AddRange(CloneStrings(source));
        }

        private static void ReplaceCosts(List<ApparelCostSetting> target, IEnumerable<ApparelCostSetting> source)
        {
            target.Clear();
            target.AddRange(CloneCosts(source));
        }

        private static void ApplyStats(List<StatValueSetting> target, IEnumerable<StatValueSetting> source)
        {
            var byName = target.Where(entry => entry != null && !string.IsNullOrWhiteSpace(entry.StatDefName))
                .GroupBy(entry => entry.StatDefName, StringComparer.Ordinal)
                .ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);
            foreach (StatValueSetting saved in source ?? Enumerable.Empty<StatValueSetting>())
            {
                if (saved == null || string.IsNullOrWhiteSpace(saved.StatDefName)) continue;
                if (!byName.TryGetValue(saved.StatDefName, out StatValueSetting current))
                {
                    current = new StatValueSetting(saved.StatDefName, saved.Value);
                    target.Add(current);
                    byName.Add(saved.StatDefName, current);
                }
                current.Enabled = saved.Enabled;
                current.Value = saved.Value;
            }
        }
    }
}
