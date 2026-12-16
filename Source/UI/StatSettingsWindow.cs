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
        private Vector2 factorScroll;
        private Vector2 offsetScroll;
        private Vector2 commonSettingsScroll;
        private string searchText = string.Empty;
        private string newApparelTag = string.Empty;
        private string newTradeTag = string.Empty;
        private bool showCost = true;
        private bool showApparelTagSettings;
        private bool showTradeTagSettings;
        private bool showBodyPartSettings;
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

            int visibleCount = settings.StatFactorSettings.Count(IsVisible);
            int factorEnabled = settings.StatFactorSettings.Count(x => x != null && x.Enabled);
            int offsetEnabled = settings.StatOffsetSettings.Count(x => x != null && x.Enabled);
            Widgets.Label(new Rect(content.x, content.y + 58f, content.width, 23f),
                "전체 StatDef " + settings.StatFactorSettings.Count + "개"
                + "  |  검색 결과 " + visibleCount + "개"
                + "  |  Factor 적용 " + factorEnabled + "개"
                + "  |  Offset 적용 " + offsetEnabled + "개");

            float paneY = content.y + 84f;
            float paneHeight = content.height - 84f;
            float paneWidth = (content.width - PaneGap * 2f) / 3f;
            Rect factorRect = new Rect(content.x, paneY, paneWidth, paneHeight);
            Rect offsetRect = new Rect(factorRect.xMax + PaneGap, paneY, paneWidth, paneHeight);
            Rect commonRect = new Rect(offsetRect.xMax + PaneGap, paneY, paneWidth, paneHeight);

            DrawStatPane(factorRect, "Stat Factor (배율)", settings.StatFactorSettings, true, ref factorScroll);
            DrawStatPane(offsetRect, "Stat Offset (가산)", settings.StatOffsetSettings, false, ref offsetScroll);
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
            contentHeight += 27f + (showCost ? 53f : 0f);
            contentHeight += 27f + (showApparelTagSettings ? settings.ApparelTags.Count * 26f + 30f : 0f);
            contentHeight += 27f + (showTradeTagSettings ? allTradeTags.Count * 24f + 30f : 0f);
            contentHeight += 27f + (showBodyPartSettings ? allBodyPartGroups.Count * 24f : 0f);

            Rect scrollRect = new Rect(inner.x, inner.y + 26f, inner.width, inner.height - 26f);
            Rect viewRect = new Rect(0f, 0f, Mathf.Max(0f, inner.width - 16f), Mathf.Max(scrollRect.height, contentHeight));
            Widgets.BeginScrollView(scrollRect, ref commonSettingsScroll, viewRect);

            float y = 0f;
            DrawCostSettings(viewRect.width, ref y);
            DrawApparelTags(viewRect.width, ref y);
            DrawTradeTags(viewRect.width, ref y);
            DrawBodyPartGroups(viewRect.width, ref y);
            Widgets.EndScrollView();
        }

        private void DrawCostSettings(float width, ref float y)
        {
            showCost = DrawSectionHeader("Costs", showCost, width, ref y);
            if (!showCost) return;
            if (Widgets.RadioButtonLabeled(new Rect(0f, y, width, 24f), "천 1개 고정", settings.UseFixedClothCost))
                settings.UseFixedClothCost = true;
            y += 25f;
            if (Widgets.RadioButtonLabeled(new Rect(0f, y, width, 24f), "원본 비용 상속", !settings.UseFixedClothCost))
                settings.UseFixedClothCost = false;
            y += 28f;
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

        private void DrawBodyPartGroups(float width, ref float y)
        {
            showBodyPartSettings = DrawSectionHeader("Covered Body Parts 추가", showBodyPartSettings, width, ref y);
            if (!showBodyPartSettings) return;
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

        private void DrawStatPane(Rect rect, string title, List<StatValueSetting> entries, bool factor, ref Vector2 scroll)
        {
            Widgets.DrawMenuSection(rect);
            Rect inner = rect.ContractedBy(7f);

            int enabledCount = entries.Count(x => x != null && x.Enabled);
            Widgets.Label(new Rect(inner.x, inner.y, inner.width, 24f),
                title + "  (" + enabledCount + " / " + entries.Count + ")");

            Rect scrollRect = new Rect(inner.x, inner.y + 26f, inner.width, inner.height - 26f);
            List<StatValueSetting> visible = entries.Where(IsVisible).ToList();
            float viewWidth = Mathf.Max(0f, inner.width - 16f);
            float contentHeight = Mathf.Max(scrollRect.height, visible.Count * RowHeight + 4f);
            Rect viewRect = new Rect(0f, 0f, viewWidth, contentHeight);

            Widgets.BeginScrollView(scrollRect, ref scroll, viewRect);
            float y = 0f;
            foreach (StatValueSetting entry in visible)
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

                string key = (factor ? "factor:" : "offset:") + entry.StatDefName;
                if (!numericBuffers.TryGetValue(key, out string buffer))
                    buffer = entry.Value.ToString("0.###", CultureInfo.InvariantCulture);

                Rect valueRect = new Rect(rowRect.xMax - valueWidth, rowRect.y, valueWidth, 23f);
                // Factor/Offset live in separate scroll views with matching local row coordinates.
                // Give every numeric field a stable, unique IMGUI name so keyboard focus cannot
                // be confused between the two panes or neighboring StatDef rows.
                string controlName = "LillyApparelStatCloner_"
                    + (factor ? "Factor_" : "Offset_") + entry.StatDefName;
                GUI.SetNextControlName(controlName);
                string changed = Widgets.TextField(valueRect, buffer);
                numericBuffers[key] = changed;
                if (float.TryParse(changed, NumberStyles.Float, CultureInfo.InvariantCulture, out float value)
                    && !float.IsNaN(value) && !float.IsInfinity(value))
                    entry.Value = value;

                string tooltip = "표시 이름: " + translatedName
                    + "\nStatDefName: " + entry.StatDefName
                    + "\n적용 방식: " + (factor ? "Stat Factor (배율)" : "Stat Offset (가산)")
                    + "\n\n" + description;
                TooltipHandler.TipRegion(rowRect, tooltip);
                y += RowHeight;
            }
            Widgets.EndScrollView();
        }

        private bool IsVisible(StatValueSetting entry)
        {
            if (entry == null) return false;
            if (string.IsNullOrWhiteSpace(searchText)) return true;

            StatDef stat = DefDatabase<StatDef>.GetNamedSilentFail(entry.StatDefName);
            string translatedName = stat?.LabelCap.ToString() ?? entry.StatDefName;
            string description = stat?.description ?? string.Empty;
            string query = searchText.Trim();
            return translatedName.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0
                || entry.StatDefName.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0
                || description.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
