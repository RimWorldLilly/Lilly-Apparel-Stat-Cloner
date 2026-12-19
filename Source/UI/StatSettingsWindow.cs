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
        private const string AllStatModsFilter = "__ALL_STAT_MODS__";
        private const string UnclassifiedStatCategoryKey = "__UNCLASSIFIED_STAT_CATEGORY__";

        private readonly LillyApparelStatClonerMod mod;
        private readonly ApparelClonerSettings settings;
        private readonly List<string> allTradeTags;
        private readonly List<BodyPartGroupDef> allBodyPartGroups;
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
        private string newApparelTag = string.Empty;
        private string newTradeTag = string.Empty;

        private Vector2 modeScroll;
        private Vector2 statScroll;
        private Vector2 apparelTagScroll;
        private Vector2 tradeTagScroll;
        private Vector2 bodyPartScroll;

        private readonly Dictionary<string, bool> collapsedStatCategories =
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
            Widgets.Label(new Rect(content.x, content.y, content.width, 25f),
                "스탯 및 의류 태그 설정");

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

            float paneY = content.y + 58f;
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
            float columnWidth = Mathf.Max(1f, (scrollWidth - columnGap * 3f) / 4f);

            Widgets.Label(new Rect(headerRect.x, headerRect.y, columnWidth, headerRect.height), "② 항목명");
            Widgets.Label(new Rect(headerRect.x + columnWidth + columnGap, headerRect.y,
                columnWidth, headerRect.height), "③ Base");
            Widgets.Label(new Rect(headerRect.x + (columnWidth + columnGap) * 2f, headerRect.y,
                columnWidth, headerRect.height), "④ Factor");
            Widgets.Label(new Rect(headerRect.x + (columnWidth + columnGap) * 3f, headerRect.y,
                columnWidth, headerRect.height), "⑤ Offset");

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
                        Rect categoryRect = new Rect(0f, rowY, scrollWidth, row.Height);
                        string marker = collapsed ? "▶ " : "▼ ";
                        if (Widgets.ButtonText(categoryRect,
                            marker + row.CategoryLabel + " (" + row.Count + ")"))
                        {
                            collapsedStatCategories[row.CategoryKey] = !collapsed;
                        }

                        string categoryName = string.IsNullOrEmpty(row.CategoryDefName)
                            ? "없음 (미분류)"
                            : row.CategoryDefName;
                        TooltipHandler.TipRegion(categoryRect,
                            "StatCategoryDef: " + categoryName
                            + "\n표시된 StatDef: " + row.Count
                            + "\n클릭하여 이 분류를 접거나 펼칩니다.");
                    }
                    else
                    {
                        DrawStatRow(row.StatDefName, rowY, columnWidth, columnGap);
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

        private void DrawStatRow(string statDefName, float rowY, float columnWidth, float columnGap)
        {
            StatDef stat = DefDatabase<StatDef>.GetNamedSilentFail(statDefName);
            string translatedName = stat?.LabelCap.ToString() ?? statDefName;
            string description = stat?.description ?? "이 StatDef는 현재 로드된 DefDatabase에서 찾을 수 없습니다.";

            Rect nameRect = new Rect(0f, rowY, columnWidth, RowHeight);
            GameFont previousFont = Text.Font;
            Text.Font = GameFont.Tiny;
            Widgets.Label(nameRect, translatedName + "\n[" + statDefName + "]");
            Text.Font = previousFont;
            TooltipHandler.TipRegion(nameRect,
                "표시 이름: " + translatedName + "\nStatDefName: " + statDefName
                + "\n\n" + description);

            float cellX = columnWidth + columnGap;
            DrawStatSettingCell(new Rect(cellX, rowY, columnWidth, RowHeight),
                baseSettingsByName[statDefName], "Base", "Base (기본값)");
            cellX += columnWidth + columnGap;
            DrawStatSettingCell(new Rect(cellX, rowY, columnWidth, RowHeight),
                factorSettingsByName[statDefName], "Factor", "Factor (배율)");
            cellX += columnWidth + columnGap;
            DrawStatSettingCell(new Rect(cellX, rowY, columnWidth, RowHeight),
                offsetSettingsByName[statDefName], "Offset", "Offset (가산)");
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
            float contentHeight = allBodyPartGroups.Count * 23f;
            Rect viewRect = new Rect(0f, 0f, Mathf.Max(0f, scrollRect.width - 16f),
                Mathf.Max(scrollRect.height, contentHeight));

            Widgets.BeginScrollView(scrollRect, ref bodyPartScroll, viewRect);
            int firstVisible = Mathf.Clamp(Mathf.FloorToInt(bodyPartScroll.y / 23f), 0, allBodyPartGroups.Count);
            int lastVisible = Mathf.Clamp(
                Mathf.CeilToInt((bodyPartScroll.y + scrollRect.height) / 23f) + 1,
                firstVisible,
                allBodyPartGroups.Count);

            for (int i = firstVisible; i < lastVisible; i++)
            {
                BodyPartGroupDef group = allBodyPartGroups[i];
                bool enabled = settings.BodyPartGroupNames.Contains(group.defName);
                Rect rowRect = new Rect(0f, i * 23f, viewRect.width, 23f);
                string label = (group.label ?? group.defName) + " [" + group.defName + "]";
                Widgets.CheckboxLabeled(rowRect, label, ref enabled);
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
            Widgets.EndScrollView();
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
            public readonly float Height;

            private StatDisplayRow(StatCategoryGroup group)
            {
                IsCategoryHeader = true;
                CategoryKey = group.Key;
                CategoryDefName = group.CategoryDefName;
                CategoryLabel = group.Label;
                Count = group.StatDefNames.Count;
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
