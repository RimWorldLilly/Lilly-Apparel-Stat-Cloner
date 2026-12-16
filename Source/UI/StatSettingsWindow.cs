using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Lilly.ApparelStatCloner.Settings;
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
        private Vector2 factorScroll;
        private Vector2 offsetScroll;
        private string searchText = string.Empty;
        private readonly Dictionary<string, string> numericBuffers =
            new Dictionary<string, string>(StringComparer.Ordinal);

        public StatSettingsWindow(LillyApparelStatClonerMod mod)
        {
            this.mod = mod;
            settings = mod.Settings;
            settings.EnsureDefaults();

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

            Widgets.Label(new Rect(content.x, content.y, content.width, 26f), "스탯 관리");
            Rect searchRect = new Rect(content.x, content.y + 28f, content.width, 27f);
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
            float paneWidth = (content.width - PaneGap) / 2f;
            Rect factorRect = new Rect(content.x, paneY, paneWidth, paneHeight);
            Rect offsetRect = new Rect(factorRect.xMax + PaneGap, paneY, paneWidth, paneHeight);

            DrawStatPane(factorRect, "Stat Factor (배율)", settings.StatFactorSettings, true, ref factorScroll);
            DrawStatPane(offsetRect, "Stat Offset (가산)", settings.StatOffsetSettings, false, ref offsetScroll);
        }

        public override void PreClose()
        {
            base.PreClose();
            mod.WriteSettings();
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
