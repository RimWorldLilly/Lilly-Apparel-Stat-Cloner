using System;
using System.Collections.Generic;
using System.Linq;
using Lilly.ApparelStatCloner.Settings;
using RimWorld;
using UnityEngine;
using Verse;

namespace Lilly.ApparelStatCloner.UI
{
    /// <summary>
    /// Dedicated recipe worktable selector and independent preset manager.
    /// </summary>
    public sealed class RecipeWorkTableSettingsWindow : Window
    {
        private const float RowHeight = 27f;

        private readonly LillyApparelStatClonerMod mod;
        private readonly ApparelClonerSettings settings;
        private readonly List<ThingDef> allWorkTables;
        private Vector2 scroll;
        private string searchText = string.Empty;
        private string presetName = string.Empty;
        private string selectedPresetName = string.Empty;

        public RecipeWorkTableSettingsWindow(LillyApparelStatClonerMod mod)
        {
            this.mod = mod;
            settings = mod.Settings;
            settings.EnsureDefaults();

            allWorkTables = DefDatabase<ThingDef>.AllDefsListForReading
                .Where(def => def != null && def.IsWorkTable)
                .OrderBy(def => def.modContentPack?.Name ?? "Core", StringComparer.OrdinalIgnoreCase)
                .ThenBy(def => def.label ?? def.defName, StringComparer.OrdinalIgnoreCase)
                .ThenBy(def => def.defName, StringComparer.Ordinal)
                .ToList();

            forcePause = true;
            absorbInputAroundWindow = true;
            closeOnClickedOutside = false;
            doCloseX = true;
            doCloseButton = false;
            draggable = false;
            resizeable = false;
            preventCameraMotion = true;
        }

        public override Vector2 InitialSize => new Vector2(
            Mathf.Min(global::Verse.UI.screenWidth, Mathf.Max(760f, global::Verse.UI.screenWidth * 0.84f)),
            Mathf.Min(global::Verse.UI.screenHeight, Mathf.Max(560f, global::Verse.UI.screenHeight * 0.84f)));

        protected override float Margin => 0f;

        public override void DoWindowContents(Rect inRect)
        {
            Widgets.DrawMenuSection(inRect);
            Rect content = inRect.ContractedBy(10f);
            Widgets.Label(new Rect(content.x, content.y, content.width, 26f), "레시피 제작대 설정");

            float modeY = content.y + 30f;
            float modeGap = 5f;
            float modeWidth = Mathf.Max(1f, (content.width - modeGap * 3f) / 4f);
            DrawModeButton(new Rect(content.x, modeY, modeWidth, 28f), "원본 유지", RecipeUserEditMode.KeepOriginal);
            DrawModeButton(new Rect(content.x + (modeWidth + modeGap), modeY, modeWidth, 28f), "선택 제작대 추가", RecipeUserEditMode.Add);
            DrawModeButton(new Rect(content.x + (modeWidth + modeGap) * 2f, modeY, modeWidth, 28f), "선택 제작대로 교체", RecipeUserEditMode.Replace);
            DrawModeButton(new Rect(content.x + (modeWidth + modeGap) * 3f, modeY, modeWidth, 28f), "레시피 없음", RecipeUserEditMode.None);

            Rect descriptionRect = new Rect(content.x, modeY + 29f, content.width, 36f);
            Widgets.Label(descriptionRect, GetModeDescription());
            TooltipHandler.TipRegion(descriptionRect,
                "원본 유지: 원본 의류의 recipeUsers를 유지합니다.\n"
                + "추가: 선택한 제작대를 원본 목록에 더합니다.\n"
                + "교체: 선택한 제작대만 사용합니다.\n"
                + "레시피 없음: 복제 의류에 자동 제작 레시피를 만들지 않습니다.");

            float presetY = modeY + 68f;
            DrawPresetControls(content, presetY);

            float searchY = presetY + 31f;
            Rect searchRect = new Rect(content.x, searchY, content.width * 0.48f, 25f);
            searchText = Widgets.TextField(searchRect, searchText);
            TooltipHandler.TipRegion(searchRect, "제작대 이름, DefName 또는 출처 모드 이름으로 검색합니다.");

            List<ThingDef> visible = GetVisibleWorkTables();
            int selectedCount = visible.Count(def => settings.RecipeUserDefNames.Contains(def.defName));
            Rect countRect = new Rect(searchRect.xMax + 8f, searchY,
                content.width - searchRect.width - 8f, 25f);
            Widgets.Label(countRect,
                "검색 결과 " + visible.Count + " / 전체 " + allWorkTables.Count
                + " · 검색 결과 중 선택 " + selectedCount);

            float buttonsY = searchY + 28f;
            float buttonWidth = (content.width - 6f) / 2f;
            if (Widgets.ButtonText(new Rect(content.x, buttonsY, buttonWidth, 24f), "검색 결과 전체 선택"))
                SetVisibleWorkTables(true, visible);
            if (Widgets.ButtonText(new Rect(content.x + buttonWidth + 6f, buttonsY, buttonWidth, 24f),
                "검색 결과 전체 해제"))
                SetVisibleWorkTables(false, visible);

            Rect scrollRect = new Rect(content.x, buttonsY + 28f, content.width,
                content.yMax - (buttonsY + 30f));
            float viewWidth = Mathf.Max(0f, scrollRect.width - 16f);
            Rect viewRect = new Rect(0f, 0f, viewWidth,
                Mathf.Max(scrollRect.height, visible.Count * RowHeight));

            Widgets.BeginScrollView(scrollRect, ref scroll, viewRect);
            int first = Mathf.Clamp(Mathf.FloorToInt(scroll.y / RowHeight), 0, visible.Count);
            int last = Mathf.Clamp(Mathf.CeilToInt((scroll.y + scrollRect.height) / RowHeight) + 1,
                first, visible.Count);
            for (int i = first; i < last; i++)
            {
                ThingDef workTable = visible[i];
                bool selected = settings.RecipeUserDefNames.Contains(workTable.defName);
                Rect rowRect = new Rect(0f, i * RowHeight, viewRect.width, RowHeight);
                string modName = workTable.modContentPack?.Name ?? "Core";
                Widgets.CheckboxLabeled(rowRect,
                    workTable.LabelCap + " [" + workTable.defName + "] — " + modName, ref selected);

                if (selected && !settings.RecipeUserDefNames.Contains(workTable.defName))
                {
                    settings.RecipeUserDefNames.Add(workTable.defName);
                    mod.WriteSettings();
                }
                else if (!selected && settings.RecipeUserDefNames.Contains(workTable.defName))
                {
                    settings.RecipeUserDefNames.RemoveAll(name =>
                        string.Equals(name, workTable.defName, StringComparison.Ordinal));
                    mod.WriteSettings();
                }

                TooltipHandler.TipRegion(rowRect,
                    "DefName: " + workTable.defName + "\n출처 모드: " + modName
                    + "\nPackageId: " + (workTable.modContentPack?.PackageId ?? "Ludeon.Core"));
            }
            Widgets.EndScrollView();
        }

        public override void PreClose()
        {
            base.PreClose();
            mod.WriteSettings();
        }

        private void DrawModeButton(Rect rect, string label, RecipeUserEditMode mode)
        {
            bool selected = settings.RecipeUserMode == mode;
            if (Widgets.RadioButtonLabeled(rect, label, selected) && !selected)
            {
                settings.RecipeUserMode = mode;
                mod.WriteSettings();
            }
        }

        private string GetModeDescription()
        {
            switch (settings.RecipeUserMode)
            {
                case RecipeUserEditMode.Add:
                    return "선택한 제작대를 원본 의류의 제작대 목록에 추가합니다.";
                case RecipeUserEditMode.Replace:
                    return "선택한 제작대만 복제 의류의 제작대로 사용합니다.";
                case RecipeUserEditMode.None:
                    return "복제 의류의 자동 제작 레시피를 생성하지 않습니다.";
                default:
                    return "원본 의류의 제작대 설정을 그대로 유지합니다.";
            }
        }

        private void DrawPresetControls(Rect content, float y)
        {
            const float gap = 5f;
            float nameWidth = Mathf.Min(260f, content.width * 0.3f);
            float menuWidth = Mathf.Min(220f, content.width * 0.25f);
            Rect nameRect = new Rect(content.x, y, nameWidth, 25f);
            presetName = Widgets.TextField(nameRect, presetName);
            TooltipHandler.TipRegion(nameRect, "현재 제작대 모드와 선택 목록을 저장할 프리셋 이름");

            Rect saveRect = new Rect(nameRect.xMax + gap, y, 55f, 25f);
            if (Widgets.ButtonText(saveRect, "저장")) SavePreset();

            Rect menuRect = new Rect(saveRect.xMax + gap, y, menuWidth, 25f);
            if (Widgets.ButtonText(menuRect,
                string.IsNullOrEmpty(selectedPresetName) ? "프리셋 불러오기" : selectedPresetName))
                OpenPresetMenu();

            Rect deleteRect = new Rect(menuRect.xMax + gap, y, 55f, 25f);
            if (Widgets.ButtonText(deleteRect, "삭제")) DeleteSelectedPreset();

            Rect infoRect = new Rect(deleteRect.xMax + gap, y,
                Mathf.Max(0f, content.xMax - deleteRect.xMax - gap), 25f);
            Widgets.Label(infoRect, settings.RecipeWorkTablePresets.Count + "개 저장됨");
        }

        private List<ThingDef> GetVisibleWorkTables()
        {
            string query = (searchText ?? string.Empty).Trim();
            if (query.Length == 0) return allWorkTables;

            return allWorkTables.Where(def =>
            {
                string label = def.LabelCap.ToString();
                string defName = def.defName ?? string.Empty;
                string modName = def.modContentPack?.Name ?? string.Empty;
                return label.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0
                    || defName.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0
                    || modName.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
            }).ToList();
        }

        private void SetVisibleWorkTables(bool enabled, List<ThingDef> visible)
        {
            foreach (ThingDef workTable in visible)
            {
                if (enabled)
                {
                    if (!settings.RecipeUserDefNames.Contains(workTable.defName))
                        settings.RecipeUserDefNames.Add(workTable.defName);
                }
                else
                {
                    settings.RecipeUserDefNames.RemoveAll(name =>
                        string.Equals(name, workTable.defName, StringComparison.Ordinal));
                }
            }
            mod.WriteSettings();
        }

        private void SavePreset()
        {
            string name = (presetName ?? string.Empty).Trim();
            if (name.Length == 0)
            {
                Messages.Message("프리셋 이름을 입력하세요.", MessageTypeDefOf.RejectInput, false);
                return;
            }

            RecipeWorkTablePreset preset = settings.RecipeWorkTablePresets.FirstOrDefault(item =>
                string.Equals(item.Name, name, StringComparison.OrdinalIgnoreCase));
            if (preset == null)
            {
                preset = new RecipeWorkTablePreset();
                settings.RecipeWorkTablePresets.Add(preset);
            }

            preset.Name = name;
            preset.Mode = settings.RecipeUserMode;
            preset.WorkTableDefNames = settings.RecipeUserDefNames
                .Where(value => !string.IsNullOrWhiteSpace(value))
                .Distinct(StringComparer.Ordinal)
                .ToList();

            presetName = name;
            selectedPresetName = name;
            mod.WriteSettings();
        }

        private void OpenPresetMenu()
        {
            if (settings.RecipeWorkTablePresets.Count == 0)
            {
                Messages.Message("저장된 제작대 프리셋이 없습니다.", MessageTypeDefOf.RejectInput, false);
                return;
            }

            var options = settings.RecipeWorkTablePresets
                .OrderBy(item => item.Name, StringComparer.OrdinalIgnoreCase)
                .Select(item => new FloatMenuOption(item.Name, () => LoadPreset(item)))
                .ToList();
            Find.WindowStack.Add(new FloatMenu(options));
        }

        private void LoadPreset(RecipeWorkTablePreset preset)
        {
            if (preset == null) return;

            settings.RecipeUserMode = preset.Mode;
            settings.RecipeUserDefNames.Clear();
            if (preset.WorkTableDefNames != null)
                settings.RecipeUserDefNames.AddRange(preset.WorkTableDefNames
                    .Where(value => !string.IsNullOrWhiteSpace(value))
                    .Distinct(StringComparer.Ordinal));

            presetName = preset.Name;
            selectedPresetName = preset.Name;
            scroll = Vector2.zero;
            mod.WriteSettings();
        }

        private void DeleteSelectedPreset()
        {
            if (string.IsNullOrEmpty(selectedPresetName)) return;

            RecipeWorkTablePreset preset = settings.RecipeWorkTablePresets.FirstOrDefault(item =>
                string.Equals(item.Name, selectedPresetName, StringComparison.OrdinalIgnoreCase));
            if (preset == null) return;

            settings.RecipeWorkTablePresets.Remove(preset);
            selectedPresetName = string.Empty;
            mod.WriteSettings();
        }
    }
}
