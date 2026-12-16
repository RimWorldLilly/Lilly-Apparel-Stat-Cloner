using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Lilly.ApparelStatCloner.Settings;
using Lilly.ApparelStatCloner.UI;

namespace Lilly.ApparelStatCloner
{
    public sealed class LillyApparelStatClonerMod : Mod
    {
        public const string HarmonyId = "Lilly.ApparelStatCloner";
        private static bool harmonyPatched;
        private Vector2 settingsScroll;
        private const float SettingsScrollbarReserve = 20f;
        private List<ThingDef> availableCostMaterials;
        private List<ThingDef> availableRecipeWorkTables;
        private string recipeWorkTableSearch = "";
        private readonly Dictionary<string, string> costCountBuffers =
            new Dictionary<string, string>(StringComparer.Ordinal);

        public static LillyApparelStatClonerMod Instance { get; private set; }
        public ApparelClonerSettings Settings { get; }

        public LillyApparelStatClonerMod(ModContentPack content) : base(content)
        {
            Instance = this;
            Settings = GetSettings<ApparelClonerSettings>();
            Settings.EnsureDefaults();

            if (!harmonyPatched)
            {
                new Harmony(HarmonyId).PatchAll(typeof(LillyApparelStatClonerMod).Assembly);
                harmonyPatched = true;
            }
        }

        public override string SettingsCategory()
        {
            return "의류 스탯 복제";
        }

        public override void DoSettingsWindowContents(Rect inRect)
        {
            Settings.EnsureDefaults();

            Rect area = inRect.ContractedBy(4f);
            float estimatedHeight = 360f;
            estimatedHeight += 42f;
            estimatedHeight += 190f;
            if (Settings.RecipeUserMode == RecipeUserEditMode.Add
                || Settings.RecipeUserMode == RecipeUserEditMode.Replace)
                estimatedHeight += 54f + GetAvailableRecipeWorkTables().Count * 28f;
            if (Settings.UseCustomCost)
                estimatedHeight += Settings.CustomCostMaterials.Count * 32f + 72f;
            // Reserve the vertical scrollbar gutter inside the content width. Widgets use
            // viewRect.width for their right edge, so using area.width lets the scrollbar
            // overlap the final 15-20 pixels of buttons, labels and text fields.
            float contentWidth = Mathf.Max(0f, area.width - SettingsScrollbarReserve);
            Rect viewRect = new Rect(0f, 0f, contentWidth, Mathf.Max(area.height, estimatedHeight));
            Widgets.BeginScrollView(area, ref settingsScroll, viewRect);

            float y = 0f;
            float buttonGap = 8f;
            float buttonWidth = (viewRect.width - buttonGap) / 2f;
            Rect apparelButtonRect = new Rect(0f, y, buttonWidth, 30f);
            Rect statButtonRect = new Rect(apparelButtonRect.xMax + buttonGap, y, buttonWidth, 30f);
            if (Widgets.ButtonText(apparelButtonRect, "의류 설정 열기"))
                Find.WindowStack.Add(new ApparelClonerWindow(this));
            if (Widgets.ButtonText(statButtonRect, "스탯 설정"))
                Find.WindowStack.Add(new StatSettingsWindow(this));
            y += 36f;

            Widgets.Label(new Rect(0f, y, viewRect.width, 58f),
                "선택한 원본 의류 ThingDef를 복제해 별도 의류 Def로 등록합니다.\n원본 의류는 변경하지 않으며, 이름과 복제 설정은 게임 재시작 후 반영됩니다.\n의류가 아닌 ThingDef는 처리하지 않습니다.");
            y += 62f;

            Widgets.Label(new Rect(0f, y, 150f, 24f), "Def 이름 앞에 추가할 문자열");
            Rect defNameRect = new Rect(154f, y, Mathf.Max(80f, viewRect.width - 154f), 24f);
            string nextPrefix = Widgets.TextField(defNameRect, Settings.DefNamePrefix);
            if (nextPrefix != Settings.DefNamePrefix)
            {
                Settings.DefNamePrefix = nextPrefix;
                WriteSettings();
            }
            y += 28f;

            Widgets.Label(new Rect(0f, y, 150f, 24f), "Label 뒤에 추가할 문자열");
            Rect labelRect = new Rect(154f, y, Mathf.Max(80f, viewRect.width - 154f), 24f);
            string nextSuffix = Widgets.TextField(labelRect, Settings.LabelSuffix);
            if (nextSuffix != Settings.LabelSuffix)
            {
                Settings.LabelSuffix = nextSuffix;
                WriteSettings();
            }
            y += 30f;

            string previewDefName = Settings.EffectiveDefNamePrefix + "Apparel_CollarShirt";
            Widgets.Label(new Rect(0f, y, viewRect.width, 42f),
                "생성 예시: " + previewDefName + "  |  셔츠" + Settings.EffectiveLabelSuffix);
            TooltipHandler.TipRegion(new Rect(0f, y, viewRect.width, 42f),
                "DefName에는 영문자, 숫자, 밑줄(_)만 반영됩니다. Label 문자열은 입력한 그대로 붙습니다.");
            y += 50f;

            bool replaceCategories = Settings.ReplaceThingCategoriesWithLillyCostumesCategory;
            Rect categoryOptionRect = new Rect(0f, y, viewRect.width, 26f);
            Widgets.CheckboxLabeled(categoryOptionRect,
                "thingCategories를 Lilly_Costumes_Category로 교체", ref replaceCategories);
            if (replaceCategories != Settings.ReplaceThingCategoriesWithLillyCostumesCategory)
            {
                Settings.ReplaceThingCategoriesWithLillyCostumesCategory = replaceCategories;
                WriteSettings();
            }
            TooltipHandler.TipRegion(categoryOptionRect,
                "체크하면 복제 의류의 thingCategories를 Lilly_Costumes_Category 하나로 교체합니다. "
                + "원본 의류 Def의 카테고리는 변경하지 않습니다. 해제하면 원본 카테고리를 유지합니다.");
            y += 32f;

            Widgets.Label(new Rect(0f, y, viewRect.width, 25f), "복제 의류 레시피 제작대");
            y += 27f;

            if (Widgets.RadioButtonLabeled(new Rect(0f, y, viewRect.width, 24f),
                "원본 제작대 설정 유지", Settings.RecipeUserMode == RecipeUserEditMode.KeepOriginal))
            {
                Settings.RecipeUserMode = RecipeUserEditMode.KeepOriginal;
                WriteSettings();
            }
            y += 25f;
            if (Widgets.RadioButtonLabeled(new Rect(0f, y, viewRect.width, 24f),
                "선택한 제작대 추가", Settings.RecipeUserMode == RecipeUserEditMode.Add))
            {
                Settings.RecipeUserMode = RecipeUserEditMode.Add;
                WriteSettings();
            }
            y += 25f;
            if (Widgets.RadioButtonLabeled(new Rect(0f, y, viewRect.width, 24f),
                "선택한 제작대로 교체", Settings.RecipeUserMode == RecipeUserEditMode.Replace))
            {
                Settings.RecipeUserMode = RecipeUserEditMode.Replace;
                WriteSettings();
            }
            y += 25f;
            if (Widgets.RadioButtonLabeled(new Rect(0f, y, viewRect.width, 24f),
                "레시피 제작대 없음", Settings.RecipeUserMode == RecipeUserEditMode.None))
            {
                Settings.RecipeUserMode = RecipeUserEditMode.None;
                WriteSettings();
            }
            y += 27f;

            TooltipHandler.TipRegion(new Rect(0f, y - 104f, viewRect.width, 100f),
                "원본 유지: 원본 의류의 제작대 목록을 그대로 사용합니다.\n"
                + "추가: 선택한 제작대를 원본 목록에 더합니다.\n"
                + "교체: 선택한 제작대만 사용합니다.\n"
                + "없음: 복제 의류의 자동 제작 레시피를 생성하지 않습니다.");

            if (Settings.RecipeUserMode == RecipeUserEditMode.Add
                || Settings.RecipeUserMode == RecipeUserEditMode.Replace)
            {
                List<ThingDef> workTables = GetAvailableRecipeWorkTables();
                int selectedCount = Settings.RecipeUserDefNames.Count(name =>
                    workTables.Any(def => string.Equals(def.defName, name, StringComparison.Ordinal)));
                Widgets.Label(new Rect(0f, y, viewRect.width, 24f),
                    "제작대 선택 (" + selectedCount + "개 선택)");
                y += 25f;

                Rect searchRect = new Rect(0f, y, viewRect.width, 24f);
                recipeWorkTableSearch = Widgets.TextField(searchRect, recipeWorkTableSearch);
                TooltipHandler.TipRegion(searchRect, "제작대 표시 이름 또는 DefName 검색");
                y += 27f;

                string search = recipeWorkTableSearch.Trim();
                foreach (ThingDef workTable in workTables)
                {
                    string label = workTable.label ?? workTable.defName;
                    if (!string.IsNullOrEmpty(search)
                        && label.IndexOf(search, StringComparison.OrdinalIgnoreCase) < 0
                        && workTable.defName.IndexOf(search, StringComparison.OrdinalIgnoreCase) < 0
                        && (workTable.modContentPack?.Name ?? string.Empty)
                            .IndexOf(search, StringComparison.OrdinalIgnoreCase) < 0)
                        continue;

                    bool selected = Settings.RecipeUserDefNames.Contains(workTable.defName);
                    Rect optionRect = new Rect(0f, y, viewRect.width, 24f);
                    Widgets.CheckboxLabeled(optionRect,
                        workTable.LabelCap.ToString() + " [" + workTable.defName + "]", ref selected);
                    if (selected != Settings.RecipeUserDefNames.Contains(workTable.defName))
                    {
                        if (selected)
                            Settings.RecipeUserDefNames.Add(workTable.defName);
                        else
                            Settings.RecipeUserDefNames.RemoveAll(name =>
                                string.Equals(name, workTable.defName, StringComparison.Ordinal));
                        WriteSettings();
                    }

                    TooltipHandler.TipRegion(optionRect,
                        "DefName: " + workTable.defName + "\n출처 모드: "
                        + (workTable.modContentPack?.Name ?? "Core"));
                    y += 25f;
                }
            }
            y += 10f;

            Widgets.Label(new Rect(0f, y, viewRect.width, 25f), "복제 의류 제작 비용");
            y += 27f;
            if (Widgets.RadioButtonLabeled(new Rect(0f, y, viewRect.width, 24f),
                "직접 설정한 재료 사용", Settings.UseCustomCost))
            {
                Settings.UseCustomCost = true;
                WriteSettings();
            }
            y += 25f;
            if (Widgets.RadioButtonLabeled(new Rect(0f, y, viewRect.width, 24f),
                "원본 의류 비용 상속", !Settings.UseCustomCost))
            {
                Settings.UseCustomCost = false;
                WriteSettings();
            }
            y += 28f;

            if (Settings.UseCustomCost)
            {
                Widgets.Label(new Rect(0f, y, viewRect.width, 24f),
                    "재료 목록 (기본값: 천 1개)");
                y += 26f;

                for (int i = 0; i < Settings.CustomCostMaterials.Count; i++)
                {
                    ApparelCostSetting entry = Settings.CustomCostMaterials[i];
                    if (entry == null) continue;

                    ThingDef material = DefDatabase<ThingDef>.GetNamedSilentFail(entry.ThingDefName);
                    string materialLabel = material != null
                        ? material.LabelCap.ToString() + " [" + material.defName + "]"
                        : "찾을 수 없는 재료 [" + entry.ThingDefName + "]";

                    float removeWidth = 28f;
                    float countWidth = 76f;
                    float materialWidth = Mathf.Max(100f, viewRect.width - countWidth - removeWidth - 12f);
                    Rect materialRect = new Rect(0f, y, materialWidth, 26f);
                    Rect countRect = new Rect(materialRect.xMax + 4f, y, countWidth, 26f);
                    Rect removeRect = new Rect(countRect.xMax + 4f, y, removeWidth, 26f);

                    if (Widgets.ButtonText(materialRect, materialLabel))
                        ShowCostMaterialMenu(entry);

                    if (!costCountBuffers.TryGetValue(entry.ThingDefName, out string countBuffer))
                        countBuffer = entry.Count.ToString(CultureInfo.InvariantCulture);
                    GUI.SetNextControlName("LillyApparelStatCloner_CostCount_" + entry.ThingDefName);
                    string changedCount = Widgets.TextField(countRect, countBuffer);
                    costCountBuffers[entry.ThingDefName] = changedCount;
                    if (int.TryParse(changedCount, NumberStyles.Integer, CultureInfo.InvariantCulture, out int count)
                        && count > 0 && count != entry.Count)
                    {
                        entry.Count = count;
                        WriteSettings();
                    }

                    if (Widgets.ButtonText(removeRect, "X"))
                    {
                        Settings.CustomCostMaterials.RemoveAt(i--);
                        costCountBuffers.Remove(entry.ThingDefName);
                        WriteSettings();
                    }
                    TooltipHandler.TipRegion(countRect, "해당 재료의 필요 수량입니다. 1 이상의 정수를 입력합니다.");
                    y += 30f;
                }

                if (Widgets.ButtonText(new Rect(0f, y, viewRect.width, 28f), "재료 추가"))
                    ShowCostMaterialMenu(null);
                y += 32f;

                if (Settings.CustomCostMaterials.Count == 0)
                    Widgets.Label(new Rect(0f, y, viewRect.width, 24f),
                        "재료가 없습니다. 이 상태에서는 제작 비용이 0입니다.");
            }
            else
            {
                Widgets.Label(new Rect(0f, y, viewRect.width, 24f),
                    "선택한 원본 의류의 제작 재료와 수량을 그대로 사용합니다.");
            }

            Widgets.EndScrollView();
        }

        private void ShowCostMaterialMenu(ApparelCostSetting editingEntry)
        {
            List<ThingDef> choices = GetAvailableCostMaterials()
                .Where(material => !Settings.CustomCostMaterials.Any(entry =>
                    entry != null && entry != editingEntry
                    && string.Equals(entry.ThingDefName, material.defName, StringComparison.Ordinal)))
                .ToList();

            var options = new List<FloatMenuOption>();
            foreach (ThingDef material in choices)
            {
                ThingDef captured = material;
                string label = captured.LabelCap.ToString() + " [" + captured.defName + "]";
                options.Add(new FloatMenuOption(label, () => SetCostMaterial(editingEntry, captured)));
            }

            if (options.Count == 0)
            {
                Messages.Message("선택할 수 있는 재료가 없습니다.", MessageTypeDefOf.RejectInput, false);
                return;
            }

            Find.WindowStack.Add(new FloatMenu(options));
        }

        private void SetCostMaterial(ApparelCostSetting editingEntry, ThingDef material)
        {
            if (material == null) return;

            if (editingEntry == null)
            {
                if (Settings.CustomCostMaterials.Any(entry => entry != null && entry.ThingDefName == material.defName))
                    return;

                Settings.CustomCostMaterials.Add(new ApparelCostSetting(material.defName, 1));
            }
            else
            {
                string previousName = editingEntry.ThingDefName;
                if (Settings.CustomCostMaterials.Any(entry => entry != null && entry != editingEntry
                    && entry.ThingDefName == material.defName))
                    return;

                editingEntry.ThingDefName = material.defName;
                costCountBuffers.Remove(previousName);
            }

            WriteSettings();
        }

        private List<ThingDef> GetAvailableRecipeWorkTables()
        {
            if (availableRecipeWorkTables == null)
            {
                availableRecipeWorkTables = DefDatabase<ThingDef>.AllDefsListForReading
                    .Where(def => def != null && def.IsWorkTable)
                    .OrderBy(def => def.label ?? def.defName, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(def => def.defName, StringComparer.Ordinal)
                    .ToList();
            }

            return availableRecipeWorkTables;
        }

        private List<ThingDef> GetAvailableCostMaterials()
        {
            if (availableCostMaterials == null)
            {
                availableCostMaterials = DefDatabase<ThingDef>.AllDefsListForReading
                    .Where(def => def != null
                        && def.category == ThingCategory.Item
                        && def.apparel == null
                        && def.equipmentType == EquipmentType.None)
                    .OrderBy(def => def.label ?? def.defName, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(def => def.defName, StringComparer.Ordinal)
                    .ToList();
            }

            return availableCostMaterials;
        }

        public override void WriteSettings()
        {
            base.WriteSettings();
        }
    }
}
