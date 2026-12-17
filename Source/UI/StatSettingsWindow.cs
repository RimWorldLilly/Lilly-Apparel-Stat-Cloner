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
    /// 전역 Stat Factor / Stat Offset 설정을 관리하는 별도 창.
    /// 모든 복제 의류에 공통으로 적용되는 StatDef별 설정을 편집한다.
    /// </summary>
    public sealed class StatSettingsWindow : Window
    {
        private const float PaneGap = 8f;
        private const float RowHeight = 27f;

        private readonly LillyApparelStatClonerMod mod;
        private readonly ApparelClonerSettings settings;
        private readonly List<string> allTradeTags;
        private readonly List<BodyPartGroupDef> allBodyPartGroups;
        private Vector2 statBaseScroll;
        private Vector2 factorScroll;
        private Vector2 offsetScroll;
        private Vector2 commonSettingsScroll;
        private string searchText = string.Empty;
        private string newApparelTag = string.Empty;
        private string newTradeTag = string.Empty;
        private bool showApparelTagSettings;
        private bool showTradeTagSettings;
        private bool showBodyPartSettings;
        private const string AllStatModsFilter = "__ALL_STAT_MODS__";
        private readonly List<StatModFilter> statModFilters = new List<StatModFilter>();
        private readonly Dictionary<string, string> statModByDefName =
            new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly Dictionary<string, string> statModLabels =
            new Dictionary<string, string>(StringComparer.Ordinal);
        private string statBaseModFilter = AllStatModsFilter;
        private string factorModFilter = AllStatModsFilter;
        private string offsetModFilter = AllStatModsFilter;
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
                .ToList();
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

            Widgets.Label(new Rect(content.x, content.y, content.width, 26f), "스탯 및 의류 공통 설정");
            Rect searchRect = new Rect(content.x, content.y + 28f, content.width, 27f);
            GUI.SetNextControlName("LillyApparelStatCloner_StatSearch");
            searchText = Widgets.TextField(searchRect, searchText);
            TooltipHandler.TipRegion(searchRect, "번역된 스탯 이름, StatDefName 또는 설명으로 검색합니다.");

            int visibleCount = settings.StatBaseSettings.Count(IsVisible);
            int baseEnabled = settings.StatBaseSettings.Count(x => x != null && x.Enabled);
            int factorEnabled = settings.StatFactorSettings.Count(x => x != null && x.Enabled);
            int offsetEnabled = settings.StatOffsetSettings.Count(x => x != null && x.Enabled);
            Widgets.Label(new Rect(content.x, content.y + 58f, content.width, 23f),
                "전체 StatDef " + settings.StatBaseSettings.Count + "개"
                + "  |  검색 결과 " + visibleCount + "개"
                + "  |  Base 적용 " + baseEnabled + "개"
                + "  |  Factor 적용 " + factorEnabled + "개"
                + "  |  Offset 적용 " + offsetEnabled + "개");

            float paneY = content.y + 84f;
            float paneHeight = content.height - 84f;
            float paneWidth = (content.width - PaneGap * 3f) / 4f;
            Rect baseRect = new Rect(content.x, paneY, paneWidth, paneHeight);
            Rect factorRect = new Rect(baseRect.xMax + PaneGap, paneY, paneWidth, paneHeight);
            Rect offsetRect = new Rect(factorRect.xMax + PaneGap, paneY, paneWidth, paneHeight);
            Rect commonRect = new Rect(offsetRect.xMax + PaneGap, paneY, paneWidth, paneHeight);

            DrawStatPane(baseRect, "Stat Bases (기본값)", settings.StatBaseSettings, "base", ref statBaseScroll);
            DrawStatPane(factorRect, "Stat Factor (배율)", settings.StatFactorSettings, "factor", ref factorScroll);
            DrawStatPane(offsetRect, "Stat Offset (가산)", settings.StatOffsetSettings, "offset", ref offsetScroll);
            DrawCommonSettingsPane(commonRect);
        }

        public override void PreClose()
        {
            base.PreClose();
            mod.WriteSettings();
        }

        private void DrawCommonSettingsPane(Rect rect)
        {
            Widgets.DrawMenuSection(rect);
            Rect inner = rect.ContractedBy(7f);
            Widgets.Label(new Rect(inner.x, inner.y, inner.width, 24f), "의류 공통 설정");

            float contentHeight = 0f;
            contentHeight += 27f + (showApparelTagSettings ? settings.ApparelTags.Count * 26f + 30f : 0f);
            contentHeight += 27f + (showTradeTagSettings ? 26f + allTradeTags.Count * 24f + 30f : 0f);
            contentHeight += 27f + (showBodyPartSettings ? 26f + allBodyPartGroups.Count * 24f : 0f);

            Rect scrollRect = new Rect(inner.x, inner.y + 26f, inner.width, inner.height - 26f);
            Rect viewRect = new Rect(0f, 0f, Mathf.Max(0f, inner.width - 16f), Mathf.Max(scrollRect.height, contentHeight));
            Widgets.BeginScrollView(scrollRect, ref commonSettingsScroll, viewRect);

            float y = 0f;
            DrawApparelTags(viewRect.width, ref y);
            DrawTradeTags(viewRect.width, ref y);
            DrawBodyPartGroups(viewRect.width, ref y);
            Widgets.EndScrollView();
        }

        private void DrawApparelTags(float width, ref float y)
        {
            showApparelTagSettings = DrawSectionHeader("Apparel Tags 추가", showApparelTagSettings, width, ref y);
            if (!showApparelTagSettings) return;
            for (int i = 0; i < settings.ApparelTags.Count; i++)
            {
                Rect row = new Rect(0f, y, width, 24f);
                settings.ApparelTags[i] = Widgets.TextField(new Rect(row.x, row.y, row.width - 30f, row.height), settings.ApparelTags[i]);
                if (Widgets.ButtonText(new Rect(row.xMax - 27f, row.y, 27f, row.height), "X"))
                    settings.ApparelTags.RemoveAt(i--);
                y += 26f;
            }
            Rect addRect = new Rect(0f, y, width - 48f, 24f);
            newApparelTag = Widgets.TextField(addRect, newApparelTag);
            if (Widgets.ButtonText(new Rect(width - 45f, y, 45f, 24f), "추가") && !string.IsNullOrWhiteSpace(newApparelTag))
            {
                AddUnique(settings.ApparelTags, newApparelTag);
                newApparelTag = string.Empty;
            }
            y += 30f;
        }

        private void DrawTradeTags(float width, ref float y)
        {
            showTradeTagSettings = DrawSectionHeader("Trade Tags 추가", showTradeTagSettings, width, ref y);
            if (!showTradeTagSettings) return;

            float buttonGap = 4f;
            float buttonWidth = Mathf.Max(0f, (width - buttonGap) / 2f);
            if (Widgets.ButtonText(new Rect(0f, y, buttonWidth, 23f), "전체 선택"))
                SetTradeTagsEnabled(true);
            if (Widgets.ButtonText(new Rect(buttonWidth + buttonGap, y, buttonWidth, 23f), "전체 해제"))
                SetTradeTagsEnabled(false);
            y += 26f;

            foreach (string tag in allTradeTags)
            {
                bool enabled = settings.TradeTags.Contains(tag);
                Widgets.CheckboxLabeled(new Rect(0f, y, width, 23f), tag, ref enabled);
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
                y += 24f;
            }
            Rect addRect = new Rect(0f, y, width - 48f, 24f);
            newTradeTag = Widgets.TextField(addRect, newTradeTag);
            if (Widgets.ButtonText(new Rect(width - 45f, y, 45f, 24f), "추가") && !string.IsNullOrWhiteSpace(newTradeTag))
            {
                AddUnique(settings.TradeTags, newTradeTag);
                settings.DisabledTradeTags.Remove(newTradeTag.Trim());
                newTradeTag = string.Empty;
            }
            y += 30f;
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

        private void DrawBodyPartGroups(float width, ref float y)
        {
            showBodyPartSettings = DrawSectionHeader("Covered Body Parts 추가", showBodyPartSettings, width, ref y);
            if (!showBodyPartSettings) return;

            float buttonGap = 4f;
            float buttonWidth = Mathf.Max(0f, (width - buttonGap) / 2f);
            if (Widgets.ButtonText(new Rect(0f, y, buttonWidth, 23f), "전체 선택"))
                SetBodyPartGroupsEnabled(true);
            if (Widgets.ButtonText(new Rect(buttonWidth + buttonGap, y, buttonWidth, 23f), "전체 해제"))
                SetBodyPartGroupsEnabled(false);
            y += 26f;

            foreach (BodyPartGroupDef group in allBodyPartGroups)
            {
                bool enabled = settings.BodyPartGroupNames.Contains(group.defName);
                Widgets.CheckboxLabeled(new Rect(0f, y, width, 23f),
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
                y += 24f;
            }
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

        private static bool DrawSectionHeader(string label, bool expanded, float width, ref float y)
        {
            if (Widgets.ButtonText(new Rect(0f, y, width, 25f), (expanded ? "▼ " : "▶ ") + label))
                expanded = !expanded;
            y += 27f;
            return expanded;
        }

        private static void AddUnique(List<string> list, string value)
        {
            string trimmed = value.Trim();
            if (!list.Contains(trimmed)) list.Add(trimmed);
        }

        private const float ModGroupHeaderHeight = 23f;

        private void DrawStatPane(Rect rect, string title, List<StatValueSetting> entries, string paneKey, ref Vector2 scroll)
        {
            Widgets.DrawMenuSection(rect);
            Rect inner = rect.ContractedBy(7f);

            string selectedMod = paneKey == "base" ? statBaseModFilter
                : paneKey == "factor" ? factorModFilter : offsetModFilter;
            List<StatValueSetting> visible = entries
                .Where(entry => IsVisible(entry, selectedMod))
                .ToList();
            int enabledVisible = visible.Count(entry => entry.Enabled);
            List<IGrouping<string, StatValueSetting>> visibleGroups = visible
                .GroupBy(entry => GetStatModKey(entry.StatDefName))
                .OrderBy(group => GetStatModFilterLabel(group.Key), StringComparer.OrdinalIgnoreCase)
                .ThenBy(group => group.Key, StringComparer.OrdinalIgnoreCase)
                .ToList();

            float filterButtonWidth = Mathf.Min(190f, inner.width * 0.52f);
            Rect titleRect = new Rect(inner.x, inner.y, inner.width - filterButtonWidth - 5f, 24f);
            Rect filterRect = new Rect(titleRect.xMax + 5f, inner.y, filterButtonWidth, 24f);
            Widgets.Label(titleRect, title + "  (" + enabledVisible + " / " + visible.Count + ")");
            string filterLabel = GetStatModFilterLabel(selectedMod) + " ▼";
            if (Widgets.ButtonText(filterRect, filterLabel))
                ShowStatModFilterMenu(paneKey);
            TooltipHandler.TipRegion(filterRect, "StatDef를 정의한 모드별로 목록을 필터링합니다. 현재: "
                + GetStatModFilterLabel(selectedMod));

            Rect scrollRect = new Rect(inner.x, inner.y + 26f, inner.width, inner.height - 26f);
            float viewWidth = Mathf.Max(0f, inner.width - 16f);
            float groupedContentHeight = visibleGroups.Sum(group =>
                ModGroupHeaderHeight + group.Count() * RowHeight) + 4f;
            float contentHeight = Mathf.Max(scrollRect.height, groupedContentHeight);
            Rect viewRect = new Rect(0f, 0f, viewWidth, contentHeight);

            Widgets.BeginScrollView(scrollRect, ref scroll, viewRect);
            float y = 0f;
            foreach (IGrouping<string, StatValueSetting> group in visibleGroups)
            {
                DrawStatModGroupHeader(
                    new Rect(0f, y, viewRect.width, ModGroupHeaderHeight),
                    GetStatModFilterLabel(group.Key),
                    group.Count());
                y += ModGroupHeaderHeight;

                foreach (StatValueSetting entry in group)
                {
                    StatDef stat = DefDatabase<StatDef>.GetNamedSilentFail(entry.StatDefName);
                    string translatedName = stat?.LabelCap.ToString() ?? entry.StatDefName;
                    string displayName = translatedName + " [" + entry.StatDefName + "]";
                    string description = stat?.description ?? "이 StatDef에는 별도 설명이 없습니다.";

                    float valueWidth = Mathf.Min(92f, Mathf.Max(68f, viewRect.width * 0.22f));
                    Rect rowRect = new Rect(0f, y, viewRect.width, 24f);
                    Rect checkRect = new Rect(rowRect.x, rowRect.y,
                        Mathf.Max(0f, rowRect.width - valueWidth - 5f), rowRect.height);
                    bool enabled = entry.Enabled;
                    Widgets.CheckboxLabeled(checkRect, displayName, ref enabled);
                    entry.Enabled = enabled;

                    string key = paneKey + ":" + entry.StatDefName;
                    if (!numericBuffers.TryGetValue(key, out string buffer))
                        buffer = entry.Value.ToString("0.###", CultureInfo.InvariantCulture);

                    Rect valueRect = new Rect(rowRect.xMax - valueWidth, rowRect.y, valueWidth, 23f);
                    // Factor/Offset live in separate scroll views with matching local row coordinates.
                    // Give every numeric field a stable, unique IMGUI name so keyboard focus cannot
                    // be confused between the two panes or neighboring StatDef rows.
                    string controlName = "LillyApparelStatCloner_"
                        + (paneKey == "base" ? "Base_" : paneKey == "factor" ? "Factor_" : "Offset_") + entry.StatDefName;
                    GUI.SetNextControlName(controlName);
                    string changed = Widgets.TextField(valueRect, buffer);
                    numericBuffers[key] = changed;
                    if (float.TryParse(changed, NumberStyles.Float, CultureInfo.InvariantCulture, out float value)
                        && !float.IsNaN(value) && !float.IsInfinity(value))
                        entry.Value = value;

                    string tooltip = "표시 이름: " + translatedName
                        + "\nStatDefName: " + entry.StatDefName
                        + "\n적용 방식: " + (paneKey == "base" ? "Stat Bases (기본값)"
                            : paneKey == "factor" ? "Stat Factor (배율)" : "Stat Offset (가산)")
                        + "\n\n" + description;
                    TooltipHandler.TipRegion(rowRect, tooltip);
                    y += RowHeight;
                }
            }
            Widgets.EndScrollView();
        }

        private string GetStatModKey(string statDefName)
        {
            return statModByDefName.TryGetValue(statDefName, out string packageId)
                ? packageId
                : "Ludeon.Core";
        }

        private void DrawStatModGroupHeader(Rect rect, string modName, int count)
        {
            Widgets.DrawBoxSolid(rect, new Color(0.035f, 0.15f, 0.17f, 0.96f));
            Widgets.DrawBoxSolid(new Rect(rect.x, rect.y, 3f, rect.height),
                new Color(0.1f, 0.82f, 0.86f, 1f));

            Color previousColor = GUI.color;
            Text.Anchor = TextAnchor.MiddleLeft;
            GUI.color = new Color(0.72f, 0.96f, 0.97f, 1f);
            Widgets.Label(new Rect(rect.x + 8f, rect.y, Mathf.Max(0f, rect.width - 12f), rect.height),
                modName + "  (" + count + ")");
            GUI.color = previousColor;
            Text.Anchor = TextAnchor.UpperLeft;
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

        private void ShowStatModFilterMenu(string paneKey)
        {
            var options = new List<FloatMenuOption>
            {
                new FloatMenuOption("전체 항목", () => SetStatModFilter(paneKey, AllStatModsFilter))
            };

            foreach (StatModFilter filter in statModFilters)
            {
                string packageId = filter.PackageId;
                string label = filter.Label;
                options.Add(new FloatMenuOption(label, () => SetStatModFilter(paneKey, packageId)));
            }

            Find.WindowStack.Add(new FloatMenu(options));
        }

        private void SetStatModFilter(string paneKey, string packageId)
        {
            if (paneKey == "base")
            {
                statBaseModFilter = packageId;
                statBaseScroll = Vector2.zero;
            }
            else if (paneKey == "factor")
            {
                factorModFilter = packageId;
                factorScroll = Vector2.zero;
            }
            else
            {
                offsetModFilter = packageId;
                offsetScroll = Vector2.zero;
            }
        }

        private string GetStatModFilterLabel(string packageId)
        {
            if (string.Equals(packageId, AllStatModsFilter, StringComparison.Ordinal))
                return "전체 항목";

            return statModLabels.TryGetValue(packageId, out string label)
                ? label
                : packageId;
        }

        private bool IsVisible(StatValueSetting entry, string selectedMod)
        {
            if (entry == null) return false;

            if (!string.Equals(selectedMod, AllStatModsFilter, StringComparison.Ordinal))
            {
                if (!statModByDefName.TryGetValue(entry.StatDefName, out string sourceMod)
                    || !string.Equals(sourceMod, selectedMod, StringComparison.Ordinal))
                    return false;
            }

            if (string.IsNullOrWhiteSpace(searchText)) return true;

            StatDef stat = DefDatabase<StatDef>.GetNamedSilentFail(entry.StatDefName);
            string translatedName = stat?.LabelCap.ToString() ?? entry.StatDefName;
            string description = stat?.description ?? string.Empty;
            string query = searchText.Trim();
            return translatedName.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0
                || entry.StatDefName.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0
                || description.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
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

        private bool IsVisible(StatValueSetting entry)
        {
            return IsVisible(entry, AllStatModsFilter);
        }
    }
}
