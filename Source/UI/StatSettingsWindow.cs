using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Lilly.ApparelStatCloner.Settings;
using Lilly.ApparelStatCloner.Generation;
using RimWorld;
using UnityEngine;
using Verse;

namespace Lilly.ApparelStatCloner.UI
{
    /// <summary>
    /// Unified StatDef settings and apparel tag editor.
    /// Each StatDef is displayed once, with independent Base, Factor and Offset controls.
    /// </summary>
    public sealed class StatSettingsWindow : Window
    {
        private const float PaneGap = 6f;
        private const float RowHeight = 34f;
        private const float CategoryHeaderHeight = 27f;
        private const float BodyPartModHeaderHeight = 25f;
        private const string AllStatModsFilter = "__ALL_STAT_MODS__";
        private const string UnclassifiedStatCategoryKey = "__UNCLASSIFIED_STAT_CATEGORY__";

        private readonly LillyApparelStatClonerMod mod;
        private readonly ApparelClonerSettings settings;
        private readonly List<string> allTradeTags;
        private readonly List<BodyPartGroupDef> allBodyPartGroups;
        private readonly List<BodyPartModGroup> bodyPartModGroups;
        private readonly List<string> allStatDefNames = new List<string>();

        private readonly Dictionary<string, StatValueSetting> baseSettingsByName =
            new Dictionary<string, StatValueSetting>(StringComparer.Ordinal);
        private readonly Dictionary<string, StatValueSetting> factorSettingsByName =
            new Dictionary<string, StatValueSetting>(StringComparer.Ordinal);
        private readonly Dictionary<string, StatValueSetting> offsetSettingsByName =
            new Dictionary<string, StatValueSetting>(StringComparer.Ordinal);

        private readonly List<StatModFilter> statModFilters = new List<StatModFilter>();
        private readonly Dictionary<string, string> statModByDefName =
            new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly Dictionary<string, string> statModLabels =
            new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly Dictionary<string, int> statCountsByMod =
            new Dictionary<string, int>(StringComparer.Ordinal);

        private string selectedStatModFilter = AllStatModsFilter;
        private string searchText = string.Empty;
        private string statPresetName = string.Empty;
        private string selectedStatPresetName = string.Empty;
        private string newApparelTag = string.Empty;
        private string newTradeTag = string.Empty;

        private Vector2 modeScroll;
        private Vector2 statScroll;
        private Vector2 apparelTagScroll;
        private Vector2 tradeTagScroll;
        private Vector2 bodyPartScroll;

        private readonly Dictionary<string, bool> collapsedStatCategories =
            new Dictionary<string, bool>(StringComparer.Ordinal);
        private readonly Dictionary<string, bool> collapsedBodyPartMods =
            new Dictionary<string, bool>(StringComparer.Ordinal);

        private readonly Dictionary<string, string> numericBuffers =
            new Dictionary<string, string>(StringComparer.Ordinal);

        public StatSettingsWindow(LillyApparelStatClonerMod mod)
        {
            this.mod = mod;
            settings = mod.Settings;
            settings.EnsureDefaults();

            allTradeTags = ApparelTradeTagUtility.DiscoverAllTradeTags()
                .Concat(settings.TradeTags ?? new List<string>())
                .Concat(settings.DisabledTradeTags ?? new List<string>())
                .Where(tag => !string.IsNullOrWhiteSpace(tag))
                .Distinct(StringComparer.Ordinal)
                .OrderBy(tag => tag, StringComparer.OrdinalIgnoreCase)
                .ToList();

            allBodyPartGroups = DefDatabase<BodyPartGroupDef>.AllDefsListForReading
                .OrderBy(group => group.label ?? group.defName, StringComparer.OrdinalIgnoreCase)
                .ThenBy(group => group.defName, StringComparer.Ordinal)
                .ToList();
            bodyPartModGroups = BuildBodyPartModGroups(allBodyPartGroups);

            BuildStatSettingsLookup();
            BuildStatModFilters();

            forcePause = true;
            absorbInputAroundWindow = true;
            closeOnClickedOutside = false;
            doCloseX = true;
            doCloseButton = false;
            draggable = false;
            resizeable = false;
            preventCameraMotion = true;
        }

        public override Vector2 InitialSize => new Vector2(global::Verse.UI.screenWidth, global::Verse.UI.screenHeight);
        protected override float Margin => 0f;

        public override void DoWindowContents(Rect inRect)
        {
            Widgets.DrawMenuSection(inRect);
            Rect content = inRect.ContractedBy(8f);
            Widgets.Label(new Rect(content.x, content.y, Mathf.Max(0f, content.width - 142f), 25f),
                "스탯 및 의류 태그 설정");
            Rect previewButtonRect = new Rect(content.xMax - 136f, content.y, 136f, 25f);
            if (Widgets.ButtonText(previewButtonRect, "통계 미리보기"))
                Find.WindowStack.Add(new StatPreviewWindow(mod));

            Rect searchRect = new Rect(content.x, content.y + 27f,
                Mathf.Min(440f, content.width * 0.36f), 25f);
            GUI.SetNextControlName("LillyApparelStatCloner_UnifiedStatSearch");
            searchText = Widgets.TextField(searchRect, searchText);
            TooltipHandler.TipRegion(searchRect,
                "표시 이름, StatDefName 또는 설명을 검색합니다. 선택한 모드와 함께 필터링됩니다.");

            List<string> visibleStatNames = allStatDefNames.Where(IsVisible).ToList();
            int baseEnabled = baseSettingsByName.Values.Count(entry => entry.Enabled);
            int factorEnabled = factorSettingsByName.Values.Count(entry => entry.Enabled);
            int offsetEnabled = offsetSettingsByName.Values.Count(entry => entry.Enabled);
            Widgets.Label(new Rect(searchRect.xMax + 12f, searchRect.y, content.width - searchRect.width - 12f, 25f),
                "StatDef " + allStatDefNames.Count + "개"
                + "  |  표시 " + visibleStatNames.Count + "개"
                + "  |  Base " + baseEnabled
                + "  |  Factor " + factorEnabled
                + "  |  Offset " + offsetEnabled
                + "  |  모드: " + GetStatModFilterLabel(selectedStatModFilter));

            DrawStatPresetControls(content, content.y + 55f);

            float paneY = content.y + 86f;
            float paneHeight = Mathf.Max(100f, content.yMax - paneY);
            // Eight equal width units: Mod (1), Stat table (4), and each tag panel (1).
            float unitWidth = Mathf.Max(1f, (content.width - PaneGap * 4f) / 8f);
            float x = content.x;

            Rect modeRect = new Rect(x, paneY, unitWidth, paneHeight);
            x = modeRect.xMax + PaneGap;
            Rect statRect = new Rect(x, paneY, unitWidth * 4f, paneHeight);
            x = statRect.xMax + PaneGap;
            Rect apparelRect = new Rect(x, paneY, unitWidth, paneHeight);
            x = apparelRect.xMax + PaneGap;
            Rect tradeRect = new Rect(x, paneY, unitWidth, paneHeight);
            x = tradeRect.xMax + PaneGap;
            Rect bodyPartRect = new Rect(x, paneY, unitWidth, paneHeight);

            DrawModePane(modeRect);
            DrawStatSettingsPane(statRect, visibleStatNames);
            DrawApparelTagsPane(apparelRect);
            DrawTradeTagsPane(tradeRect);
            DrawBodyPartGroupsPane(bodyPartRect);
        }

        public override void PreClose()
        {
            base.PreClose();
            mod.WriteSettings();
        }

        private void DrawStatPresetControls(Rect content, float y)
        {
            const float gap = 5f;
            float nameWidth = Mathf.Min(230f, content.width * 0.25f);
            float menuWidth = Mathf.Min(185f, content.width * 0.2f);
            Rect nameRect = new Rect(content.x, y, nameWidth, 25f);
            statPresetName = Widgets.TextField(nameRect, statPresetName);
            TooltipHandler.TipRegion(nameRect,
                "전체 스탯 프리셋 이름입니다. 카테고리 헤더의 프리셋 저장에도 이 이름을 사용합니다.");

            Rect saveRect = new Rect(nameRect.xMax + gap, y, 55f, 25f);
            if (Widgets.ButtonText(saveRect, "저장")) SaveStatSettingsPreset();

            Rect menuRect = new Rect(saveRect.xMax + gap, y, menuWidth, 25f);
            if (Widgets.ButtonText(menuRect,
                string.IsNullOrEmpty(selectedStatPresetName) ? "프리셋 불러오기" : selectedStatPresetName))
                OpenStatPresetMenu();

            Rect deleteRect = new Rect(menuRect.xMax + gap, y, 55f, 25f);
            if (Widgets.ButtonText(deleteRect, "삭제")) DeleteSelectedStatPreset();

            Rect infoRect = new Rect(deleteRect.xMax + gap, y,
                Mathf.Max(0f, content.xMax - deleteRect.xMax - gap), 25f);
            Widgets.Label(infoRect, settings.StatSettingsPresets.Count + "개 저장됨");
            TooltipHandler.TipRegion(infoRect,
                "Base/Factor/Offset, Apparel Tags, Trade Tags, Covered Body Parts와 접힘 상태를 저장합니다.");
        }

        private void OpenStatPresetMenu()
        {
            if (settings.StatSettingsPresets.Count == 0)
            {
                Messages.Message("저장된 스탯 프리셋이 없습니다.", MessageTypeDefOf.RejectInput, false);
                return;
            }

            var options = settings.StatSettingsPresets
                .OrderBy(preset => preset.Name, StringComparer.OrdinalIgnoreCase)
                .Select(preset => new FloatMenuOption(preset.Name, () =>
                {
                    statPresetName = preset.Name;
                    selectedStatPresetName = preset.Name;
                    LoadStatSettingsPreset(preset);
                }))
                .ToList();
            Find.WindowStack.Add(new FloatMenu(options));
        }

        private void SaveStatSettingsPreset()
        {
            string name = (statPresetName ?? string.Empty).Trim();
            if (name.Length == 0)
            {
                Messages.Message("프리셋 이름을 입력하세요.", MessageTypeDefOf.RejectInput, false);
                return;
            }

            StatSettingsPreset preset = settings.StatSettingsPresets.FirstOrDefault(item =>
                string.Equals(item.Name, name, StringComparison.OrdinalIgnoreCase));
            if (preset == null)
            {
                preset = new StatSettingsPreset();
                settings.StatSettingsPresets.Add(preset);
            }

            preset.Name = name;
            preset.StatBaseSettings = CloneStatSettings(settings.StatBaseSettings);
            preset.StatFactorSettings = CloneStatSettings(settings.StatFactorSettings);
            preset.StatOffsetSettings = CloneStatSettings(settings.StatOffsetSettings);
            preset.ApparelTags = CloneStrings(settings.ApparelTags);
            preset.TradeTags = CloneStrings(settings.TradeTags);
            preset.DisabledTradeTags = CloneStrings(settings.DisabledTradeTags);
            preset.BodyPartGroupNames = CloneStrings(settings.BodyPartGroupNames);
            preset.DisabledBodyPartGroupNames = CloneStrings(settings.DisabledBodyPartGroupNames);
            preset.SelectedStatModFilter = selectedStatModFilter;
            preset.SearchText = searchText;
            preset.CollapsedCategoryDefNames = collapsedStatCategories
                .Where(pair => pair.Value).Select(pair => pair.Key).ToList();
            preset.CollapsedBodyPartModKeys = collapsedBodyPartMods
                .Where(pair => pair.Value).Select(pair => pair.Key).ToList();

            selectedStatPresetName = name;
            mod.WriteSettings();
        }

        private void LoadStatSettingsPreset(StatSettingsPreset preset)
        {
            if (preset == null) return;

            MergeStatSettings(settings.StatBaseSettings, preset.StatBaseSettings);
            MergeStatSettings(settings.StatFactorSettings, preset.StatFactorSettings);
            MergeStatSettings(settings.StatOffsetSettings, preset.StatOffsetSettings);
            ReplaceStrings(settings.ApparelTags, preset.ApparelTags);
            ReplaceStrings(settings.TradeTags, preset.TradeTags);
            ReplaceStrings(settings.DisabledTradeTags, preset.DisabledTradeTags);
            ReplaceStrings(settings.BodyPartGroupNames, preset.BodyPartGroupNames);
            ReplaceStrings(settings.DisabledBodyPartGroupNames, preset.DisabledBodyPartGroupNames);

            // Keep default entries for any StatDefs/body-part groups introduced after a preset was saved.
            settings.EnsureDefaults();

            allStatDefNames.Clear();
            baseSettingsByName.Clear();
            factorSettingsByName.Clear();
            offsetSettingsByName.Clear();
            BuildStatSettingsLookup();
            numericBuffers.Clear();

            foreach (string tag in settings.TradeTags.Concat(settings.DisabledTradeTags))
                AddUnique(allTradeTags, tag);
            allTradeTags.Sort(StringComparer.OrdinalIgnoreCase);

            if (!string.IsNullOrEmpty(preset.SelectedStatModFilter)
                && (string.Equals(preset.SelectedStatModFilter, AllStatModsFilter, StringComparison.Ordinal)
                    || statModLabels.ContainsKey(preset.SelectedStatModFilter)))
                selectedStatModFilter = preset.SelectedStatModFilter;
            else
                selectedStatModFilter = AllStatModsFilter;
            searchText = preset.SearchText ?? string.Empty;

            collapsedStatCategories.Clear();
            foreach (string name in preset.CollapsedCategoryDefNames ?? new List<string>())
                if (!string.IsNullOrWhiteSpace(name))
                    collapsedStatCategories[name] = true;

            collapsedBodyPartMods.Clear();
            foreach (string key in preset.CollapsedBodyPartModKeys ?? new List<string>())
                if (!string.IsNullOrWhiteSpace(key))
                    collapsedBodyPartMods[key] = true;

            statScroll = Vector2.zero;
            mod.WriteSettings();
        }

        private void DeleteSelectedStatPreset()
        {
            if (string.IsNullOrEmpty(selectedStatPresetName)) return;
            StatSettingsPreset preset = settings.StatSettingsPresets.FirstOrDefault(item =>
                string.Equals(item.Name, selectedStatPresetName, StringComparison.OrdinalIgnoreCase));
            if (preset == null) return;

            settings.StatSettingsPresets.Remove(preset);
            selectedStatPresetName = string.Empty;
            mod.WriteSettings();
        }

        private static List<StatValueSetting> CloneStatSettings(IEnumerable<StatValueSetting> source)
        {
            var result = new List<StatValueSetting>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            if (source == null) return result;

            foreach (StatValueSetting entry in source)
            {
                if (entry == null || string.IsNullOrWhiteSpace(entry.StatDefName)
                    || !seen.Add(entry.StatDefName))
                    continue;

                result.Add(new StatValueSetting(entry.StatDefName, entry.Value)
                {
                    Enabled = entry.Enabled
                });
            }
            return result;
        }

        private static List<string> CloneStrings(IEnumerable<string> source)
        {
            return source == null
                ? new List<string>()
                : source.Where(value => !string.IsNullOrWhiteSpace(value))
                    .Select(value => value.Trim())
                    .Distinct(StringComparer.Ordinal)
                    .ToList();
        }

        private static void MergeStatSettings(
            List<StatValueSetting> target,
            IEnumerable<StatValueSetting> presetValues)
        {
            if (presetValues == null) return;

            var byName = target.Where(entry => entry != null && !string.IsNullOrWhiteSpace(entry.StatDefName))
                .GroupBy(entry => entry.StatDefName, StringComparer.Ordinal)
                .ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);

            foreach (StatValueSetting saved in presetValues)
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

        private static void ReplaceStrings(List<string> target, IEnumerable<string> source)
        {
            target.Clear();
            if (source != null) target.AddRange(CloneStrings(source));
        }

        private void BuildStatSettingsLookup()
        {
            BuildLookup(settings.StatBaseSettings, baseSettingsByName);
            BuildLookup(settings.StatFactorSettings, factorSettingsByName);
            BuildLookup(settings.StatOffsetSettings, offsetSettingsByName);

            allStatDefNames.AddRange(baseSettingsByName.Keys
                .Concat(factorSettingsByName.Keys)
                .Concat(offsetSettingsByName.Keys)
                .Distinct(StringComparer.Ordinal));

            allStatDefNames.Sort((a, b) =>
            {
                StatDef statA = DefDatabase<StatDef>.GetNamedSilentFail(a);
                StatDef statB = DefDatabase<StatDef>.GetNamedSilentFail(b);
                string labelA = statA?.label ?? a;
                string labelB = statB?.label ?? b;
                int labelCompare = string.Compare(labelA, labelB, StringComparison.OrdinalIgnoreCase);
                if (labelCompare != 0) return labelCompare;
                int defNameCompare = string.Compare(a, b, StringComparison.OrdinalIgnoreCase);
                if (defNameCompare != 0) return defNameCompare;
                return string.Compare(a, b, StringComparison.Ordinal);
            });

            foreach (string statDefName in allStatDefNames)
            {
                EnsureSetting(settings.StatBaseSettings, baseSettingsByName, statDefName, 0f);
                EnsureSetting(settings.StatFactorSettings, factorSettingsByName, statDefName, 1f);
                EnsureSetting(settings.StatOffsetSettings, offsetSettingsByName, statDefName, 0f);
            }
        }

        private static void BuildLookup(
            List<StatValueSetting> source,
            Dictionary<string, StatValueSetting> destination)
        {
            destination.Clear();
            foreach (StatValueSetting entry in source)
            {
                if (entry == null || string.IsNullOrWhiteSpace(entry.StatDefName)
                    || destination.ContainsKey(entry.StatDefName))
                    continue;
                destination.Add(entry.StatDefName, entry);
            }
        }

        private static void EnsureSetting(
            List<StatValueSetting> list,
            Dictionary<string, StatValueSetting> lookup,
            string statDefName,
            float defaultValue)
        {
            if (lookup.ContainsKey(statDefName)) return;
            var entry = new StatValueSetting(statDefName, defaultValue);
            list.Add(entry);
            lookup.Add(statDefName, entry);
        }

        private void BuildStatModFilters()
        {
            var modNames = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (StatDef stat in DefDatabase<StatDef>.AllDefsListForReading)
            {
                if (stat == null) continue;
                ModContentPack sourceMod = stat.modContentPack;
                string packageId = sourceMod?.PackageId;
                if (string.IsNullOrWhiteSpace(packageId))
                    packageId = sourceMod?.Name ?? "Ludeon.Core";
                string displayName = sourceMod?.Name;
                if (string.IsNullOrWhiteSpace(displayName))
                    displayName = "Core";

                statModByDefName[stat.defName] = packageId;
                if (!modNames.ContainsKey(packageId))
                    modNames.Add(packageId, displayName);
            }

            foreach (string statDefName in allStatDefNames)
            {
                string key = GetStatModKey(statDefName);
                statCountsByMod.TryGetValue(key, out int count);
                statCountsByMod[key] = count + 1;
            }

            var duplicateLabels = modNames.Values
                .GroupBy(name => name, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(group => group.Key, group => group.Count(), StringComparer.OrdinalIgnoreCase);

            foreach (KeyValuePair<string, string> pair in modNames
                .OrderBy(pair => pair.Value, StringComparer.OrdinalIgnoreCase)
                .ThenBy(pair => pair.Key, StringComparer.OrdinalIgnoreCase))
            {
                string label = duplicateLabels[pair.Value] > 1
                    ? pair.Value + " [" + pair.Key + "]"
                    : pair.Value;
                statModFilters.Add(new StatModFilter(pair.Key, label));
                statModLabels[pair.Key] = label;
            }
        }

        private void DrawModePane(Rect rect)
        {
            Widgets.DrawMenuSection(rect);
            Rect inner = rect.ContractedBy(5f);
            Widgets.Label(new Rect(inner.x, inner.y, inner.width, 24f), "① 모드");
            Rect scrollRect = new Rect(inner.x, inner.y + 25f, inner.width, inner.height - 25f);
            float contentHeight = (statModFilters.Count + 1) * 27f;
            Rect viewRect = new Rect(0f, 0f, Mathf.Max(0f, scrollRect.width - 16f),
                Mathf.Max(scrollRect.height, contentHeight));

            Widgets.BeginScrollView(scrollRect, ref modeScroll, viewRect);
            float y = 0f;
            DrawModeButton(viewRect.width, ref y, AllStatModsFilter, "전체 모드", allStatDefNames.Count);
            foreach (StatModFilter filter in statModFilters)
            {
                statCountsByMod.TryGetValue(filter.PackageId, out int count);
                DrawModeButton(viewRect.width, ref y, filter.PackageId, filter.Label, count);
            }
            Widgets.EndScrollView();
        }

        private void DrawModeButton(float width, ref float y, string key, string label, int count)
        {
            bool selected = string.Equals(selectedStatModFilter, key, StringComparison.Ordinal);
            string prefix = selected ? "▶ " : "　";
            Rect buttonRect = new Rect(0f, y, width, 25f);
            if (Widgets.ButtonText(buttonRect, prefix + label + " (" + count + ")"))
            {
                selectedStatModFilter = key;
                statScroll = Vector2.zero;
            }
            TooltipHandler.TipRegion(buttonRect, label + "\nStatDef 수: " + count);
            y += 27f;
        }

        private void DrawStatSettingsPane(Rect rect, List<string> visibleStatNames)
        {
            Widgets.DrawMenuSection(rect);
            Rect inner = rect.ContractedBy(6f);
            Widgets.Label(new Rect(inner.x, inner.y, inner.width, 23f),
                "스탯 설정 — StatCategoryDef 분류");

            float headerY = inner.y + 24f;
            Rect headerRect = new Rect(inner.x, headerY, inner.width, 25f);
            float scrollWidth = Mathf.Max(0f, inner.width - 16f);
            const float columnGap = 3f;
            // Weighted 6-unit layout: name receives twice its former width (3 units);
            // Base, Factor and Offset each use one unit of the remaining space.
            float unitWidth = Mathf.Max(1f, (scrollWidth - columnGap * 3f) / 6f);
            float nameColumnWidth = unitWidth * 3f;
            float valueColumnWidth = unitWidth;

            // Place the stat name after Offset to match the row layout.
            Widgets.Label(new Rect(headerRect.x, headerRect.y, valueColumnWidth, headerRect.height), "③ Base");
            Widgets.Label(new Rect(headerRect.x + valueColumnWidth + columnGap, headerRect.y,
                valueColumnWidth, headerRect.height), "④ Factor");
            Widgets.Label(new Rect(headerRect.x + (valueColumnWidth + columnGap) * 2f, headerRect.y,
                valueColumnWidth, headerRect.height), "⑤ Offset");
            Widgets.Label(new Rect(headerRect.x + (valueColumnWidth + columnGap) * 3f, headerRect.y,
                nameColumnWidth, headerRect.height), "② 항목명");

            Rect scrollRect = new Rect(inner.x, headerY + 25f, inner.width, inner.height - 49f);
            List<StatDisplayRow> displayRows = BuildStatDisplayRows(visibleStatNames);
            float contentHeight = 0f;
            foreach (StatDisplayRow row in displayRows)
                contentHeight += row.Height;

            Rect viewRect = new Rect(0f, 0f, scrollWidth,
                Mathf.Max(scrollRect.height, contentHeight));

            Widgets.BeginScrollView(scrollRect, ref statScroll, viewRect);
            float visibleTop = statScroll.y;
            float visibleBottom = statScroll.y + scrollRect.height;
            float rowY = 0f;

            // Category headers and StatDef rows share one virtualized scroll list.
            foreach (StatDisplayRow row in displayRows)
            {
                float rowBottom = rowY + row.Height;
                if (rowBottom >= visibleTop && rowY <= visibleBottom)
                {
                    if (row.IsCategoryHeader)
                    {
                        bool collapsed = collapsedStatCategories.TryGetValue(row.CategoryKey, out bool savedCollapsed)
                            && savedCollapsed;
                        const float actionGap = 3f;
                        const float resetWidth = 54f;
                        const float presetWidth = 58f;
                        Rect categoryRect = new Rect(0f, rowY,
                            Mathf.Max(40f, scrollWidth - resetWidth - presetWidth - actionGap * 2f), row.Height);
                        string marker = collapsed ? "▶ " : "▼ ";
                        string categorySummary = marker + row.CategoryLabel + " (" + row.Count + ")"
                            + "   Base " + row.BaseEnabledCount
                            + " / Factor " + row.FactorEnabledCount
                            + " / Offset " + row.OffsetEnabledCount;
                        if (Widgets.ButtonText(categoryRect,
                            Text.ClampTextWithEllipsis(categoryRect, categorySummary)))
                        {
                            collapsedStatCategories[row.CategoryKey] = !collapsed;
                        }

                        Rect resetRect = new Rect(categoryRect.xMax + actionGap, rowY, resetWidth, row.Height);
                        if (Widgets.ButtonText(resetRect, "초기화"))
                            ResetStatCategory(row.CategoryKey, row.CategoryLabel);
                        TooltipHandler.TipRegion(resetRect,
                            row.CategoryLabel + " 분류의 Base / Factor / Offset을 기본값으로 초기화합니다.\n다른 분류에는 영향을 주지 않습니다.");

                        Rect presetRect = new Rect(resetRect.xMax + actionGap, rowY, presetWidth, row.Height);
                        if (Widgets.ButtonText(presetRect, "프리셋"))
                            OpenCategoryPresetMenu(row.CategoryKey, row.CategoryLabel);
                        TooltipHandler.TipRegion(presetRect,
                            row.CategoryLabel + " 분류만 별도로 저장·불러오기·삭제합니다.\n위쪽 프리셋 이름 입력란을 사용합니다.");

                        string categoryName = string.IsNullOrEmpty(row.CategoryDefName)
                            ? "없음 (미분류)"
                            : row.CategoryDefName;
                        TooltipHandler.TipRegion(categoryRect,
                            "StatCategoryDef: " + categoryName
                            + "\n표시된 StatDef: " + row.Count
                            + "\nBase 활성: " + row.BaseEnabledCount
                            + "\nFactor 활성: " + row.FactorEnabledCount
                            + "\nOffset 활성: " + row.OffsetEnabledCount
                            + "\n클릭하여 이 분류를 접거나 펼칩니다.");
                    }
                    else
                    {
                        DrawStatRow(row.StatDefName, rowY, nameColumnWidth, valueColumnWidth, columnGap);
                    }
                }

                rowY = rowBottom;
            }
            Widgets.EndScrollView();
        }

        private List<StatDisplayRow> BuildStatDisplayRows(List<string> visibleStatNames)
        {
            var groups = new Dictionary<string, StatCategoryGroup>(StringComparer.Ordinal);
            foreach (string statDefName in visibleStatNames)
            {
                StatDef stat = DefDatabase<StatDef>.GetNamedSilentFail(statDefName);
                StatCategoryDef category = stat?.category;
                string key = category?.defName ?? UnclassifiedStatCategoryKey;

                if (!groups.TryGetValue(key, out StatCategoryGroup group))
                {
                    group = new StatCategoryGroup(category);
                    groups.Add(key, group);
                }

                group.StatDefNames.Add(statDefName);
                if (baseSettingsByName.TryGetValue(statDefName, out StatValueSetting baseEntry)
                    && baseEntry.Enabled)
                    group.BaseEnabledCount++;
                if (factorSettingsByName.TryGetValue(statDefName, out StatValueSetting factorEntry)
                    && factorEntry.Enabled)
                    group.FactorEnabledCount++;
                if (offsetSettingsByName.TryGetValue(statDefName, out StatValueSetting offsetEntry)
                    && offsetEntry.Enabled)
                    group.OffsetEnabledCount++;
            }

            var rows = new List<StatDisplayRow>();
            foreach (StatCategoryGroup group in groups.Values
                .OrderBy(item => item.DisplayOrder)
                .ThenBy(item => item.Label, StringComparer.OrdinalIgnoreCase)
                .ThenBy(item => item.Key, StringComparer.Ordinal))
            {
                group.StatDefNames.Sort(CompareStatDefNames);
                rows.Add(StatDisplayRow.ForCategory(group));

                bool collapsed = collapsedStatCategories.TryGetValue(group.Key, out bool savedCollapsed)
                    && savedCollapsed;
                if (collapsed)
                    continue;

                foreach (string statDefName in group.StatDefNames)
                    rows.Add(StatDisplayRow.ForStat(statDefName));
            }

            return rows;
        }

        private static int CompareStatDefNames(string left, string right)
        {
            StatDef leftStat = DefDatabase<StatDef>.GetNamedSilentFail(left);
            StatDef rightStat = DefDatabase<StatDef>.GetNamedSilentFail(right);
            string leftLabel = leftStat?.LabelCap.ToString() ?? left;
            string rightLabel = rightStat?.LabelCap.ToString() ?? right;

            int labelCompare = string.Compare(leftLabel, rightLabel, StringComparison.OrdinalIgnoreCase);
            if (labelCompare != 0) return labelCompare;

            int defNameCompare = string.Compare(left, right, StringComparison.OrdinalIgnoreCase);
            if (defNameCompare != 0) return defNameCompare;
            return string.Compare(left, right, StringComparison.Ordinal);
        }

        private List<string> GetStatNamesForCategory(string categoryKey)
        {
            return allStatDefNames.Where(statDefName =>
            {
                StatDef stat = DefDatabase<StatDef>.GetNamedSilentFail(statDefName);
                string key = stat?.category?.defName ?? UnclassifiedStatCategoryKey;
                return string.Equals(key, categoryKey, StringComparison.Ordinal);
            }).ToList();
        }

        private void ResetStatCategory(string categoryKey, string categoryLabel)
        {
            List<string> names = GetStatNamesForCategory(categoryKey);
            foreach (string statDefName in names)
            {
                if (baseSettingsByName.TryGetValue(statDefName, out StatValueSetting baseEntry))
                {
                    baseEntry.Enabled = false;
                    baseEntry.Value = 0f;
                }
                if (factorSettingsByName.TryGetValue(statDefName, out StatValueSetting factorEntry))
                {
                    factorEntry.Enabled = false;
                    factorEntry.Value = 1f;
                }
                if (offsetSettingsByName.TryGetValue(statDefName, out StatValueSetting offsetEntry))
                {
                    offsetEntry.Enabled = false;
                    offsetEntry.Value = 0f;
                }

                numericBuffers.Remove("Base:" + statDefName);
                numericBuffers.Remove("Factor:" + statDefName);
                numericBuffers.Remove("Offset:" + statDefName);
            }

            mod.WriteSettings();
            Messages.Message(categoryLabel + " 카테고리의 스탯 " + names.Count + "개를 초기화했습니다.",
                MessageTypeDefOf.TaskCompletion, false);
        }

        private void OpenCategoryPresetMenu(string categoryKey, string categoryLabel)
        {
            var options = new List<FloatMenuOption>
            {
                new FloatMenuOption("현재 이름으로 이 카테고리 저장", () =>
                    SaveCategoryPreset(categoryKey, categoryLabel)),
                new FloatMenuOption("카테고리 프리셋 불러오기", () =>
                    OpenCategoryPresetLoadMenu(categoryKey, categoryLabel)),
                new FloatMenuOption("카테고리 프리셋 삭제", () =>
                    OpenCategoryPresetDeleteMenu(categoryKey, categoryLabel))
            };
            Find.WindowStack.Add(new FloatMenu(options));
        }

        private void SaveCategoryPreset(string categoryKey, string categoryLabel)
        {
            string name = (statPresetName ?? string.Empty).Trim();
            if (name.Length == 0)
            {
                Messages.Message("상단의 스탯 프리셋 이름 입력란에 이름을 입력하세요.",
                    MessageTypeDefOf.RejectInput, false);
                return;
            }

            CategoryStatSettingsPreset preset = settings.CategoryStatSettingsPresets.FirstOrDefault(item =>
                string.Equals(item.CategoryKey, categoryKey, StringComparison.Ordinal)
                && string.Equals(item.Name, name, StringComparison.OrdinalIgnoreCase));
            if (preset == null)
            {
                preset = new CategoryStatSettingsPreset();
                settings.CategoryStatSettingsPresets.Add(preset);
            }

            List<string> names = GetStatNamesForCategory(categoryKey);
            var nameSet = new HashSet<string>(names, StringComparer.Ordinal);
            preset.Name = name;
            preset.CategoryKey = categoryKey;
            preset.CategoryLabel = categoryLabel;
            preset.StatBaseSettings = CloneStatSettings(settings.StatBaseSettings.Where(item =>
                item != null && nameSet.Contains(item.StatDefName)));
            preset.StatFactorSettings = CloneStatSettings(settings.StatFactorSettings.Where(item =>
                item != null && nameSet.Contains(item.StatDefName)));
            preset.StatOffsetSettings = CloneStatSettings(settings.StatOffsetSettings.Where(item =>
                item != null && nameSet.Contains(item.StatDefName)));

            mod.WriteSettings();
            Messages.Message(categoryLabel + " 카테고리 프리셋을 저장했습니다: " + name,
                MessageTypeDefOf.TaskCompletion, false);
        }

        private void OpenCategoryPresetLoadMenu(string categoryKey, string categoryLabel)
        {
            List<CategoryStatSettingsPreset> presets = settings.CategoryStatSettingsPresets
                .Where(item => string.Equals(item.CategoryKey, categoryKey, StringComparison.Ordinal))
                .OrderBy(item => item.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();
            if (presets.Count == 0)
            {
                Messages.Message(categoryLabel + " 카테고리에 저장된 프리셋이 없습니다.",
                    MessageTypeDefOf.RejectInput, false);
                return;
            }

            var options = presets.Select(item => new FloatMenuOption(item.Name, () =>
            {
                ApplyCategoryPreset(item);
                statPresetName = item.Name;
            })).ToList();
            Find.WindowStack.Add(new FloatMenu(options));
        }

        private void ApplyCategoryPreset(CategoryStatSettingsPreset preset)
        {
            if (preset == null) return;
            ApplyCategoryPresetSettings(settings.StatBaseSettings, preset.StatBaseSettings, baseSettingsByName);
            ApplyCategoryPresetSettings(settings.StatFactorSettings, preset.StatFactorSettings, factorSettingsByName);
            ApplyCategoryPresetSettings(settings.StatOffsetSettings, preset.StatOffsetSettings, offsetSettingsByName);

            foreach (StatValueSetting item in preset.StatBaseSettings
                .Concat(preset.StatFactorSettings).Concat(preset.StatOffsetSettings))
            {
                if (item == null || string.IsNullOrWhiteSpace(item.StatDefName)) continue;
                numericBuffers.Remove("Base:" + item.StatDefName);
                numericBuffers.Remove("Factor:" + item.StatDefName);
                numericBuffers.Remove("Offset:" + item.StatDefName);
            }

            mod.WriteSettings();
            Messages.Message(preset.CategoryLabel + " 카테고리 프리셋을 불러왔습니다: " + preset.Name,
                MessageTypeDefOf.TaskCompletion, false);
        }

        private static void ApplyCategoryPresetSettings(
            List<StatValueSetting> target,
            IEnumerable<StatValueSetting> savedValues,
            Dictionary<string, StatValueSetting> lookup)
        {
            if (savedValues == null) return;
            foreach (StatValueSetting saved in savedValues)
            {
                if (saved == null || string.IsNullOrWhiteSpace(saved.StatDefName)) continue;
                if (!lookup.TryGetValue(saved.StatDefName, out StatValueSetting current)) continue;
                current.Enabled = saved.Enabled;
                current.Value = saved.Value;
            }
        }

        private void OpenCategoryPresetDeleteMenu(string categoryKey, string categoryLabel)
        {
            List<CategoryStatSettingsPreset> presets = settings.CategoryStatSettingsPresets
                .Where(item => string.Equals(item.CategoryKey, categoryKey, StringComparison.Ordinal))
                .OrderBy(item => item.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();
            if (presets.Count == 0)
            {
                Messages.Message(categoryLabel + " 카테고리에 삭제할 프리셋이 없습니다.",
                    MessageTypeDefOf.RejectInput, false);
                return;
            }

            var options = presets.Select(item => new FloatMenuOption(item.Name, () =>
            {
                settings.CategoryStatSettingsPresets.Remove(item);
                mod.WriteSettings();
                Messages.Message("카테고리 프리셋을 삭제했습니다: " + item.Name,
                    MessageTypeDefOf.TaskCompletion, false);
            })).ToList();
            Find.WindowStack.Add(new FloatMenu(options));
        }

        private void DrawStatRow(
            string statDefName,
            float rowY,
            float nameColumnWidth,
            float valueColumnWidth,
            float columnGap)
        {
            StatDef stat = DefDatabase<StatDef>.GetNamedSilentFail(statDefName);
            string translatedName = stat?.LabelCap.ToString() ?? statDefName;
            string description = stat?.description ?? "이 StatDef는 현재 로드된 DefDatabase에서 찾을 수 없습니다.";

            // Numeric controls lead the row; the one-line stat label follows Offset.
            float cellX = 0f;
            DrawStatSettingCell(new Rect(cellX, rowY, valueColumnWidth, RowHeight),
                baseSettingsByName[statDefName], "Base", "Base (기본값)");
            cellX += valueColumnWidth + columnGap;
            DrawStatSettingCell(new Rect(cellX, rowY, valueColumnWidth, RowHeight),
                factorSettingsByName[statDefName], "Factor", "Factor (배율)");
            cellX += valueColumnWidth + columnGap;
            DrawStatSettingCell(new Rect(cellX, rowY, valueColumnWidth, RowHeight),
                offsetSettingsByName[statDefName], "Offset", "Offset (가산)");

            Rect nameRect = new Rect(cellX + valueColumnWidth + columnGap, rowY,
                nameColumnWidth, RowHeight);
            GameFont previousFont = Text.Font;
            TextAnchor previousAnchor = Text.Anchor;
            bool previousWordWrap = Text.WordWrap;
            Text.Font = GameFont.Tiny;
            Text.Anchor = TextAnchor.MiddleLeft;
            Text.WordWrap = false;
            Widgets.Label(nameRect, Text.ClampTextWithEllipsis(nameRect, translatedName));
            Text.WordWrap = previousWordWrap;
            Text.Anchor = previousAnchor;
            Text.Font = previousFont;
            TooltipHandler.TipRegion(nameRect,
                "표시 이름: " + translatedName + "\nStatDefName: " + statDefName
                + "\n\n" + description);
        }

        private void DrawStatSettingCell(Rect rect, StatValueSetting entry, string settingKey, string settingLabel)
        {
            bool enabled = entry.Enabled;
            Rect checkboxRect = new Rect(rect.x + 1f, rect.y + (rect.height - 20f) * 0.5f, 20f, 20f);
            Widgets.Checkbox(new Vector2(checkboxRect.x, checkboxRect.y), ref enabled, 20f);
            entry.Enabled = enabled;

            float inputX = rect.x + 24f;
            float inputWidth = Mathf.Max(24f, rect.width - 26f);
            Rect valueRect = new Rect(inputX, rect.y + 5f, inputWidth, 24f);
            string bufferKey = settingKey + ":" + entry.StatDefName;
            if (!numericBuffers.TryGetValue(bufferKey, out string buffer))
                buffer = entry.Value.ToString("0.###", CultureInfo.InvariantCulture);

            GUI.SetNextControlName("LillyApparelStatCloner_" + settingKey + "_" + entry.StatDefName);
            string changed = Widgets.TextField(valueRect, buffer);
            numericBuffers[bufferKey] = changed;
            if (float.TryParse(changed, NumberStyles.Float, CultureInfo.InvariantCulture, out float value)
                && !float.IsNaN(value) && !float.IsInfinity(value))
                entry.Value = value;

            TooltipHandler.TipRegion(rect,
                settingLabel + "\nStatDefName: " + entry.StatDefName
                + "\n사용 체크와 수치는 다른 설정(Base/Factor/Offset)과 독립적으로 저장됩니다.");
        }

        private void DrawApparelTagsPane(Rect rect)
        {
            Widgets.DrawMenuSection(rect);
            Rect inner = rect.ContractedBy(5f);
            Widgets.Label(new Rect(inner.x, inner.y, inner.width, 24f), "⑥ Apparel Tags");

            float inputY = inner.y + 26f;
            float addButtonWidth = Mathf.Min(28f, inner.width * 0.25f);
            Rect inputRect = new Rect(inner.x, inputY,
                Mathf.Max(20f, inner.width - addButtonWidth - 3f), 24f);
            newApparelTag = Widgets.TextField(inputRect, newApparelTag);
            if (Widgets.ButtonText(new Rect(inputRect.xMax + 3f, inputY, addButtonWidth, 24f), "+")
                && !string.IsNullOrWhiteSpace(newApparelTag))
            {
                AddUnique(settings.ApparelTags, newApparelTag);
                newApparelTag = string.Empty;
            }

            Rect scrollRect = new Rect(inner.x, inputY + 28f, inner.width, inner.height - 54f);
            float contentHeight = settings.ApparelTags.Count * 26f;
            Rect viewRect = new Rect(0f, 0f, Mathf.Max(0f, scrollRect.width - 16f),
                Mathf.Max(scrollRect.height, contentHeight));

            Widgets.BeginScrollView(scrollRect, ref apparelTagScroll, viewRect);
            for (int i = 0; i < settings.ApparelTags.Count; i++)
            {
                string currentTag = settings.ApparelTags[i];
                float y = i * 26f;
                Rect tagRect = new Rect(0f, y, Mathf.Max(20f, viewRect.width - 28f), 24f);
                string changed = Widgets.TextField(tagRect, currentTag);
                if (changed != currentTag)
                    settings.ApparelTags[i] = changed;
                Rect removeRect = new Rect(tagRect.xMax + 3f, y, 25f, 24f);
                if (Widgets.ButtonText(removeRect, "X"))
                    settings.ApparelTags.RemoveAt(i--);
            }
            Widgets.EndScrollView();
        }

        private void DrawTradeTagsPane(Rect rect)
        {
            Widgets.DrawMenuSection(rect);
            Rect inner = rect.ContractedBy(5f);
            Widgets.Label(new Rect(inner.x, inner.y, inner.width, 24f), "⑦ Trade Tags");

            float buttonY = inner.y + 25f;
            float buttonGap = 3f;
            float buttonWidth = Mathf.Max(1f, (inner.width - buttonGap) / 2f);
            if (Widgets.ButtonText(new Rect(inner.x, buttonY, buttonWidth, 23f), "전체 선택"))
                SetTradeTagsEnabled(true);
            if (Widgets.ButtonText(new Rect(inner.x + buttonWidth + buttonGap, buttonY,
                buttonWidth, 23f), "전체 해제"))
                SetTradeTagsEnabled(false);

            float addY = inner.yMax - 25f;
            float addButtonWidth = Mathf.Min(28f, inner.width * 0.25f);
            Rect addInputRect = new Rect(inner.x, addY,
                Mathf.Max(20f, inner.width - addButtonWidth - 3f), 23f);
            newTradeTag = Widgets.TextField(addInputRect, newTradeTag);
            if (Widgets.ButtonText(new Rect(addInputRect.xMax + 3f, addY, addButtonWidth, 23f), "+")
                && !string.IsNullOrWhiteSpace(newTradeTag))
            {
                string tag = newTradeTag.Trim();
                AddUnique(settings.TradeTags, tag);
                settings.DisabledTradeTags.Remove(tag);
                AddUnique(allTradeTags, tag);
                allTradeTags.Sort(StringComparer.OrdinalIgnoreCase);
                newTradeTag = string.Empty;
            }

            Rect scrollRect = new Rect(inner.x, buttonY + 26f, inner.width,
                Mathf.Max(30f, addY - (buttonY + 30f)));
            float contentHeight = allTradeTags.Count * 23f;
            Rect viewRect = new Rect(0f, 0f, Mathf.Max(0f, scrollRect.width - 16f),
                Mathf.Max(scrollRect.height, contentHeight));

            Widgets.BeginScrollView(scrollRect, ref tradeTagScroll, viewRect);
            int firstVisible = Mathf.Clamp(Mathf.FloorToInt(tradeTagScroll.y / 23f), 0, allTradeTags.Count);
            int lastVisible = Mathf.Clamp(
                Mathf.CeilToInt((tradeTagScroll.y + scrollRect.height) / 23f) + 1,
                firstVisible,
                allTradeTags.Count);

            for (int i = firstVisible; i < lastVisible; i++)
            {
                string tag = allTradeTags[i];
                bool enabled = settings.TradeTags.Contains(tag);
                Rect rowRect = new Rect(0f, i * 23f, viewRect.width, 23f);
                Widgets.CheckboxLabeled(rowRect, tag, ref enabled);
                if (enabled)
                {
                    AddUnique(settings.TradeTags, tag);
                    settings.DisabledTradeTags.Remove(tag);
                }
                else
                {
                    settings.TradeTags.Remove(tag);
                    AddUnique(settings.DisabledTradeTags, tag);
                }
            }
            Widgets.EndScrollView();
        }

        private void SetTradeTagsEnabled(bool enabled)
        {
            foreach (string tag in allTradeTags)
            {
                if (enabled)
                {
                    AddUnique(settings.TradeTags, tag);
                    settings.DisabledTradeTags.Remove(tag);
                }
                else
                {
                    settings.TradeTags.Remove(tag);
                    AddUnique(settings.DisabledTradeTags, tag);
                }
            }
        }

        private void DrawBodyPartGroupsPane(Rect rect)
        {
            Widgets.DrawMenuSection(rect);
            Rect inner = rect.ContractedBy(5f);
            Widgets.Label(new Rect(inner.x, inner.y, inner.width, 24f), "⑧ Covered Body Parts");

            float buttonY = inner.y + 25f;
            float buttonGap = 3f;
            float buttonWidth = Mathf.Max(1f, (inner.width - buttonGap) / 2f);
            if (Widgets.ButtonText(new Rect(inner.x, buttonY, buttonWidth, 23f), "전체 선택"))
                SetBodyPartGroupsEnabled(true);
            if (Widgets.ButtonText(new Rect(inner.x + buttonWidth + buttonGap, buttonY,
                buttonWidth, 23f), "전체 해제"))
                SetBodyPartGroupsEnabled(false);

            Rect scrollRect = new Rect(inner.x, buttonY + 27f, inner.width, inner.height - 52f);
            List<BodyPartDisplayRow> rows = BuildBodyPartDisplayRows();
            float contentHeight = rows.Sum(row => row.Height);
            float viewWidth = Mathf.Max(0f, scrollRect.width - 16f);
            Rect viewRect = new Rect(0f, 0f, viewWidth,
                Mathf.Max(scrollRect.height, contentHeight));

            Widgets.BeginScrollView(scrollRect, ref bodyPartScroll, viewRect);
            float visibleTop = bodyPartScroll.y;
            float visibleBottom = bodyPartScroll.y + scrollRect.height;
            float rowY = 0f;

            foreach (BodyPartDisplayRow row in rows)
            {
                float rowBottom = rowY + row.Height;
                if (rowBottom >= visibleTop && rowY <= visibleBottom)
                {
                    Rect rowRect = new Rect(0f, rowY, viewWidth, row.Height);
                    if (row.IsHeader)
                    {
                        bool collapsed = collapsedBodyPartMods.TryGetValue(row.ModKey, out bool savedCollapsed)
                            && savedCollapsed;
                        if (Widgets.ButtonText(rowRect,
                            (collapsed ? "▶ " : "▼ ") + row.ModLabel + " (" + row.Count + ")"))
                            collapsedBodyPartMods[row.ModKey] = !collapsed;

                        TooltipHandler.TipRegion(rowRect,
                            "출처 모드: " + row.ModLabel
                            + "\nPackageId: " + row.ModKey
                            + "\n항목 수: " + row.Count
                            + "\n클릭하여 이 모드의 항목을 접거나 펼칩니다.");
                    }
                    else
                    {
                        BodyPartGroupDef group = row.Group;
                        bool enabled = settings.BodyPartGroupNames.Contains(group.defName);
                        Widgets.CheckboxLabeled(rowRect,
                            (group.label ?? group.defName) + " [" + group.defName + "]", ref enabled);
                        if (enabled)
                        {
                            AddUnique(settings.BodyPartGroupNames, group.defName);
                            settings.DisabledBodyPartGroupNames.Remove(group.defName);
                        }
                        else
                        {
                            settings.BodyPartGroupNames.Remove(group.defName);
                            AddUnique(settings.DisabledBodyPartGroupNames, group.defName);
                        }
                        TooltipHandler.TipRegion(rowRect,
                            "DefName: " + group.defName
                            + "\n출처 모드: " + row.ModLabel
                            + "\nPackageId: " + row.ModKey);
                    }
                }
                rowY = rowBottom;
            }
            Widgets.EndScrollView();
        }

        private List<BodyPartDisplayRow> BuildBodyPartDisplayRows()
        {
            var rows = new List<BodyPartDisplayRow>();
            foreach (BodyPartModGroup group in bodyPartModGroups)
            {
                rows.Add(BodyPartDisplayRow.ForHeader(group));
                bool collapsed = collapsedBodyPartMods.TryGetValue(group.PackageId, out bool savedCollapsed)
                    && savedCollapsed;
                if (collapsed) continue;

                foreach (BodyPartGroupDef bodyPart in group.Groups)
                    rows.Add(BodyPartDisplayRow.ForGroup(bodyPart, group.PackageId, group.Label));
            }
            return rows;
        }

        private static List<BodyPartModGroup> BuildBodyPartModGroups(List<BodyPartGroupDef> source)
        {
            var groups = source
                .GroupBy(GetBodyPartModKey, StringComparer.Ordinal)
                .Select(group =>
                {
                    BodyPartGroupDef first = group.First();
                    ModContentPack sourceMod = first.modContentPack;
                    string label = string.IsNullOrWhiteSpace(sourceMod?.Name)
                        ? (group.Key == "Ludeon.Core" ? "Core" : group.Key)
                        : sourceMod.Name;
                    List<BodyPartGroupDef> items = group
                        .OrderBy(item => item.label ?? item.defName, StringComparer.OrdinalIgnoreCase)
                        .ThenBy(item => item.defName, StringComparer.Ordinal)
                        .ToList();
                    return new BodyPartModGroup(group.Key, label, items);
                })
                .ToList();

            var duplicateLabels = groups
                .GroupBy(group => group.Label, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(group => group.Key, group => group.Count(), StringComparer.OrdinalIgnoreCase);
            foreach (BodyPartModGroup group in groups)
                if (duplicateLabels[group.Label] > 1)
                    group.Label += " [" + group.PackageId + "]";

            return groups
                .OrderBy(group => group.Label, StringComparer.OrdinalIgnoreCase)
                .ThenBy(group => group.PackageId, StringComparer.Ordinal)
                .ToList();
        }

        private static string GetBodyPartModKey(BodyPartGroupDef group)
        {
            string packageId = group?.modContentPack?.PackageId;
            if (!string.IsNullOrWhiteSpace(packageId)) return packageId;
            string sourceName = group?.modContentPack?.Name;
            return string.IsNullOrWhiteSpace(sourceName) ? "Ludeon.Core" : sourceName;
        }

        private void SetBodyPartGroupsEnabled(bool enabled)
        {
            foreach (BodyPartGroupDef group in allBodyPartGroups)
            {
                if (enabled)
                {
                    AddUnique(settings.BodyPartGroupNames, group.defName);
                    settings.DisabledBodyPartGroupNames.Remove(group.defName);
                }
                else
                {
                    settings.BodyPartGroupNames.Remove(group.defName);
                    AddUnique(settings.DisabledBodyPartGroupNames, group.defName);
                }
            }
        }

        private static void AddUnique(List<string> list, string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return;
            string trimmed = value.Trim();
            if (!list.Contains(trimmed))
                list.Add(trimmed);
        }


        private sealed class BodyPartModGroup
        {
            public readonly string PackageId;
            public string Label;
            public readonly List<BodyPartGroupDef> Groups;

            public BodyPartModGroup(string packageId, string label, List<BodyPartGroupDef> groups)
            {
                PackageId = packageId;
                Label = label;
                Groups = groups;
            }
        }

        private sealed class BodyPartDisplayRow
        {
            public readonly bool IsHeader;
            public readonly string ModKey;
            public readonly string ModLabel;
            public readonly int Count;
            public readonly BodyPartGroupDef Group;
            public readonly float Height;

            private BodyPartDisplayRow(BodyPartModGroup group)
            {
                IsHeader = true;
                ModKey = group.PackageId;
                ModLabel = group.Label;
                Count = group.Groups.Count;
                Height = BodyPartModHeaderHeight;
            }

            private BodyPartDisplayRow(BodyPartGroupDef group, string modKey, string modLabel)
            {
                Group = group;
                ModKey = modKey;
                ModLabel = modLabel;
                Height = 23f;
            }

            public static BodyPartDisplayRow ForHeader(BodyPartModGroup group)
            {
                return new BodyPartDisplayRow(group);
            }

            public static BodyPartDisplayRow ForGroup(BodyPartGroupDef group, string modKey, string modLabel)
            {
                return new BodyPartDisplayRow(group, modKey, modLabel);
            }
        }

        private string GetStatModKey(string statDefName)
        {
            return statModByDefName.TryGetValue(statDefName, out string packageId)
                ? packageId
                : "Ludeon.Core";
        }

        private string GetStatModFilterLabel(string packageId)
        {
            if (string.Equals(packageId, AllStatModsFilter, StringComparison.Ordinal))
                return "전체 모드";
            return statModLabels.TryGetValue(packageId, out string label) ? label : packageId;
        }

        private bool IsVisible(string statDefName)
        {
            if (!string.Equals(selectedStatModFilter, AllStatModsFilter, StringComparison.Ordinal)
                && !string.Equals(GetStatModKey(statDefName), selectedStatModFilter, StringComparison.Ordinal))
                return false;
            if (string.IsNullOrWhiteSpace(searchText))
                return true;

            StatDef stat = DefDatabase<StatDef>.GetNamedSilentFail(statDefName);
            string translatedName = stat?.LabelCap.ToString() ?? statDefName;
            string description = stat?.description ?? string.Empty;
            string query = searchText.Trim();
            return translatedName.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0
                || statDefName.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0
                || description.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private sealed class StatCategoryGroup
        {
            public readonly string Key;
            public readonly string CategoryDefName;
            public readonly string Label;
            public readonly int DisplayOrder;
            public readonly List<string> StatDefNames = new List<string>();
            public int BaseEnabledCount;
            public int FactorEnabledCount;
            public int OffsetEnabledCount;

            public StatCategoryGroup(StatCategoryDef category)
            {
                Key = category?.defName ?? UnclassifiedStatCategoryKey;
                CategoryDefName = category?.defName;
                Label = category == null ? "미분류" : category.LabelCap.ToString();
                if (string.IsNullOrWhiteSpace(Label))
                    Label = CategoryDefName ?? "미분류";
                DisplayOrder = category?.displayOrder ?? int.MaxValue;
            }
        }

        private sealed class StatDisplayRow
        {
            public readonly bool IsCategoryHeader;
            public readonly string CategoryKey;
            public readonly string CategoryDefName;
            public readonly string CategoryLabel;
            public readonly string StatDefName;
            public readonly int Count;
            public readonly int BaseEnabledCount;
            public readonly int FactorEnabledCount;
            public readonly int OffsetEnabledCount;
            public readonly float Height;

            private StatDisplayRow(StatCategoryGroup group)
            {
                IsCategoryHeader = true;
                CategoryKey = group.Key;
                CategoryDefName = group.CategoryDefName;
                CategoryLabel = group.Label;
                Count = group.StatDefNames.Count;
                BaseEnabledCount = group.BaseEnabledCount;
                FactorEnabledCount = group.FactorEnabledCount;
                OffsetEnabledCount = group.OffsetEnabledCount;
                Height = CategoryHeaderHeight;
            }

            private StatDisplayRow(string statDefName)
            {
                IsCategoryHeader = false;
                StatDefName = statDefName;
                Height = RowHeight;
            }

            public static StatDisplayRow ForCategory(StatCategoryGroup group)
            {
                return new StatDisplayRow(group);
            }

            public static StatDisplayRow ForStat(string statDefName)
            {
                return new StatDisplayRow(statDefName);
            }
        }

        private sealed class StatModFilter
        {
            public readonly string PackageId;
            public readonly string Label;

            public StatModFilter(string packageId, string label)
            {
                PackageId = packageId;
                Label = label;
            }
        }
    }
}
