using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Lilly.ApparelStatCloner.Defs;
using Lilly.ApparelStatCloner.Settings;
using RimWorld;
using Verse;

namespace Lilly.ApparelStatCloner.Generation
{
    public static class ApparelDefGenerator
    {
        private static readonly MethodInfo MemberwiseCloneMethod = typeof(object).GetMethod("MemberwiseClone", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo ApparelInterferenceCache = typeof(ApparelProperties).GetField("interferingBodyPartGroups", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo ThingDefAllRecipesCache = typeof(ThingDef).GetField("allRecipesCached", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo RecipePremultipliedSmallIngredients =
            typeof(RecipeDef).GetField("premultipliedSmallIngredients", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly Dictionary<ThingDef, ThingDef> GeneratedApparelSources =
            new Dictionary<ThingDef, ThingDef>();

        public static IEnumerable<KeyValuePair<ThingDef, ThingDef>> GeneratedApparelSourceEntries
        {
            get { return GeneratedApparelSources; }
        }

        public static void Generate(ApparelClonerSettings settings, ModContentPack content)
        {
            if (settings == null || content == null) return;
            settings.EnsureDefaults();

            string prefix = settings.EffectiveDefNamePrefix;
            string labelSuffix = settings.EffectiveLabelSuffix;
            var usedHashes = new HashSet<ushort>(DefDatabase<ThingDef>.AllDefsListForReading.Select(x => x.shortHash));
            bool addedAny = false;
            var generatedApparelDefs = new List<ThingDef>();

            foreach (string sourceName in settings.SelectedThingDefNames.ToList())
            {
                ThingDef source = DefDatabase<ThingDef>.GetNamedSilentFail(sourceName);
                if (source == null || source.apparel == null || source.modContentPack == content)
                {
                    Log.Warning("[Lilly Apparel Stat Cloner] 선택한 원본 의류를 찾지 못했거나 복제 대상 모드의 생성 Def입니다: " + sourceName);
                    continue;
                }

                string cloneName = prefix + source.defName;
                if (DefDatabase<ThingDef>.GetNamedSilentFail(cloneName) != null)
                {
                    Log.Warning("[Lilly Apparel Stat Cloner] 동일한 DefName이 이미 존재하여 생성하지 않았습니다: " + cloneName);
                    continue;
                }

                try
                {
                    ThingDef clone = CloneThingDef(source);
                    clone.defName = cloneName;
                    clone.label = (source.label.NullOrEmpty() ? source.defName : source.label) + labelSuffix;
                    clone.description = source.description;
                    clone.ClearCachedData();
                    clone.modContentPack = content;
                    clone.generated = true;
                    clone.shortHash = 0;
                    clone.index = ushort.MaxValue;
                    clone.ResolveDefNameHash();

                    ApplyStatBases(clone, settings);
                    ApplyStatOffsets(clone, settings);
                    ApplyStatFactors(clone, settings);
                    ApplyApparelTags(clone, settings);
                    ApplyTradeTags(clone, settings);
                    ApplyBodyPartGroups(clone, settings);
                    ApplyThingCategoryOverride(clone, settings);
                    ApplyRecipeUserOverride(clone, settings);
                    ApplyWorkAmount(clone, settings);
                    ApplyCosts(clone, settings);
                    ApplyStuffSettings(clone, settings);
                    PrepareApparelProperties(clone);

                    clone.shortHash = CreateUniqueShortHash(clone.defName, usedHashes);
                    DefDatabase<ThingDef>.Add(clone);
                    clone.PostSetIndices();
                    GeneratedApparelSources[clone] = source;
                    generatedApparelDefs.Add(clone);
                    addedAny = true;
                    Log.Message("[Lilly Apparel Stat Cloner] 의류 Def 생성: " + source.defName + " -> " + clone.defName);
                }
                catch (Exception ex)
                {
                    Log.Error("[Lilly Apparel Stat Cloner] 의류 복제 실패: " + source.defName + "\n" + ex);
                }
            }

            if (addedAny)
            {
                RefreshThingCategoryCaches(generatedApparelDefs);
                GenerateRecipeDefsForApparel(generatedApparelDefs);
                RefreshWorkTableRecipeCaches();
                DefDatabase<ThingDef>.InitializeShortHashDictionary();
                ApparelProperties.ResetStaticData();
                PawnApparelGenerator.Reset();
            }
        }

        /// <summary>
        /// Builds an unregistered apparel Def for the stat preview window.
        /// The source Def and DefDatabase are never modified.
        /// </summary>
        public static ThingDef CreatePreviewApparelDef(ThingDef source, ApparelClonerSettings settings)
        {
            if (source == null || source.apparel == null || settings == null)
                return null;

            settings.EnsureDefaults();

            ThingDef preview = CloneThingDef(source);
            preview.defName = "LillyApparelStatCloner_Preview_" + source.defName;
            preview.label = source.label;
            preview.description = source.description;
            preview.generated = true;
            preview.ClearCachedData();

            // Only settings that can affect the apparel's own stats or its wear coverage
            // are needed here. The preview Def is deliberately not registered.
            ApplyStatBases(preview, settings);
            ApplyStatOffsets(preview, settings);
            ApplyStatFactors(preview, settings);
            ApplyBodyPartGroups(preview, settings);
            PrepareApparelProperties(preview);

            return preview;
        }

        /// <summary>
        /// Applies current crafting cost, work amount and stuff settings to apparel Defs that
        /// have already been generated in this running game. It deliberately does not create
        /// new apparel Defs or change naming, apparel selection, stats, tags or worktable modes.
        /// </summary>
        public static int ApplyImmediateCraftingSettings(ApparelClonerSettings settings, out int updatedRecipeCount)
        {
            updatedRecipeCount = 0;
            if (settings == null || GeneratedApparelSources.Count == 0)
                return 0;

            settings.EnsureDefaults();
            int updatedApparelCount = 0;

            foreach (KeyValuePair<ThingDef, ThingDef> pair in GeneratedApparelSources.ToList())
            {
                ThingDef clone = pair.Key;
                ThingDef source = pair.Value;
                if (clone == null || source == null || clone.apparel == null)
                    continue;

                try
                {
                    // Restore these fields from the source first so switching back to
                    // inheritance removes the previous custom values cleanly.
                    clone.costList = CloneCostList(source.costList);
                    clone.costListForDifficulty = CloneCostListForDifficulty(source.costListForDifficulty);
                    clone.costStuffCount = source.costStuffCount;
                    clone.stuffCategories = source.stuffCategories == null
                        ? new List<StuffCategoryDef>()
                        : new List<StuffCategoryDef>(source.stuffCategories);
                    clone.stuffCategorySummary = source.stuffCategorySummary;

                    ApplyCosts(clone, settings);
                    ApplyStuffSettings(clone, settings);

                    if (clone.recipeMaker != null && source.recipeMaker != null)
                    {
                        clone.recipeMaker.workAmount = settings.UseCustomWorkAmount
                            ? Math.Max(1, settings.CustomWorkAmount)
                            : source.recipeMaker.workAmount;

                        string recipePrefix = "Make_" + clone.defName;
                        List<RecipeDef> recipes = DefDatabase<RecipeDef>.AllDefsListForReading
                            .Where(recipe => recipe != null
                                && (recipe.defName == recipePrefix
                                    || recipe.defName.StartsWith(recipePrefix + "Bulk", StringComparison.Ordinal))
                                && recipe.products != null
                                && recipe.products.Any(product => product != null && product.thingDef == clone))
                            .ToList();

                        foreach (RecipeDef recipe in recipes)
                        {
                            // Rebuild ingredient filters because SetIngredients reads
                            // MadeFromStuff, CostStuffCount, CostList and stuffCategories.
                            recipe.fixedIngredientFilter = new ThingFilter();
                            recipe.productHasIngredientStuff = false;
                            RecipeDefGenerator.SetIngredients(recipe, clone, Math.Max(1, recipe.adjustedCount));
                            recipe.regenerateOnDifficultyChange = clone.costListForDifficulty != null;

                            // Mirror RecipeDefGenerator.CreateRecipeDefFromMaker, including
                            // its adjusted-count handling for stat-derived work amounts.
                            recipe.workAmount = clone.recipeMaker.workAmount * recipe.adjustedCount;
                            if (recipe.adjustedCount != 1 && recipe.workAmount < 0f)
                                recipe.workAmount = recipe.WorkAmountTotal(null) * recipe.adjustedCount;

                            recipe.defaultIngredientFilter = clone.recipeMaker.defaultIngredientFilter;
                            if (RecipePremultipliedSmallIngredients != null)
                                RecipePremultipliedSmallIngredients.SetValue(recipe, null);
                            updatedRecipeCount++;
                        }
                    }

                    updatedApparelCount++;
                }
                catch (Exception ex)
                {
                    Log.Error("[Lilly Apparel Stat Cloner] 즉시 제작 설정 적용 실패: "
                        + clone.defName + "\n" + ex);
                }
            }

            if (updatedApparelCount > 0)
            {
                RefreshWorkTableRecipeCaches();
                Log.Message("[Lilly Apparel Stat Cloner] 즉시 제작 설정 적용: "
                    + updatedApparelCount + "개 의류, " + updatedRecipeCount + "개 레시피");
            }

            return updatedApparelCount;
        }

        public static bool TryGetGeneratedApparelSource(ThingDef generatedApparel, out ThingDef sourceApparel)
        {
            sourceApparel = null;
            return generatedApparel != null
                && GeneratedApparelSources.TryGetValue(generatedApparel, out sourceApparel);
        }

        private static void RefreshThingCategoryCaches(List<ThingDef> generatedApparelDefs)
        {
            var affectedCategories = new HashSet<ThingCategoryDef>();

            foreach (ThingDef apparelDef in generatedApparelDefs)
            {
                if (apparelDef == null || apparelDef.thingCategories == null)
                    continue;

                foreach (ThingCategoryDef category in apparelDef.thingCategories)
                {
                    if (category == null)
                        continue;

                    if (category.childThingDefs == null)
                        category.childThingDefs = new List<ThingDef>();

                    if (!category.childThingDefs.Contains(apparelDef))
                        category.childThingDefs.Add(apparelDef);

                    // Parent categories cache all items from their descendants too.
                    for (ThingCategoryDef current = category; current != null; current = current.parent)
                        affectedCategories.Add(current);
                }
            }

            // The game normally builds these caches before late-generated apparel Defs exist.
            foreach (ThingCategoryDef category in affectedCategories)
                category.ResolveReferences();

            // Rebuild the default storage filter so new storable apparel is included.
            StorageSettings.ResetStaticData();

            Log.Message("[Lilly Apparel Stat Cloner] 보관 필터 카테고리 캐시 갱신: "
                + generatedApparelDefs.Count + "개 복제 의류");
        }

        private static void GenerateRecipeDefsForApparel(List<ThingDef> generatedApparelDefs)
        {
            var generatedSet = new HashSet<ThingDef>(generatedApparelDefs);
            int addedRecipeCount = 0;

            foreach (RecipeDef recipe in RecipeDefGenerator.ImpliedRecipeDefs())
            {
                if (recipe == null || recipe.products == null
                    || !recipe.products.Any(product => product != null && generatedSet.Contains(product.thingDef)))
                    continue;

                if (DefDatabase<RecipeDef>.GetNamedSilentFail(recipe.defName) != null)
                {
                    Log.Warning("[Lilly Apparel Stat Cloner] 같은 이름의 레시피가 이미 존재하여 생성하지 않았습니다: "
                        + recipe.defName);
                    continue;
                }

                try
                {
                    // Late-created apparel Defs miss the normal pre-resolve implied-recipe pass.
                    // Register only recipes that produce this mod's generated apparel.
                    DefGenerator.AddImpliedDef<RecipeDef>(recipe);
                    recipe.ResolveReferences();
                    addedRecipeCount++;
                }
                catch (Exception ex)
                {
                    Log.Error("[Lilly Apparel Stat Cloner] 의류 제작 레시피 등록 실패: "
                        + recipe.defName + "\n" + ex);
                }
            }

            if (addedRecipeCount > 0)
                Log.Message("[Lilly Apparel Stat Cloner] 복제 의류 제작 레시피 등록: " + addedRecipeCount);
        }

        private static void RefreshWorkTableRecipeCaches()
        {
            if (ThingDefAllRecipesCache == null)
                return;

            foreach (ThingDef def in DefDatabase<ThingDef>.AllDefsListForReading)
            {
                if (def != null && def.IsWorkTable)
                    ThingDefAllRecipesCache.SetValue(def, null);
            }
        }

        private static ThingDef CloneThingDef(ThingDef source)
        {
            var clone = (ThingDef)MemberwiseCloneMethod.Invoke(source, null);
            clone.statBases = CloneStatModifiers(source.statBases);
            clone.equippedStatOffsets = CloneStatModifiers(source.equippedStatOffsets);
            clone.tradeTags = source.tradeTags == null ? new List<string>() : new List<string>(source.tradeTags);
            clone.thingCategories = source.thingCategories == null
                ? new List<ThingCategoryDef>() : new List<ThingCategoryDef>(source.thingCategories);
            clone.costList = CloneCostList(source.costList);
            clone.costListForDifficulty = CloneCostListForDifficulty(source.costListForDifficulty);
            clone.stuffCategories = source.stuffCategories == null
                ? new List<StuffCategoryDef>() : new List<StuffCategoryDef>(source.stuffCategories);
            clone.recipeMaker = CloneRecipeMaker(source.recipeMaker);
            clone.modExtensions = source.modExtensions == null ? new List<DefModExtension>() : new List<DefModExtension>(source.modExtensions);

            clone.apparel = (ApparelProperties)MemberwiseCloneMethod.Invoke(source.apparel, null);
            clone.apparel.tags = source.apparel.tags == null ? new List<string>() : new List<string>(source.apparel.tags);
            clone.apparel.bodyPartGroups = source.apparel.bodyPartGroups == null
                ? new List<BodyPartGroupDef>() : new List<BodyPartGroupDef>(source.apparel.bodyPartGroups);
            clone.apparel.layers = source.apparel.layers == null
                ? new List<ApparelLayerDef>() : new List<ApparelLayerDef>(source.apparel.layers);
            clone.apparel.forceEyesVisibleForRotations = source.apparel.forceEyesVisibleForRotations == null
                ? new List<int>() : new List<int>(source.apparel.forceEyesVisibleForRotations);
            return clone;
        }

        private static CostListForDifficulty CloneCostListForDifficulty(CostListForDifficulty source)
        {
            if (source == null) return null;

            var clone = (CostListForDifficulty)MemberwiseCloneMethod.Invoke(source, null);
            clone.costList = CloneCostList(source.costList);
            return clone;
        }

        private static RecipeMakerProperties CloneRecipeMaker(RecipeMakerProperties source)
        {
            if (source == null) return null;

            var clone = (RecipeMakerProperties)MemberwiseCloneMethod.Invoke(source, null);
            clone.recipeUsers = source.recipeUsers == null
                ? null : new List<ThingDef>(source.recipeUsers);
            if (source.defaultIngredientFilter != null)
            {
                clone.defaultIngredientFilter = new ThingFilter();
                clone.defaultIngredientFilter.CopyAllowancesFrom(source.defaultIngredientFilter);
            }
            return clone;
        }

        private static List<StatModifier> CloneStatModifiers(List<StatModifier> source)
        {
            if (source == null) return new List<StatModifier>();
            return source.Select(x => x == null ? null : new StatModifier { stat = x.stat, value = x.value }).ToList();
        }

        private static List<ThingDefCountClass> CloneCostList(List<ThingDefCountClass> source)
        {
            if (source == null) return null;
            return source.Select(x => x == null ? null : new ThingDefCountClass(x.thingDef, x.count) { stuff = x.stuff }).ToList();
        }

        private static void ApplyStatBases(ThingDef clone, ApparelClonerSettings settings)
        {
            foreach (StatValueSetting entry in settings.StatBaseSettings.Where(x => x.Enabled))
            {
                StatDef stat = DefDatabase<StatDef>.GetNamedSilentFail(entry.StatDefName);
                if (stat == null) continue;

                StatModifier existing = clone.statBases.FirstOrDefault(x => x != null && x.stat == stat);
                if (existing != null)
                    existing.value = entry.Value;
                else
                    clone.statBases.Add(new StatModifier { stat = stat, value = entry.Value });
            }
        }

        private static void ApplyStatOffsets(ThingDef clone, ApparelClonerSettings settings)
        {
            foreach (StatValueSetting entry in settings.StatOffsetSettings.Where(x => x.Enabled))
            {
                StatDef stat = DefDatabase<StatDef>.GetNamedSilentFail(entry.StatDefName);
                if (stat == null) continue;
                StatModifier existing = clone.equippedStatOffsets.FirstOrDefault(x => x != null && x.stat == stat);
                if (existing != null) existing.value = entry.Value;
                else clone.equippedStatOffsets.Add(new StatModifier { stat = stat, value = entry.Value });
            }
        }

        private static void ApplyStatFactors(ThingDef clone, ApparelClonerSettings settings)
        {
            List<StatModifier> factors = settings.StatFactorSettings.Where(x => x.Enabled)
                .Select(x => new StatModifier
                {
                    stat = DefDatabase<StatDef>.GetNamedSilentFail(x.StatDefName),
                    value = x.Value
                })
                .Where(x => x.stat != null).ToList();

            clone.modExtensions.RemoveAll(x => x is ApparelStatFactorsExtension);
            if (factors.Count > 0)
                clone.modExtensions.Add(new ApparelStatFactorsExtension { statFactors = factors });
        }

        private static void ApplyApparelTags(ThingDef clone, ApparelClonerSettings settings)
        {
            AddUnique(clone.apparel.tags, settings.ApparelTags);
        }

        private static void ApplyTradeTags(ThingDef clone, ApparelClonerSettings settings)
        {
            if (clone.tradeTags == null) clone.tradeTags = new List<string>();
            AddUnique(clone.tradeTags, settings.TradeTags);
        }

        private static void ApplyBodyPartGroups(ThingDef clone, ApparelClonerSettings settings)
        {
            foreach (string name in settings.BodyPartGroupNames)
            {
                BodyPartGroupDef group = DefDatabase<BodyPartGroupDef>.GetNamedSilentFail(name);
                if (group != null && !clone.apparel.bodyPartGroups.Contains(group))
                    clone.apparel.bodyPartGroups.Add(group);
            }
        }

        private static void ApplyThingCategoryOverride(ThingDef clone, ApparelClonerSettings settings)
        {
            if (!settings.ReplaceThingCategoriesWithLillyCostumesCategory)
                return;

            ThingCategoryDef category = DefDatabase<ThingCategoryDef>.GetNamedSilentFail("Lilly_Costumes_Category");
            if (category == null)
            {
                Log.Warning("[Lilly Apparel Stat Cloner] Lilly_Costumes_Category를 찾지 못해 원본 thingCategories를 유지합니다: "
                    + clone.defName);
                return;
            }

            // Equivalent to an XML thingCategories list with Inherit="False":
            // use only the requested category on the clone, without modifying the source Def.
            clone.thingCategories = new List<ThingCategoryDef> { category };
        }

        private static void ApplyRecipeUserOverride(ThingDef clone, ApparelClonerSettings settings)
        {
            switch (settings.RecipeUserMode)
            {
                case RecipeUserEditMode.KeepOriginal:
                    return;

                case RecipeUserEditMode.None:
                    // A null recipeMaker prevents RecipeDefGenerator from creating Make_<defName>.
                    clone.recipeMaker = null;
                    return;

                case RecipeUserEditMode.Add:
                case RecipeUserEditMode.Replace:
                    if (clone.recipeMaker == null)
                    {
                        Log.Warning("[Lilly Apparel Stat Cloner] 원본 의류에 recipeMaker가 없어 제작대를 수정할 수 없습니다: "
                            + clone.defName);
                        return;
                    }

                    var selectedWorkTables = new List<ThingDef>();
                    foreach (string defName in settings.RecipeUserDefNames)
                    {
                        ThingDef workTable = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
                        if (workTable != null && workTable.IsWorkTable && !selectedWorkTables.Contains(workTable))
                            selectedWorkTables.Add(workTable);
                    }

                    if (settings.RecipeUserMode == RecipeUserEditMode.Replace)
                    {
                        // An empty list intentionally leaves the generated recipe without a worktable.
                        clone.recipeMaker.recipeUsers = selectedWorkTables;
                    }
                    else
                    {
                        if (clone.recipeMaker.recipeUsers == null)
                            clone.recipeMaker.recipeUsers = new List<ThingDef>();

                        foreach (ThingDef workTable in selectedWorkTables)
                            if (!clone.recipeMaker.recipeUsers.Contains(workTable))
                                clone.recipeMaker.recipeUsers.Add(workTable);
                    }
                    return;
            }
        }

        private static void ApplyWorkAmount(ThingDef clone, ApparelClonerSettings settings)
        {
            if (!settings.UseCustomWorkAmount || clone.recipeMaker == null)
                return;

            // RecipeDefGenerator copies RecipeMakerProperties.workAmount to the generated recipe.
            // Only the cloned apparel's recipe maker is changed; the source Def remains untouched.
            clone.recipeMaker.workAmount = Math.Max(1, settings.CustomWorkAmount);
        }

        private static void ApplyStuffSettings(ThingDef clone, ApparelClonerSettings settings)
        {
            if (settings.UseCustomCostStuffCount)
            {
                int count = Math.Max(0, settings.CustomCostStuffCount);
                clone.costStuffCount = count;

                // BuildableDef.CostStuffCount can prefer the difficulty-specific value.
                // Keep that override independent from the source and apply the same custom count.
                if (clone.costListForDifficulty != null)
                    clone.costListForDifficulty.costStuffCount = count;
            }

            if (settings.UseCustomStuffCategories)
            {
                var categories = new List<StuffCategoryDef>();
                foreach (string defName in settings.CustomStuffCategoryDefNames ?? Enumerable.Empty<string>())
                {
                    StuffCategoryDef category = DefDatabase<StuffCategoryDef>.GetNamedSilentFail(defName);
                    if (category == null)
                    {
                        Log.Warning("[Lilly Apparel Stat Cloner] StuffCategoryDef를 찾지 못했습니다: " + defName
                            + " (" + clone.defName + ")");
                        continue;
                    }
                    if (!categories.Contains(category))
                        categories.Add(category);
                }

                if (settings.CustomStuffCategoryDefNames != null
                    && settings.CustomStuffCategoryDefNames.Count > 0 && categories.Count == 0)
                {
                    Log.Warning("[Lilly Apparel Stat Cloner] 유효한 Stuff 카테고리가 없어 원본 카테고리를 유지합니다: "
                        + clone.defName);
                    return;
                }

                clone.stuffCategories = categories;
                // RecipeDefGenerator derives the translated summary from stuffCategories when null.
                clone.stuffCategorySummary = null;
            }
        }

        private static void ApplyCosts(ThingDef clone, ApparelClonerSettings settings)
        {
            // When disabled, retain the cloned source apparel's original costList.
            if (!settings.UseCustomCost) return;

            var customCosts = new List<ThingDefCountClass>();
            foreach (ApparelCostSetting entry in settings.CustomCostMaterials)
            {
                if (entry == null || entry.Count <= 0 || string.IsNullOrWhiteSpace(entry.ThingDefName))
                    continue;

                ThingDef material = DefDatabase<ThingDef>.GetNamedSilentFail(entry.ThingDefName);
                if (material == null)
                {
                    Log.Warning("[Lilly Apparel Stat Cloner] 제작 재료를 찾지 못했습니다: "
                        + entry.ThingDefName + " (" + clone.defName + ")");
                    continue;
                }

                customCosts.Add(new ThingDefCountClass(material, entry.Count));
            }

            if (settings.CustomCostMaterials.Count > 0 && customCosts.Count == 0)
            {
                Log.Warning("[Lilly Apparel Stat Cloner] 유효한 제작 재료가 없어 원본 비용을 유지합니다: " + clone.defName);
                return;
            }

            clone.costList = customCosts;
            clone.costListForDifficulty = null;
        }

        private static void PrepareApparelProperties(ThingDef clone)
        {
            if (ApparelInterferenceCache != null)
                ApparelInterferenceCache.SetValue(clone.apparel, null);
            clone.apparel.PostLoadSpecial(clone);
        }

        private static void AddUnique(List<string> target, IEnumerable<string> values)
        {
            if (target == null) return;
            var seen = new HashSet<string>(target.Where(x => !string.IsNullOrWhiteSpace(x)), StringComparer.Ordinal);
            foreach (string value in values)
            {
                if (!string.IsNullOrWhiteSpace(value) && seen.Add(value.Trim()))
                    target.Add(value.Trim());
            }
        }

        private static ushort CreateUniqueShortHash(string defName, HashSet<ushort> used)
        {
            int candidate = GenText.StableStringHash(defName) % 65535;
            if (candidate < 0) candidate = -candidate;
            ushort hash = (ushort)candidate;
            int attempts = 0;
            while (hash == 0 || used.Contains(hash))
            {
                hash = (ushort)(hash + 1);
                attempts++;
                if (attempts > 65534)
                    throw new InvalidOperationException("ThingDef shortHash 공간이 부족합니다.");
            }
            used.Add(hash);
            return hash;
        }
    }
}
