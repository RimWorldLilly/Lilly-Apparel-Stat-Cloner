using System;
using System.Collections.Generic;
using System.Linq;
using Lilly.ApparelStatCloner.Generation;
using RimWorld;
using Verse;

namespace Lilly.ApparelStatCloner.Settings
{
    public enum RecipeUserEditMode
    {
        KeepOriginal,
        Add,
        Replace,
        None
    }

    public sealed class ApparelClonerSettings : ModSettings
    {
        private const string DefaultDefNamePrefix = "LillyApparelStatCloner_";
        private const string DefaultLabelSuffix = " - Lilly Copy";

        private static readonly string[] DefaultApparelTags =
        {
            "Royal", "RoyalTier2", "RoyalTier3", "RoyalTier5", "RoyalTier6", "RoyalTier7"
        };

        public string DefNamePrefix = DefaultDefNamePrefix;
        public string LabelSuffix = DefaultLabelSuffix;
        public List<string> SelectedThingDefNames;
        public List<StatValueSetting> StatBaseSettings;
        public List<StatValueSetting> StatFactorSettings;
        public List<StatValueSetting> StatOffsetSettings;
        public List<string> ApparelTags;
        public List<string> TradeTags;
        public List<string> DisabledTradeTags;
        public List<string> BodyPartGroupNames;
        public List<string> DisabledBodyPartGroupNames;
        public List<ApparelFilterPreset> FilterPresets;
        public List<StatSettingsPreset> StatSettingsPresets;
        public List<CategoryStatSettingsPreset> CategoryStatSettingsPresets;
        public List<RecipeWorkTablePreset> RecipeWorkTablePresets;
        public List<GlobalSettingsPreset> GlobalSettingsPresets;
        // Legacy setting retained to migrate saves created before custom material costs.
        private bool legacyUseFixedClothCost = true;
        public bool UseCustomCost = true;
        public List<ApparelCostSetting> CustomCostMaterials;
        public bool UseCustomWorkAmount;
        public int CustomWorkAmount = 1000;
        public bool UseCustomCostStuffCount = true;
        public int CustomCostStuffCount = 75;
        public bool UseCustomStuffCategories = true;
        public List<string> CustomStuffCategoryDefNames;
        public bool ReplaceThingCategoriesWithLillyCostumesCategory;
        public RecipeUserEditMode RecipeUserMode = RecipeUserEditMode.KeepOriginal;
        public List<string> RecipeUserDefNames;
        private bool customCostDefaultsInitialized;
        private bool defaultsInitialized;
        private bool tradeTagsDefaultSelectionMigrated;
        private bool recipeWorkTableDefaultInitialized;
        private bool stuffCategoryDefaultsInitialized;

        public string EffectiveDefNamePrefix
        {
            get
            {
                string source = DefNamePrefix ?? DefaultDefNamePrefix;
                string normalized = new string(source.Where(c =>
                    (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '_').ToArray());
                return string.IsNullOrEmpty(normalized) ? DefaultDefNamePrefix : normalized;
            }
        }

        public string EffectiveLabelSuffix
        {
            get { return LabelSuffix ?? DefaultLabelSuffix; }
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref DefNamePrefix, "defNamePrefix", DefaultDefNamePrefix);
            Scribe_Values.Look(ref LabelSuffix, "labelSuffix", DefaultLabelSuffix);
            Scribe_Collections.Look(ref SelectedThingDefNames, "selectedThingDefNames", LookMode.Value);
            Scribe_Collections.Look(ref StatBaseSettings, "statBaseSettings", LookMode.Deep);
            Scribe_Collections.Look(ref StatFactorSettings, "statFactorSettings", LookMode.Deep);
            Scribe_Collections.Look(ref StatOffsetSettings, "statOffsetSettings", LookMode.Deep);
            Scribe_Collections.Look(ref ApparelTags, "apparelTags", LookMode.Value);
            Scribe_Collections.Look(ref TradeTags, "tradeTags", LookMode.Value);
            Scribe_Collections.Look(ref DisabledTradeTags, "disabledTradeTags", LookMode.Value);
            Scribe_Collections.Look(ref BodyPartGroupNames, "bodyPartGroupNames", LookMode.Value);
            Scribe_Collections.Look(ref DisabledBodyPartGroupNames, "disabledBodyPartGroupNames", LookMode.Value);
            Scribe_Collections.Look(ref FilterPresets, "filterPresets", LookMode.Deep);
            Scribe_Collections.Look(ref StatSettingsPresets, "statSettingsPresets", LookMode.Deep);
            Scribe_Collections.Look(ref CategoryStatSettingsPresets, "categoryStatSettingsPresets", LookMode.Deep);
            Scribe_Collections.Look(ref RecipeWorkTablePresets, "recipeWorkTablePresets", LookMode.Deep);
            Scribe_Collections.Look(ref GlobalSettingsPresets, "globalSettingsPresets", LookMode.Deep);
            Scribe_Values.Look(ref legacyUseFixedClothCost, "useFixedClothCost", true);
            Scribe_Values.Look(ref UseCustomCost, "useCustomCost", legacyUseFixedClothCost);
            Scribe_Collections.Look(ref CustomCostMaterials, "customCostMaterials", LookMode.Deep);
            Scribe_Values.Look(ref UseCustomWorkAmount, "useCustomWorkAmount", false);
            Scribe_Values.Look(ref CustomWorkAmount, "customWorkAmount", 1000);
            Scribe_Values.Look(ref UseCustomCostStuffCount, "useCustomCostStuffCount", true);
            Scribe_Values.Look(ref CustomCostStuffCount, "customCostStuffCount", 75);
            Scribe_Values.Look(ref UseCustomStuffCategories, "useCustomStuffCategories", true);
            Scribe_Collections.Look(ref CustomStuffCategoryDefNames, "customStuffCategoryDefNames", LookMode.Value);
            Scribe_Values.Look(ref stuffCategoryDefaultsInitialized, "stuffCategoryDefaultsInitialized", false);
            Scribe_Values.Look(ref ReplaceThingCategoriesWithLillyCostumesCategory,
                "replaceThingCategoriesWithLillyCostumesCategory", false);
            Scribe_Collections.Look(ref RecipeUserDefNames, "recipeUserDefNames", LookMode.Value);
            Scribe_Values.Look(ref RecipeUserMode, "recipeUserMode", RecipeUserEditMode.KeepOriginal);
            Scribe_Values.Look(ref customCostDefaultsInitialized, "customCostDefaultsInitialized", false);
            Scribe_Values.Look(ref defaultsInitialized, "defaultsInitialized", false);
            Scribe_Values.Look(ref tradeTagsDefaultSelectionMigrated, "tradeTagsDefaultSelectionMigrated", false);
            Scribe_Values.Look(ref recipeWorkTableDefaultInitialized, "recipeWorkTableDefaultInitialized", false);
        }

        public void EnsureDefaults()
        {
            DefNamePrefix ??= DefaultDefNamePrefix;
            LabelSuffix ??= DefaultLabelSuffix;
            SelectedThingDefNames ??= new List<string>();
            StatBaseSettings ??= new List<StatValueSetting>();
            StatFactorSettings ??= new List<StatValueSetting>();
            StatOffsetSettings ??= new List<StatValueSetting>();
            FilterPresets ??= new List<ApparelFilterPreset>();
            StatSettingsPresets ??= new List<StatSettingsPreset>();
            CategoryStatSettingsPresets ??= new List<CategoryStatSettingsPreset>();
            RecipeWorkTablePresets ??= new List<RecipeWorkTablePreset>();
            GlobalSettingsPresets ??= new List<GlobalSettingsPreset>();
            CustomCostMaterials ??= new List<ApparelCostSetting>();
            RecipeUserDefNames ??= new List<string>();
            CustomStuffCategoryDefNames ??= new List<string>();
            if (CustomCostStuffCount < 0)
                CustomCostStuffCount = 75;

            // Seed the requested default stuff categories only after their Defs are available.
            // The initialized flag prevents an intentionally empty user selection from being reset.
            if (!stuffCategoryDefaultsInitialized
                && DefDatabase<StuffCategoryDef>.AllDefsListForReading.Count > 0)
            {
                if (CustomStuffCategoryDefNames.Count == 0)
                {
                    if (DefDatabase<StuffCategoryDef>.GetNamedSilentFail("Fabric") != null)
                        CustomStuffCategoryDefNames.Add("Fabric");
                    if (DefDatabase<StuffCategoryDef>.GetNamedSilentFail("Leathery") != null)
                        CustomStuffCategoryDefNames.Add("Leathery");
                }
                stuffCategoryDefaultsInitialized = true;
            }
            // Preselect the bundled tailoring bench once; do not override later user choices.
            if (!recipeWorkTableDefaultInitialized
                && DefDatabase<ThingDef>.GetNamedSilentFail("Lilly_ClothingTable") != null)
            {
                if (!RecipeUserDefNames.Contains("Lilly_ClothingTable"))
                    RecipeUserDefNames.Add("Lilly_ClothingTable");
                recipeWorkTableDefaultInitialized = true;
            }

            if (!customCostDefaultsInitialized)
            {
                if (CustomCostMaterials.Count > 0)
                {
                    customCostDefaultsInitialized = true;
                }
                else if (ThingDefOf.Cloth != null)
                {
                    CustomCostMaterials.Add(new ApparelCostSetting(ThingDefOf.Cloth.defName, 1));
                    customCostDefaultsInitialized = true;
                }
            }

            CustomCostMaterials.RemoveAll(entry => entry == null || entry.Count <= 0);
            if (CustomWorkAmount <= 0)
                CustomWorkAmount = 1000;

            if (!defaultsInitialized)
            {
                ApparelTags ??= new List<string>(DefaultApparelTags);
                // Additional trade tags are opt-in. The source apparel's own tradeTags remain intact.
                TradeTags ??= new List<string>();
                DisabledTradeTags ??= new List<string>();
                BodyPartGroupNames ??= DefDatabase<BodyPartGroupDef>.AllDefsListForReading
                    .Select(def => def.defName).Distinct(StringComparer.Ordinal).ToList();
                DisabledBodyPartGroupNames ??= new List<string>();
                defaultsInitialized = true;
            }

            ApparelTags ??= new List<string>();
            TradeTags ??= new List<string>();
            DisabledTradeTags ??= new List<string>();
            BodyPartGroupNames ??= new List<string>();
            DisabledBodyPartGroupNames ??= new List<string>();

            // Older versions populated TradeTags with every discovered tag by default. Clear only
            // that recognizable legacy default once; preserve customized selections and custom tags.
            if (!tradeTagsDefaultSelectionMigrated)
            {
                var discoveredTradeTags = new HashSet<string>(
                    ApparelTradeTagUtility.DiscoverAllTradeTags(), StringComparer.Ordinal);
                var savedTradeTags = new HashSet<string>(TradeTags, StringComparer.Ordinal);
                if (DisabledTradeTags.Count == 0 && savedTradeTags.Count > 0
                    && savedTradeTags.SetEquals(discoveredTradeTags))
                {
                    TradeTags.Clear();
                    Log.Message("[Lilly Apparel Stat Cloner] 기존 자동 전체 선택 Trade Tags를 해제했습니다. 원본 의류의 tradeTags는 유지됩니다.");
                }
                tradeTagsDefaultSelectionMigrated = true;
            }

            var disabledGroups = new HashSet<string>(DisabledBodyPartGroupNames, StringComparer.Ordinal);
            foreach (BodyPartGroupDef group in DefDatabase<BodyPartGroupDef>.AllDefsListForReading)
                if (!disabledGroups.Contains(group.defName) && !BodyPartGroupNames.Contains(group.defName)) BodyPartGroupNames.Add(group.defName);

            EnsureStatEntries(StatBaseSettings, 0f);
            EnsureStatEntries(StatFactorSettings, 1f);
            EnsureStatEntries(StatOffsetSettings, 0f);

            RemoveEmptyAndDuplicateStrings(ApparelTags);
            RemoveEmptyAndDuplicateStrings(TradeTags);
            RemoveEmptyAndDuplicateStrings(DisabledTradeTags);
            RemoveEmptyAndDuplicateStrings(BodyPartGroupNames);
            RemoveEmptyAndDuplicateStrings(DisabledBodyPartGroupNames);
            RemoveEmptyAndDuplicateStrings(SelectedThingDefNames);
            RemoveEmptyAndDuplicateStrings(RecipeUserDefNames);
            RemoveEmptyAndDuplicateStrings(CustomStuffCategoryDefNames);
            FilterPresets.RemoveAll(x => x == null || string.IsNullOrWhiteSpace(x.Name));
            StatSettingsPresets.RemoveAll(x => x == null || string.IsNullOrWhiteSpace(x.Name));
            CategoryStatSettingsPresets.RemoveAll(x => x == null || string.IsNullOrWhiteSpace(x.Name)
                || string.IsNullOrWhiteSpace(x.CategoryKey));
            RecipeWorkTablePresets.RemoveAll(x => x == null || string.IsNullOrWhiteSpace(x.Name));
            GlobalSettingsPresets.RemoveAll(x => x == null || string.IsNullOrWhiteSpace(x.Name));
        }

        private static void EnsureStatEntries(List<StatValueSetting> entries, float defaultValue)
        {
            // Remove duplicate serialized rows first. Keep the first entry so existing
            // user values are preserved, then add any StatDefs introduced by loaded mods.
            var byName = new HashSet<string>(StringComparer.Ordinal);
            entries.RemoveAll(x => x == null || string.IsNullOrEmpty(x.StatDefName)
                || !byName.Add(x.StatDefName));

            foreach (StatDef stat in DefDatabase<StatDef>.AllDefsListForReading)
            {
                if (byName.Add(stat.defName))
                    entries.Add(new StatValueSetting(stat.defName, defaultValue));
            }
            // Localized labels can be identical across different StatDefs (for example,
            // multiple stats translated as "Insulation"). Always use StatDefName as a stable
            // secondary key so List.Sort never has to choose an arbitrary order for ties.
            entries.Sort((a, b) =>
            {
                StatDef da = DefDatabase<StatDef>.GetNamedSilentFail(a.StatDefName);
                StatDef db = DefDatabase<StatDef>.GetNamedSilentFail(b.StatDefName);
                string labelA = da?.label ?? a.StatDefName;
                string labelB = db?.label ?? b.StatDefName;

                int labelCompare = string.Compare(labelA, labelB, StringComparison.OrdinalIgnoreCase);
                if (labelCompare != 0) return labelCompare;

                int defNameCompare = string.Compare(a.StatDefName, b.StatDefName, StringComparison.OrdinalIgnoreCase);
                if (defNameCompare != 0) return defNameCompare;

                return string.Compare(a.StatDefName, b.StatDefName, StringComparison.Ordinal);
            });
        }

        private static void RemoveEmptyAndDuplicateStrings(List<string> list)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            list.RemoveAll(x => string.IsNullOrWhiteSpace(x) || !seen.Add(x.Trim()));
            for (int i = 0; i < list.Count; i++) list[i] = list[i].Trim();
        }
    }
}
