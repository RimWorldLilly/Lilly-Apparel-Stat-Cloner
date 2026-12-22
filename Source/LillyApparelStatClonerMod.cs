using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Lilly.ApparelStatCloner.Generation;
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
        private readonly Dictionary<string, string> costCountBuffers =
            new Dictionary<string, string>(StringComparer.Ordinal);
        private string globalPresetName = string.Empty;
        private string selectedGlobalPresetName = string.Empty;
        private string workAmountBuffer = string.Empty;
        private string costStuffCountBuffer = string.Empty;
        private List<StuffCategoryDef> availableStuffCategories;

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
            float estimatedHeight = 490f;
            estimatedHeight += 42f;
            estimatedHeight += 245f;
            if (Settings.UseCustomCost)
                estimatedHeight += Settings.CustomCostMaterials.Count * 32f + 72f;
            estimatedHeight += 220f;
            if (Settings.UseCustomStuffCategories)
                estimatedHeight += GetAvailableStuffCategories().Count * 25f + 65f;
            // Reserve the vertical scrollbar gutter inside the content width. Widgets use
            // viewRect.width for their right edge, so using area.width lets the scrollbar
            // overlap the final 15-20 pixels of buttons, labels and text fields.
            float contentWidth = Mathf.Max(0f, area.width - SettingsScrollbarReserve);
            Rect viewRect = new Rect(0f, 0f, contentWidth, Mathf.Max(area.height, estimatedHeight));
            Widgets.BeginScrollView(area, ref settingsScroll, viewRect);

            float y = 0f;
            float buttonGap = 6f;
            float buttonWidth = (viewRect.width - buttonGap * 2f) / 3f;
            Rect apparelButtonRect = new Rect(0f, y, buttonWidth, 30f);
            Rect statButtonRect = new Rect(apparelButtonRect.xMax + buttonGap, y, buttonWidth, 30f);
            Rect workTableButtonRect = new Rect(statButtonRect.xMax + buttonGap, y, buttonWidth, 30f);
            if (Widgets.ButtonText(apparelButtonRect, "의류 설정 열기"))
                Find.WindowStack.Add(new ApparelClonerWindow(this));
            if (Widgets.ButtonText(statButtonRect, "스탯 설정"))
                Find.WindowStack.Add(new StatSettingsWindow(this));
            if (Widgets.ButtonText(workTableButtonRect, "제작대 설정"))
                Find.WindowStack.Add(new RecipeWorkTableSettingsWindow(this));
            y += 36f;

            DrawGlobalPresetControls(viewRect, y);
            y += 56f;

            Widgets.Label(new Rect(0f, y, viewRect.width, 76f),
                "선택한 원본 의류 ThingDef를 복제해 별도 의류 Def로 등록합니다.\n원본 의류는 변경하지 않습니다. 의류 선택, 이름, 스탯, 태그, 제작대 설정은 게임 재시작 후 반영됩니다.\n제작 비용·작업량·Stuff 설정은 아래 버튼으로 현재 복제 의류에 즉시 적용할 수 있습니다.\n의류가 아닌 ThingDef는 처리하지 않습니다.");
            y += 80f;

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

            Widgets.Label(new Rect(0f, y, viewRect.width, 24f),
                "레시피 제작대 모드, 제작대 선택 및 프리셋은 [제작대 설정] 창에서 관리합니다.");
            y += 30f;

            Widgets.Label(new Rect(0f, y, viewRect.width, 25f), "복제 의류 제작 작업량");
            y += 27f;
            if (Widgets.RadioButtonLabeled(new Rect(0f, y, viewRect.width, 24f),
                "원본 의류 작업량 상속", !Settings.UseCustomWorkAmount))
            {
                Settings.UseCustomWorkAmount = false;
                WriteSettings();
            }
            y += 25f;
            if (Widgets.RadioButtonLabeled(new Rect(0f, y, viewRect.width, 24f),
                "직접 설정한 작업량 사용", Settings.UseCustomWorkAmount))
            {
                Settings.UseCustomWorkAmount = true;
                WriteSettings();
            }
            y += 25f;

            if (Settings.UseCustomWorkAmount)
            {
                Widgets.Label(new Rect(0f, y, 150f, 24f), "제작 작업량 (정수)");
                Rect workAmountRect = new Rect(154f, y, Mathf.Max(80f, viewRect.width - 154f), 24f);
                if (string.IsNullOrEmpty(workAmountBuffer))
                    workAmountBuffer = Settings.CustomWorkAmount.ToString(CultureInfo.InvariantCulture);
                GUI.SetNextControlName("LillyApparelStatCloner_WorkAmount");
                string changedWorkAmount = Widgets.TextField(workAmountRect, workAmountBuffer);
                if (changedWorkAmount != workAmountBuffer)
                {
                    workAmountBuffer = changedWorkAmount;
                    if (int.TryParse(changedWorkAmount, NumberStyles.Integer, CultureInfo.InvariantCulture,
                            out int workAmount) && workAmount > 0
                        && workAmount != Settings.CustomWorkAmount)
                    {
                        Settings.CustomWorkAmount = workAmount;
                        WriteSettings();
                    }
                }
                TooltipHandler.TipRegion(workAmountRect,
                    "복제 의류 레시피에 적용할 작업량입니다. 1 이상의 정수를 입력합니다. 값이 클수록 더 많은 제작 작업이 필요합니다.");
                y += 28f;
                Widgets.Label(new Rect(0f, y, viewRect.width, 38f),
                    "원본 의류 Def는 변경하지 않습니다. 원본에 recipeMaker가 없는 의류에는 작업량 설정이 적용되지 않습니다.");
                y += 42f;
            }
            else
            {
                Widgets.Label(new Rect(0f, y, viewRect.width, 24f),
                    "원본 의류의 recipeMaker.workAmount를 그대로 사용합니다.");
                y += 28f;
            }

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

            y += 30f;
            Widgets.Label(new Rect(0f, y, viewRect.width, 25f), "복제 의류 Stuff 설정");
            y += 27f;

            bool useCustomCostStuffCount = Settings.UseCustomCostStuffCount;
            Rect stuffCountToggleRect = new Rect(0f, y, viewRect.width, 25f);
            Widgets.CheckboxLabeled(stuffCountToggleRect,
                "costStuffCount 직접 설정 (원본 값 상속 해제)", ref useCustomCostStuffCount);
            if (useCustomCostStuffCount != Settings.UseCustomCostStuffCount)
            {
                Settings.UseCustomCostStuffCount = useCustomCostStuffCount;
                WriteSettings();
            }
            y += 27f;

            if (Settings.UseCustomCostStuffCount)
            {
                Widgets.Label(new Rect(0f, y, 150f, 24f), "costStuffCount");
                Rect stuffCountRect = new Rect(154f, y, Mathf.Max(80f, viewRect.width - 154f), 24f);
                if (string.IsNullOrEmpty(costStuffCountBuffer))
                    costStuffCountBuffer = Settings.CustomCostStuffCount.ToString(CultureInfo.InvariantCulture);
                GUI.SetNextControlName("LillyApparelStatCloner_CostStuffCount");
                string changedStuffCount = Widgets.TextField(stuffCountRect, costStuffCountBuffer);
                if (changedStuffCount != costStuffCountBuffer)
                {
                    costStuffCountBuffer = changedStuffCount;
                    if (int.TryParse(changedStuffCount, NumberStyles.Integer, CultureInfo.InvariantCulture,
                            out int stuffCount) && stuffCount >= 0
                        && stuffCount != Settings.CustomCostStuffCount)
                    {
                        Settings.CustomCostStuffCount = stuffCount;
                        WriteSettings();
                    }
                }
                TooltipHandler.TipRegion(stuffCountRect,
                    "복제 의류의 costStuffCount 값입니다. 0 이상의 정수를 입력합니다. 기본값은 75입니다.");
                y += 29f;
            }

            bool useCustomStuffCategories = Settings.UseCustomStuffCategories;
            Rect stuffCategoriesToggleRect = new Rect(0f, y, viewRect.width, 25f);
            Widgets.CheckboxLabeled(stuffCategoriesToggleRect,
                "stuffCategories 직접 설정 (원본 목록 상속 해제)", ref useCustomStuffCategories);
            if (useCustomStuffCategories != Settings.UseCustomStuffCategories)
            {
                Settings.UseCustomStuffCategories = useCustomStuffCategories;
                WriteSettings();
            }
            y += 27f;

            if (Settings.UseCustomStuffCategories)
            {
                List<StuffCategoryDef> categories = GetAvailableStuffCategories();
                float actionGap = 4f;
                float actionWidth = (viewRect.width - actionGap) / 2f;
                if (Widgets.ButtonText(new Rect(0f, y, actionWidth, 25f), "Stuff 카테고리 전체 선택"))
                {
                    Settings.CustomStuffCategoryDefNames.Clear();
                    Settings.CustomStuffCategoryDefNames.AddRange(categories.Select(category => category.defName));
                    WriteSettings();
                }
                if (Widgets.ButtonText(new Rect(actionWidth + actionGap, y, actionWidth, 25f), "전체 해제"))
                {
                    Settings.CustomStuffCategoryDefNames.Clear();
                    WriteSettings();
                }
                y += 28f;

                if (categories.Count == 0)
                {
                    Widgets.Label(new Rect(0f, y, viewRect.width, 24f),
                        "현재 로드된 StuffCategoryDef가 없습니다.");
                    y += 25f;
                }
                else
                {
                    foreach (StuffCategoryDef category in categories)
                    {
                        bool selected = Settings.CustomStuffCategoryDefNames.Contains(category.defName);
                        Rect categoryRect = new Rect(0f, y, viewRect.width, 24f);
                        Widgets.CheckboxLabeled(categoryRect,
                            category.LabelCap.ToString() + " [" + category.defName + "]", ref selected);
                        if (selected && !Settings.CustomStuffCategoryDefNames.Contains(category.defName))
                        {
                            Settings.CustomStuffCategoryDefNames.Add(category.defName);
                            WriteSettings();
                        }
                        else if (!selected && Settings.CustomStuffCategoryDefNames.Contains(category.defName))
                        {
                            Settings.CustomStuffCategoryDefNames.Remove(category.defName);
                            WriteSettings();
                        }
                        y += 25f;
                    }
                }

                if (Settings.CustomStuffCategoryDefNames.Count == 0)
                {
                    Widgets.Label(new Rect(0f, y, viewRect.width, 38f),
                        "선택한 Stuff 카테고리가 없습니다. 이 설정을 적용하면 복제 의류에 Stuff 재료를 사용할 수 없습니다.");
                    y += 40f;
                }
            }

            y += 10f;
            if (Widgets.ButtonText(new Rect(0f, y, viewRect.width, 32f),
                "현재 생성된 복제 의류에 제작 설정 즉시 적용"))
            {
                WriteSettings();
                int updatedRecipes;
                int updatedApparel = ApparelDefGenerator.ApplyImmediateCraftingSettings(Settings, out updatedRecipes);
                if (updatedApparel > 0)
                {
                    Messages.Message(
                        "즉시 적용 완료: 복제 의류 " + updatedApparel + "개, 제작 레시피 " + updatedRecipes
                        + "개. 제작 레시피의 재료 허용 범위와 작업량을 갱신했습니다.",
                        MessageTypeDefOf.PositiveEvent, false);
                }
                else
                {
                    Messages.Message(
                        "현재 게임에서 즉시 갱신할 복제 의류가 없습니다. 의류 복제 설정을 확인하세요.",
                        MessageTypeDefOf.RejectInput, false);
                }
            }
            y += 36f;
            Widgets.Label(new Rect(0f, y, viewRect.width, 40f),
                "즉시 적용 범위: 제작 재료, costStuffCount, stuffCategories, 제작 작업량.\n의류 선택·Def 이름·스탯·태그·제작대 모드 변경은 게임 재시작이 필요합니다.");
            y += 44f;

            Widgets.EndScrollView();
        }


        private void DrawGlobalPresetControls(Rect viewRect, float y)
        {
            Widgets.Label(new Rect(0f, y, viewRect.width, 20f), "전체 설정 프리셋");
            float controlsY = y + 21f;
            const float gap = 4f;
            float saveWidth = Mathf.Min(50f, viewRect.width * 0.14f);
            float deleteWidth = Mathf.Min(42f, viewRect.width * 0.12f);
            float loadWidth = Mathf.Min(142f, Mathf.Max(76f, viewRect.width * 0.28f));
            float infoWidth = Mathf.Min(52f, viewRect.width * 0.12f);
            float nameWidth = Mathf.Max(60f,
                viewRect.width - saveWidth - loadWidth - deleteWidth - infoWidth - gap * 4f);

            Rect nameRect = new Rect(0f, controlsY, nameWidth, 25f);
            globalPresetName = Widgets.TextField(nameRect, globalPresetName);
            TooltipHandler.TipRegion(nameRect,
                "전체 설정 프리셋 이름입니다. 현재 선택 의류, 이름 접두사/접미사, 제작 비용·작업량·Stuff 설정, "
                + "스탯, 의류 태그/착용 부위, 레시피 모드와 제작대 선택을 함께 저장합니다.");

            Rect saveRect = new Rect(nameRect.xMax + gap, controlsY, saveWidth, 25f);
            if (Widgets.ButtonText(saveRect, "저장"))
                SaveGlobalSettingsPreset();

            Rect loadRect = new Rect(saveRect.xMax + gap, controlsY, loadWidth, 25f);
            if (Widgets.ButtonText(loadRect, "불러오기"))
                OpenGlobalSettingsPresetMenu();

            Rect deleteRect = new Rect(loadRect.xMax + gap, controlsY, deleteWidth, 25f);
            if (Widgets.ButtonText(deleteRect, "삭제"))
                DeleteGlobalSettingsPreset();

            Rect infoRect = new Rect(deleteRect.xMax + gap, controlsY,
                Mathf.Max(0f, viewRect.width - deleteRect.xMax - gap), 25f);
            Widgets.Label(infoRect, Settings.GlobalSettingsPresets.Count + "개");
            TooltipHandler.TipRegion(infoRect,
                "저장된 전체 설정 프리셋 수입니다. 개별 창의 프리셋 목록은 전체 프리셋에 포함되지 않으며, "
                + "전체 프리셋을 불러와도 그대로 유지됩니다.");
        }

        private void SaveGlobalSettingsPreset()
        {
            string name = (globalPresetName ?? string.Empty).Trim();
            if (name.Length == 0)
            {
                Messages.Message("전체 프리셋 이름을 입력하세요.", MessageTypeDefOf.RejectInput, false);
                return;
            }

            GlobalSettingsPreset preset = Settings.GlobalSettingsPresets.FirstOrDefault(item =>
                string.Equals(item.Name, name, StringComparison.OrdinalIgnoreCase));
            if (preset == null)
            {
                preset = new GlobalSettingsPreset();
                Settings.GlobalSettingsPresets.Add(preset);
            }

            preset.CaptureFrom(Settings, name);
            globalPresetName = name;
            selectedGlobalPresetName = name;
            WriteSettings();
            Messages.Message("전체 설정 프리셋을 저장했습니다: " + name, MessageTypeDefOf.PositiveEvent, false);
        }

        private void OpenGlobalSettingsPresetMenu()
        {
            if (Settings.GlobalSettingsPresets.Count == 0)
            {
                Messages.Message("저장된 전체 설정 프리셋이 없습니다.", MessageTypeDefOf.RejectInput, false);
                return;
            }

            List<FloatMenuOption> options = Settings.GlobalSettingsPresets
                .Where(item => item != null && !string.IsNullOrWhiteSpace(item.Name))
                .OrderBy(item => item.Name, StringComparer.OrdinalIgnoreCase)
                .Select(item => new FloatMenuOption(item.Name, () => LoadGlobalSettingsPreset(item)))
                .ToList();

            if (options.Count == 0)
            {
                Messages.Message("불러올 수 있는 전체 설정 프리셋이 없습니다.", MessageTypeDefOf.RejectInput, false);
                return;
            }

            Find.WindowStack.Add(new FloatMenu(options));
        }

        private void LoadGlobalSettingsPreset(GlobalSettingsPreset preset)
        {
            if (preset == null) return;

            Settings.EnsureDefaults();
            preset.ApplyTo(Settings);
            Settings.EnsureDefaults();
            costCountBuffers.Clear();
            workAmountBuffer = Settings.CustomWorkAmount.ToString(CultureInfo.InvariantCulture);
            costStuffCountBuffer = Settings.CustomCostStuffCount.ToString(CultureInfo.InvariantCulture);

            globalPresetName = preset.Name;
            selectedGlobalPresetName = preset.Name;
            WriteSettings();

            Messages.Message(
                "전체 설정 프리셋을 불러왔습니다: " + preset.Name
                + " 제작 비용·작업량·Stuff 변경은 [현재 생성된 복제 의류에 제작 설정 즉시 적용] 버튼으로 반영할 수 있습니다. "
                + "의류 선택·이름·스탯·태그·제작대 변경은 게임 재시작 후 반영됩니다.",
                MessageTypeDefOf.PositiveEvent, false);
        }

        private void DeleteGlobalSettingsPreset()
        {
            if (string.IsNullOrWhiteSpace(selectedGlobalPresetName)) return;

            GlobalSettingsPreset preset = Settings.GlobalSettingsPresets.FirstOrDefault(item =>
                string.Equals(item.Name, selectedGlobalPresetName, StringComparison.OrdinalIgnoreCase));
            if (preset == null)
            {
                selectedGlobalPresetName = string.Empty;
                return;
            }

            Settings.GlobalSettingsPresets.Remove(preset);
            selectedGlobalPresetName = string.Empty;
            globalPresetName = string.Empty;
            WriteSettings();
            Messages.Message("전체 설정 프리셋을 삭제했습니다: " + preset.Name, MessageTypeDefOf.PositiveEvent, false);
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

        private List<StuffCategoryDef> GetAvailableStuffCategories()
        {
            if (availableStuffCategories == null)
            {
                availableStuffCategories = DefDatabase<StuffCategoryDef>.AllDefsListForReading
                    .Where(def => def != null)
                    .OrderBy(def => def.label ?? def.defName, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(def => def.defName, StringComparer.Ordinal)
                    .ToList();
            }

            return availableStuffCategories;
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
