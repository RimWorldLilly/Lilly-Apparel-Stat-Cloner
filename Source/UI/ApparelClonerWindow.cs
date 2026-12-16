using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Lilly.ApparelStatCloner.Generation;
using Lilly.ApparelStatCloner.Settings;
using RimWorld;
using UnityEngine;
using Verse;

namespace Lilly.ApparelStatCloner.UI
{
    public sealed class ApparelClonerWindow : Window
    {
        private const float TileSize = 64f;
        private const float TileGap = 3f;
        private const float RightPaneMinimum = 300f;

        private readonly LillyApparelStatClonerMod mod;
        private readonly ApparelClonerSettings settings;
        private readonly List<ThingDef> allApparel;
        private readonly List<string> allTradeTags;
        private readonly List<BodyPartGroupDef> allBodyPartGroups;
        private Vector2 apparelScroll;
        private Vector2 settingsScroll;
        private string searchText = string.Empty;
        private string newApparelTag = string.Empty;
        private string newTradeTag = string.Empty;
        private readonly Dictionary<string, string> numericBuffers = new Dictionary<string, string>(StringComparer.Ordinal);

        public ApparelClonerWindow(LillyApparelStatClonerMod mod)
        {
            this.mod = mod;
            settings = mod.Settings;
            settings.EnsureDefaults();
            allApparel = DefDatabase<ThingDef>.AllDefsListForReading
                .Where(x => x != null && x.apparel != null && !x.defName.StartsWith("LillyApparelStatCloner_", StringComparison.Ordinal))
                .OrderBy(x => x.label ?? x.defName, StringComparer.OrdinalIgnoreCase)
                .ThenBy(x => x.defName, StringComparer.Ordinal).ToList();
            allTradeTags = ApparelTradeTagUtility.DiscoverAllTradeTags();
            allBodyPartGroups = DefDatabase<BodyPartGroupDef>.AllDefsListForReading
                .OrderBy(x => x.label ?? x.defName, StringComparer.OrdinalIgnoreCase).ToList();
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
            float leftWidth = content.width * (2f / 3f);
            float rightWidth = content.width - leftWidth - 8f;
            if (rightWidth < RightPaneMinimum)
            {
                rightWidth = RightPaneMinimum;
                leftWidth = content.width - rightWidth - 8f;
            }

            Rect leftRect = new Rect(content.x, content.y, leftWidth, content.height);
            Rect rightRect = new Rect(leftRect.xMax + 8f, content.y, rightWidth, content.height);

            DrawApparelPane(leftRect);
            DrawSettingsPane(rightRect);
        }

        public override void PreClose()
        {
            base.PreClose();
            mod.WriteSettings();
        }

        private void DrawApparelPane(Rect rect)
        {
            Widgets.DrawMenuSection(rect);
            Rect inner = rect.ContractedBy(8f);
            float y = inner.y;
            Widgets.Label(new Rect(inner.x, y, inner.width, 26f), "복제할 의류 선택");
            y += 29f;

            Rect searchRect = new Rect(inner.x, y, inner.width, 28f);
            searchText = Widgets.TextField(searchRect, searchText);
            TooltipHandler.TipRegion(searchRect, "의류 표시 이름 또는 DefName으로 검색합니다.");
            y += 34f;

            float buttonWidth = (inner.width - 12f) / 3f;
            if (Widgets.ButtonText(new Rect(inner.x, y, buttonWidth, 28f), "검색 결과 전체 선택"))
            {
                foreach (ThingDef def in GetFilteredApparel())
                    AddSelected(def.defName);
            }
            if (Widgets.ButtonText(new Rect(inner.x + buttonWidth + 6f, y, buttonWidth, 28f), "전체 해제"))
                settings.SelectedThingDefNames.Clear();
            if (Widgets.ButtonText(new Rect(inner.x + (buttonWidth + 6f) * 2f, y, buttonWidth, 28f), "선택 저장"))
                mod.WriteSettings();
            y += 34f;

            int selectedCount = settings.SelectedThingDefNames.Count;
            Widgets.Label(new Rect(inner.x, y, inner.width, 22f), "선택: " + selectedCount + "개  |  타일/클릭 영역: 64 × 64 px");
            y += 24f;

            Rect viewRect = new Rect(inner.x, y, inner.width, inner.yMax - y);
            List<ThingDef> filtered = GetFilteredApparel();
            int columns = Mathf.Max(1, Mathf.FloorToInt((viewRect.width - 16f + TileGap) / (TileSize + TileGap)));
            int rows = Mathf.CeilToInt(filtered.Count / (float)columns);
            float contentHeight = rows * (TileSize + TileGap) + 4f;
            Rect scrollViewRect = new Rect(0f, 0f, Mathf.Max(0f, viewRect.width - 16f), contentHeight);

            Widgets.BeginScrollView(viewRect, ref apparelScroll, scrollViewRect);
            for (int i = 0; i < filtered.Count; i++)
            {
                ThingDef def = filtered[i];
                int col = i % columns;
                int row = i / columns;
                Rect tile = new Rect(col * (TileSize + TileGap), row * (TileSize + TileGap), TileSize, TileSize);
                bool selected = settings.SelectedThingDefNames.Contains(def.defName);

                if (selected)
                    Widgets.DrawBoxSolid(tile, new Color(0.18f, 0.42f, 0.62f, 0.42f));
                else
                    Widgets.DrawBoxSolid(tile, new Color(0f, 0f, 0f, 0.18f));

                if (def.uiIcon != null)
                    Widgets.DrawTextureFitted(tile, def.uiIcon, 1f);
                else
                    Widgets.Label(tile, "?");

                if (selected)
                    Widgets.DrawBox(tile, 2);
                if (Widgets.ButtonInvisible(tile))
                {
                    if (selected) settings.SelectedThingDefNames.Remove(def.defName);
                    else AddSelected(def.defName);
                }
                TooltipHandler.TipRegion(tile, (def.label ?? def.defName) + "\n" + def.defName);
            }
            Widgets.EndScrollView();
        }

        private List<ThingDef> GetFilteredApparel()
        {
            IEnumerable<ThingDef> defs = allApparel;
            if (!string.IsNullOrWhiteSpace(searchText))
            {
                string term = searchText.Trim();
                defs = defs.Where(x => (x.label ?? string.Empty).IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0
                    || x.defName.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0);
            }
            return defs.ToList();
        }

        private void AddSelected(string defName)
        {
            if (!settings.SelectedThingDefNames.Contains(defName))
                settings.SelectedThingDefNames.Add(defName);
        }

        private void DrawSettingsPane(Rect rect)
        {
            Widgets.DrawMenuSection(rect);
            Rect inner = rect.ContractedBy(8f);
            Widgets.Label(new Rect(inner.x, inner.y, inner.width, 26f), "선택 의류에 적용할 공통 설정");

            float contentHeight = 100f
                + (settings.StatFactorSettings.Count + settings.StatOffsetSettings.Count) * 28f
                + settings.ApparelTags.Count * 30f
                + Math.Max(1, settings.TradeTags.Count + settings.DisabledTradeTags.Count + allTradeTags.Count) * 27f
                + allBodyPartGroups.Count * 27f
                + 300f;
            Rect scrollRect = new Rect(inner.x, inner.y + 30f, inner.width, inner.height - 30f);
            Rect viewRect = new Rect(0f, 0f, inner.width - 16f, contentHeight);

            Widgets.BeginScrollView(scrollRect, ref settingsScroll, viewRect);
            float y = 0f;
            DrawCostSettings(viewRect.width, ref y);
            DrawStatList("Stat Factor", settings.StatFactorSettings, 1f, viewRect.width, ref y, true);
            DrawStatList("Stat Offset", settings.StatOffsetSettings, 0f, viewRect.width, ref y, false);
            DrawApparelTags(viewRect.width, ref y);
            DrawTradeTags(viewRect.width, ref y);
            DrawBodyPartGroups(viewRect.width, ref y);
            Widgets.Label(new Rect(0f, y + 10f, viewRect.width, 42f), "변경 사항은 게임 설정에 저장됩니다. 생성 Def는 다음 게임 시작 시 반영됩니다.");
            Widgets.EndScrollView();
        }

        private void DrawCostSettings(float width, ref float y)
        {
            DrawSectionHeader("Costs", width, ref y);
            if (Widgets.RadioButtonLabeled(new Rect(0f, y, width, 26f), "천 1개 고정 (기본값)", settings.UseFixedClothCost))
                settings.UseFixedClothCost = true;
            y += 27f;
            if (Widgets.RadioButtonLabeled(new Rect(0f, y, width, 26f), "원본 costList 상속", !settings.UseFixedClothCost))
                settings.UseFixedClothCost = false;
            y += 34f;
        }

        private void DrawStatList(string title, List<StatValueSetting> entries, float defaultValue, float width, ref float y, bool factor)
        {
            DrawSectionHeader(title, width, ref y);
            for (int i = 0; i < entries.Count; i++)
            {
                StatValueSetting entry = entries[i];
                if (entry == null) continue;
                StatDef stat = DefDatabase<StatDef>.GetNamedSilentFail(entry.StatDefName);
                string label = stat?.LabelCap.ToString() ?? entry.StatDefName;
                string key = (factor ? "factor:" : "offset:") + entry.StatDefName;
                if (!numericBuffers.TryGetValue(key, out string buffer))
                    buffer = entry.Value.ToString("0.###", CultureInfo.InvariantCulture);

                Rect row = new Rect(0f, y, width, 26f);
                Rect checkRect = new Rect(row.x, row.y, Mathf.Max(80f, width - 92f), row.height);
                Widgets.CheckboxLabeled(checkRect, label, ref entry.Enabled);
                Rect valueRect = new Rect(row.xMax - 86f, row.y + 1f, 84f, 24f);
                string changed = Widgets.TextField(valueRect, buffer);
                numericBuffers[key] = changed;
                if (float.TryParse(changed, NumberStyles.Float, CultureInfo.InvariantCulture, out float value)
                    && !float.IsNaN(value) && !float.IsInfinity(value))
                    entry.Value = value;
                y += 27f;
            }
            y += 8f;
        }

        private void DrawApparelTags(float width, ref float y)
        {
            DrawSectionHeader("Apparel Tags", width, ref y);
            for (int i = 0; i < settings.ApparelTags.Count; i++)
            {
                Rect row = new Rect(0f, y, width, 26f);
                settings.ApparelTags[i] = Widgets.TextField(new Rect(row.x, row.y, row.width - 32f, row.height), settings.ApparelTags[i]);
                if (Widgets.ButtonText(new Rect(row.xMax - 28f, row.y, 28f, row.height), "X"))
                {
                    settings.ApparelTags.RemoveAt(i--);
                }
                y += 28f;
            }
            Rect addRect = new Rect(0f, y, width - 54f, 26f);
            newApparelTag = Widgets.TextField(addRect, newApparelTag);
            if (Widgets.ButtonText(new Rect(width - 50f, y, 50f, 26f), "추가") && !string.IsNullOrWhiteSpace(newApparelTag))
            {
                AddUnique(settings.ApparelTags, newApparelTag);
                newApparelTag = string.Empty;
            }
            y += 34f;
        }

        private void DrawTradeTags(float width, ref float y)
        {
            DrawSectionHeader("Trade Tags", width, ref y);
            List<string> all = new List<string>(allTradeTags);
            foreach (string selectedOnly in settings.TradeTags.ToList())
                if (!all.Contains(selectedOnly)) all.Add(selectedOnly);
            foreach (string disabledOnly in settings.DisabledTradeTags.ToList())
                if (!all.Contains(disabledOnly)) all.Add(disabledOnly);
            foreach (string tag in all.OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
            {
                bool enabled = settings.TradeTags.Contains(tag);
                Widgets.CheckboxLabeled(new Rect(0f, y, width, 25f), tag, ref enabled);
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
                y += 26f;
            }
            Rect addRect = new Rect(0f, y, width - 54f, 26f);
            newTradeTag = Widgets.TextField(addRect, newTradeTag);
            if (Widgets.ButtonText(new Rect(width - 50f, y, 50f, 26f), "추가") && !string.IsNullOrWhiteSpace(newTradeTag))
            {
                AddUnique(settings.TradeTags, newTradeTag);
                settings.DisabledTradeTags.Remove(newTradeTag.Trim());
                newTradeTag = string.Empty;
            }
            y += 34f;
        }

        private void DrawBodyPartGroups(float width, ref float y)
        {
            DrawSectionHeader("Covered Body Parts", width, ref y);
            foreach (BodyPartGroupDef group in allBodyPartGroups)
            {
                bool enabled = settings.BodyPartGroupNames.Contains(group.defName);
                Widgets.CheckboxLabeled(new Rect(0f, y, width, 25f), (group.label ?? group.defName) + "  [" + group.defName + "]", ref enabled);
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
                y += 26f;
            }
        }

        private static void DrawSectionHeader(string label, float width, ref float y)
        {
            y += 4f;
            Widgets.Label(new Rect(0f, y, width, 25f), label);
            y += 26f;
            Widgets.DrawLineHorizontal(0f, y, width);
            y += 5f;
        }

        private static void AddUnique(List<string> list, string value)
        {
            string trimmed = value.Trim();
            if (!list.Contains(trimmed)) list.Add(trimmed);
        }
    }
}
