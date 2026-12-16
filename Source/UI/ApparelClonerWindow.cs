using System;
using System.Collections.Generic;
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
        private const float SidePaneMinimum = 210f;

        private sealed class ModFilterInfo
        {
            public string Key;
            public string Label;
            public string PackageId;
        }

        private readonly LillyApparelStatClonerMod mod;
        private readonly ApparelClonerSettings settings;
        private readonly List<ThingDef> allApparel;
        private readonly List<string> allTradeTags;
        private readonly List<BodyPartGroupDef> allBodyPartGroups;
        private readonly List<ModFilterInfo> modFilters;
        private readonly List<ThingCategoryDef> allCategories;
        private readonly List<BodyPartGroupDef> filterBodyPartGroups;
        private readonly List<ApparelLayerDef> allLayers;
        private readonly List<string> allApparelTags;
        private readonly List<string> filterTradeTags;
        private readonly Dictionary<string, string> modLabels = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly Dictionary<string, string> modPackageIds = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly Dictionary<string, string> categoryLabels = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly Dictionary<string, string> bodyPartLabels = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly Dictionary<string, string> layerLabels = new Dictionary<string, string>(StringComparer.Ordinal);

        private readonly HashSet<string> selectedMods = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> selectedApparelTags = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> selectedTradeTags = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> selectedCategories = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> selectedBodyPartGroups = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> selectedLayers = new HashSet<string>(StringComparer.Ordinal);

        // These indexes are built once. Rendering filter rows must not rescan every apparel Def.
        private readonly Dictionary<string, int> modTotalCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly Dictionary<string, int> categoryTotalCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly Dictionary<string, int> apparelTagTotalCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly Dictionary<string, int> tradeTagTotalCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly Dictionary<string, int> bodyPartTotalCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly Dictionary<string, int> layerTotalCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly Dictionary<string, int> modSelectedCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly Dictionary<string, int> categorySelectedCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly Dictionary<string, int> apparelTagSelectedCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly Dictionary<string, int> tradeTagSelectedCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly Dictionary<string, int> bodyPartSelectedCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly Dictionary<string, int> layerSelectedCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly HashSet<string> selectedDefNames = new HashSet<string>(StringComparer.Ordinal);
        private List<ThingDef> filteredApparelCache = new List<ThingDef>();
        private bool filteredApparelDirty = true;
        private int filteredSelectedCount;
        private float filterViewportHeight;

        private Vector2 filterScroll;
        private Vector2 apparelScroll;
        private Vector2 settingsScroll;
        private string searchText = string.Empty;
        private string filterSearchText = string.Empty;
        private string newApparelTag = string.Empty;
        private string newTradeTag = string.Empty;
        private string filterPresetName = string.Empty;
        private bool selectedOnly;
        private bool showMods = true;
        private bool showCategories = true;
        private bool showApparelTags = true;
        private bool showTradeTags;
        private bool showBodyParts;
        private bool showLayers;
        private bool showCost = true;
        private bool showApparelTagSettings;
        private bool showTradeTagSettings;
        private bool showBodyPartSettings;

        public ApparelClonerWindow(LillyApparelStatClonerMod mod)
        {
            this.mod = mod;
            settings = mod.Settings;
            settings.EnsureDefaults();

            // Generated clones belong to this mod's content pack and must not become new source items.
            allApparel = DefDatabase<ThingDef>.AllDefsListForReading
                .Where(x => x != null && x.apparel != null && x.modContentPack != mod.Content)
                .OrderBy(x => x.label ?? x.defName, StringComparer.OrdinalIgnoreCase)
                .ThenBy(x => x.defName, StringComparer.Ordinal).ToList();

            allTradeTags = ApparelTradeTagUtility.DiscoverAllTradeTags();
            allBodyPartGroups = DefDatabase<BodyPartGroupDef>.AllDefsListForReading
                .OrderBy(x => x.label ?? x.defName, StringComparer.OrdinalIgnoreCase).ToList();

            modFilters = allApparel.GroupBy(GetModKey)
                .Select(group =>
                {
                    ThingDef first = group.First();
                    string label = first.modContentPack?.Name ?? "알 수 없는 출처";
                    string packageId = first.modContentPack?.PackageId ?? string.Empty;
                    return new ModFilterInfo { Key = group.Key, Label = label, PackageId = packageId };
                })
                .OrderBy(x => x.Label, StringComparer.OrdinalIgnoreCase)
                .ThenBy(x => x.Key, StringComparer.Ordinal).ToList();

            foreach (ModFilterInfo item in modFilters)
            {
                modLabels[item.Key] = item.Label;
                modPackageIds[item.Key] = item.PackageId;
            }

            allCategories = ExpandCategoryHierarchy(allApparel.SelectMany(x => x.thingCategories ?? new List<ThingCategoryDef>()))
                .Where(x => x != null).GroupBy(x => x.defName).Select(x => x.First())
                .OrderBy(x => GetCategoryPath(x), StringComparer.OrdinalIgnoreCase).ToList();
            foreach (ThingCategoryDef category in allCategories)
                categoryLabels[category.defName] = GetCategoryPath(category) ?? category.defName;

            filterBodyPartGroups = allApparel.SelectMany(x => x.apparel.bodyPartGroups ?? new List<BodyPartGroupDef>())
                .Where(x => x != null).GroupBy(x => x.defName).Select(x => x.First())
                .OrderBy(x => x.label ?? x.defName, StringComparer.OrdinalIgnoreCase).ToList();
            foreach (BodyPartGroupDef group in filterBodyPartGroups)
                bodyPartLabels[group.defName] = group.label ?? group.defName;

            allLayers = allApparel.SelectMany(x => x.apparel.layers ?? new List<ApparelLayerDef>())
                .Where(x => x != null).GroupBy(x => x.defName).Select(x => x.First())
                .OrderBy(x => x.label ?? x.defName, StringComparer.OrdinalIgnoreCase).ToList();
            foreach (ApparelLayerDef layer in allLayers)
                layerLabels[layer.defName] = layer.label ?? layer.defName;

            allApparelTags = allApparel.SelectMany(x => x.apparel.tags ?? new List<string>())
                .Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.Ordinal)
                .OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();

            filterTradeTags = allApparel.SelectMany(x => x.tradeTags ?? new List<string>())
                .Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.Ordinal)
                .OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();

            BuildTotalFilterCounts();
            RebuildSelectedFilterCounts();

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
            float sideWidth = Mathf.Max(SidePaneMinimum, content.width / 6f);
            float spacing = 6f;
            if (sideWidth * 2f + spacing * 2f > content.width - 360f)
                sideWidth = Mathf.Max(170f, (content.width - 360f - spacing * 2f) / 2f);

            float centerWidth = content.width - sideWidth * 2f - spacing * 2f;
            Rect filterRect = new Rect(content.x, content.y, sideWidth, content.height);
            Rect apparelRect = new Rect(filterRect.xMax + spacing, content.y, centerWidth, content.height);
            Rect settingsRect = new Rect(apparelRect.xMax + spacing, content.y, sideWidth, content.height);

            DrawFilterPane(filterRect);
            DrawApparelPane(apparelRect);
            DrawSettingsPane(settingsRect);
        }

        public override void PreClose()
        {
            base.PreClose();
            mod.WriteSettings();
        }

        private void DrawFilterPane(Rect rect)
        {
            Widgets.DrawMenuSection(rect);
            Rect inner = rect.ContractedBy(7f);
            Rect scrollRect = new Rect(inner.x, inner.y, inner.width, inner.height);
            filterViewportHeight = inner.height;
            float contentHeight = 330f + settings.FilterPresets.Count * 27f;
            contentHeight += showMods ? modFilters.Count * 24f : 0f;
            contentHeight += showCategories ? allCategories.Count * 24f : 0f;
            contentHeight += showApparelTags ? allApparelTags.Count * 24f : 0f;
            contentHeight += showTradeTags ? filterTradeTags.Count * 24f : 0f;
            contentHeight += showBodyParts ? filterBodyPartGroups.Count * 24f : 0f;
            contentHeight += showLayers ? allLayers.Count * 24f : 0f;
            Rect viewRect = new Rect(0f, 0f, Mathf.Max(0f, inner.width - 16f), Mathf.Max(inner.height, contentHeight));

            Widgets.BeginScrollView(scrollRect, ref filterScroll, viewRect);
            float y = 0f;
            Widgets.Label(new Rect(0f, y, viewRect.width, 25f), "의류 필터");
            y += 27f;

            filterSearchText = Widgets.TextField(new Rect(0f, y, viewRect.width, 25f), filterSearchText);
            TooltipHandler.TipRegion(new Rect(0f, y, viewRect.width, 25f), "필터 그룹 안의 모드명, PackageId, 카테고리, 태그를 검색합니다.");
            y += 29f;

            float halfWidth = (viewRect.width - 4f) / 2f;
            if (Widgets.ButtonText(new Rect(0f, y, halfWidth, 25f), "필터 초기화"))
                ResetFilters();
            bool nextSelectedOnly = selectedOnly;
            Widgets.CheckboxLabeled(new Rect(halfWidth + 4f, y, halfWidth, 25f), "선택만", ref nextSelectedOnly);
            if (selectedOnly != nextSelectedOnly)
            {
                selectedOnly = nextSelectedOnly;
                filteredApparelDirty = true;
            }
            y += 28f;

            filterPresetName = Widgets.TextField(new Rect(0f, y, viewRect.width - 52f, 25f), filterPresetName);
            if (Widgets.ButtonText(new Rect(viewRect.width - 48f, y, 48f, 25f), "저장"))
                SaveFilterPreset();
            y += 28f;

            foreach (ApparelFilterPreset preset in settings.FilterPresets.ToList())
            {
                if (preset == null) continue;
                float buttonWidth = Mathf.Max(32f, (viewRect.width - 58f) / 2f);
                Widgets.Label(new Rect(0f, y, Mathf.Max(50f, viewRect.width - buttonWidth * 2f - 8f), 24f), preset.Name);
                if (Widgets.ButtonText(new Rect(viewRect.width - buttonWidth * 2f - 4f, y, buttonWidth, 24f), "적용"))
                    LoadFilterPreset(preset);
                if (Widgets.ButtonText(new Rect(viewRect.width - buttonWidth, y, buttonWidth, 24f), "삭제"))
                {
                    settings.FilterPresets.Remove(preset);
                    mod.WriteSettings();
                }
                TooltipHandler.TipRegion(new Rect(0f, y, viewRect.width, 24f), "저장한 필터 조합: " + preset.Name);
                y += 26f;
            }

            DrawFilterGroup("출처 모드", modFilters.Select(x => x.Key), selectedMods, ref showMods, viewRect.width, ref y,
                GetModLabel, GetModTotalCount, GetModSelectedCount, GetModTooltip);
            DrawFilterGroup("의류 카테고리", allCategories.Select(x => x.defName), selectedCategories, ref showCategories, viewRect.width, ref y,
                GetCategoryLabel, GetCategoryTotalCount, GetCategorySelectedCount, GetCategoryTooltip);
            DrawFilterGroup("Apparel Tags", allApparelTags, selectedApparelTags, ref showApparelTags, viewRect.width, ref y,
                x => x, GetApparelTagTotalCount, GetApparelTagSelectedCount, x => "Apparel Tag: " + x);
            DrawFilterGroup("Trade Tags", filterTradeTags, selectedTradeTags, ref showTradeTags, viewRect.width, ref y,
                x => x, GetTradeTagTotalCount, GetTradeTagSelectedCount, x => "Trade Tag: " + x);
            DrawFilterGroup("착용 부위", filterBodyPartGroups.Select(x => x.defName), selectedBodyPartGroups, ref showBodyParts, viewRect.width, ref y,
                GetBodyPartLabel, GetBodyPartTotalCount, GetBodyPartSelectedCount, GetBodyPartTooltip);
            DrawFilterGroup("착용 레이어", allLayers.Select(x => x.defName), selectedLayers, ref showLayers, viewRect.width, ref y,
                GetLayerLabel, GetLayerTotalCount, GetLayerSelectedCount, GetLayerTooltip);

            Widgets.EndScrollView();
        }

        private void DrawFilterGroup(string title, IEnumerable<string> source, HashSet<string> selected, ref bool expanded,
            float width, ref float y, Func<string, string> displayName, Func<string, int> totalCount,
            Func<string, int> selectedCount, Func<string, string> tooltip)
        {
            // All source collections are already unique; avoid Distinct/ToList allocations every GUI frame.
            IEnumerable<string> all = source;
            int itemCount = source is ICollection<string> collection ? collection.Count : source.Count();

            if (Widgets.ButtonText(new Rect(0f, y, width, 25f),
                (expanded ? "▼ " : "▶ ") + title + " (" + itemCount + ")"))
                expanded = !expanded;
            y += 27f;
            if (!expanded) return;

            string query = filterSearchText?.Trim() ?? string.Empty;
            float viewportTop = filterScroll.y;
            float viewportBottom = viewportTop + filterViewportHeight;

            foreach (string key in all)
            {
                string name = displayName(key);
                if (!string.IsNullOrEmpty(query))
                {
                    bool matches = key.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0
                        || name.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
                    if (!matches) continue;
                }

                Rect row = new Rect(0f, y, width, 23f);
                if (row.yMax >= viewportTop && row.y <= viewportBottom)
                {
                    bool isOn = selected.Contains(key);
                    string label = name + " (" + selectedCount(key) + "/" + totalCount(key) + ")";
                    Widgets.CheckboxLabeled(row, label, ref isOn);
                    if (isOn != selected.Contains(key))
                    {
                        if (isOn) selected.Add(key);
                        else selected.Remove(key);
                        filteredApparelDirty = true;
                    }
                    TooltipHandler.TipRegion(row,
                        tooltip(key) + "\n현재 선택된 의류: " + selectedCount(key) + " / 전체: " + totalCount(key));
                }
                y += 24f;
            }
        }

        private void DrawApparelPane(Rect rect)
        {
            Widgets.DrawMenuSection(rect);
            Rect inner = rect.ContractedBy(8f);
            float y = inner.y;

            Widgets.Label(new Rect(inner.x, y, inner.width, 25f), "복제할 의류 선택");
            y += 27f;

            Rect searchRect = new Rect(inner.x, y, inner.width, 27f);
            string nextSearchText = Widgets.TextField(searchRect, searchText);
            if (!string.Equals(searchText, nextSearchText, StringComparison.Ordinal))
            {
                searchText = nextSearchText;
                filteredApparelDirty = true;
            }
            TooltipHandler.TipRegion(searchRect, "의류 표시 이름, DefName, 출처 모드 이름 또는 PackageId로 검색합니다.");
            y += 31f;

            List<ThingDef> filtered = GetFilteredApparel();
            int selectedTotal = selectedDefNames.Count;
            int selectedInResults = filteredSelectedCount;
            Widgets.Label(new Rect(inner.x, y, inner.width, 22f),
                "전체 선택 " + selectedTotal + "개  |  검색 결과 " + filtered.Count + "개  |  결과 중 선택 " + selectedInResults + "개");
            y += 24f;

            float buttonGap = 4f;
            float buttonWidth = (inner.width - buttonGap * 2f) / 3f;
            if (Widgets.ButtonText(new Rect(inner.x, y, buttonWidth, 26f), "결과 전체 선택"))
            {
                foreach (ThingDef def in filtered) AddSelected(def.defName);
                RebuildSelectedFilterCounts();
                filteredApparelDirty = true;
                mod.WriteSettings();
            }
            if (Widgets.ButtonText(new Rect(inner.x + buttonWidth + buttonGap, y, buttonWidth, 26f), "결과 선택 해제"))
            {
                var resultNames = new HashSet<string>(filtered.Select(def => def.defName), StringComparer.Ordinal);
                settings.SelectedThingDefNames.RemoveAll(resultNames.Contains);
                RebuildSelectedFilterCounts();
                filteredApparelDirty = true;
                mod.WriteSettings();
            }
            if (Widgets.ButtonText(new Rect(inner.x + (buttonWidth + buttonGap) * 2f, y, buttonWidth, 26f), "전체 선택 해제"))
            {
                settings.SelectedThingDefNames.Clear();
                RebuildSelectedFilterCounts();
                filteredApparelDirty = true;
                mod.WriteSettings();
            }
            y += 30f;

            Rect viewRect = new Rect(inner.x, y, inner.width, inner.yMax - y);
            int columns = Mathf.Max(1, Mathf.FloorToInt((viewRect.width - 16f + TileGap) / (TileSize + TileGap)));
            int rows = Mathf.CeilToInt(filtered.Count / (float)columns);
            float contentHeight = rows * (TileSize + TileGap) + 4f;
            Rect scrollViewRect = new Rect(0f, 0f, Mathf.Max(0f, viewRect.width - 16f), contentHeight);

            Widgets.BeginScrollView(viewRect, ref apparelScroll, scrollViewRect);

            // Only draw tiles that intersect the visible scroll region.
            float tileStride = TileSize + TileGap;
            int firstVisibleRow = Mathf.Max(0, Mathf.FloorToInt(apparelScroll.y / tileStride));
            int lastVisibleRow = Mathf.Min(rows - 1,
                Mathf.CeilToInt((apparelScroll.y + viewRect.height) / tileStride));
            int firstVisibleIndex = Mathf.Min(filtered.Count, firstVisibleRow * columns);
            int lastVisibleIndex = Mathf.Min(filtered.Count, (lastVisibleRow + 1) * columns);

            for (int i = firstVisibleIndex; i < lastVisibleIndex; i++)
            {
                ThingDef def = filtered[i];
                int col = i % columns;
                int row = i / columns;
                Rect tile = new Rect(col * (TileSize + TileGap), row * (TileSize + TileGap), TileSize, TileSize);
                bool selected = selectedDefNames.Contains(def.defName);

                if (selected)
                    Widgets.DrawBoxSolid(tile, new Color(0.18f, 0.42f, 0.62f, 0.42f));
                else
                    Widgets.DrawBoxSolid(tile, new Color(0f, 0f, 0f, 0.18f));

                if (def.uiIcon != null)
                    Widgets.DrawTextureFitted(tile, def.uiIcon, 1f);
                else
                    Widgets.Label(tile, "?");

                if (selected) Widgets.DrawBox(tile, 2);
                if (Widgets.ButtonInvisible(tile))
                {
                    if (selected) settings.SelectedThingDefNames.Remove(def.defName);
                    else AddSelected(def.defName);
                    RebuildSelectedFilterCounts();
                    filteredApparelDirty = true;
                }

                string sourceLabel = def.modContentPack?.Name ?? "알 수 없는 출처";
                string packageId = def.modContentPack?.PackageId ?? string.Empty;
                TooltipHandler.TipRegion(tile,
                    (def.label ?? def.defName) + "\nDefName: " + def.defName
                    + "\n출처: " + sourceLabel + (string.IsNullOrEmpty(packageId) ? string.Empty : "\nPackageId: " + packageId));
            }
            Widgets.EndScrollView();
        }

        private List<ThingDef> GetFilteredApparel()
        {
            if (!filteredApparelDirty) return filteredApparelCache;

            IEnumerable<ThingDef> defs = allApparel;

            if (selectedMods.Count > 0)
                defs = defs.Where(x => selectedMods.Contains(GetModKey(x)));
            if (selectedApparelTags.Count > 0)
                defs = defs.Where(x => x.apparel.tags != null && x.apparel.tags.Any(selectedApparelTags.Contains));
            if (selectedTradeTags.Count > 0)
                defs = defs.Where(x => x.tradeTags != null && x.tradeTags.Any(selectedTradeTags.Contains));
            if (selectedCategories.Count > 0)
                defs = defs.Where(x => x.thingCategories != null && x.thingCategories.Any(HasSelectedCategoryAncestor));
            if (selectedBodyPartGroups.Count > 0)
                defs = defs.Where(x => x.apparel.bodyPartGroups != null && x.apparel.bodyPartGroups.Any(group => group != null && selectedBodyPartGroups.Contains(group.defName)));
            if (selectedLayers.Count > 0)
                defs = defs.Where(x => x.apparel.layers != null && x.apparel.layers.Any(layer => layer != null && selectedLayers.Contains(layer.defName)));
            if (selectedOnly)
                defs = defs.Where(x => selectedDefNames.Contains(x.defName));

            if (!string.IsNullOrWhiteSpace(searchText))
            {
                string term = searchText.Trim();
                defs = defs.Where(x =>
                {
                    string sourceLabel = x.modContentPack?.Name ?? string.Empty;
                    string packageId = x.modContentPack?.PackageId ?? string.Empty;
                    return (x.label ?? string.Empty).IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0
                        || x.defName.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0
                        || sourceLabel.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0
                        || packageId.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0;
                });
            }

            filteredApparelCache = defs.ToList();
            filteredSelectedCount = filteredApparelCache.Count(def => selectedDefNames.Contains(def.defName));
            filteredApparelDirty = false;
            return filteredApparelCache;
        }

        private void DrawSettingsPane(Rect rect)
        {
            Widgets.DrawMenuSection(rect);
            Rect inner = rect.ContractedBy(7f);
            Widgets.Label(new Rect(inner.x, inner.y, inner.width, 24f), "의류 공통 설정");
            Rect noteRect = new Rect(inner.x, inner.y + 25f, inner.width, 34f);
            Widgets.Label(noteRect, "스탯 관리는 메인 모드 옵션의 '스탯 설정' 창에서 관리합니다.");

            int tradeTagCount = allTradeTags.Concat(settings.TradeTags).Distinct(StringComparer.Ordinal).Count();
            float contentHeight = 0f;
            contentHeight += 27f + (showCost ? 53f : 0f);
            contentHeight += 27f + (showApparelTagSettings ? settings.ApparelTags.Count * 26f + 30f : 0f);
            contentHeight += 27f + (showTradeTagSettings ? tradeTagCount * 24f + 30f : 0f);
            contentHeight += 27f + (showBodyPartSettings ? allBodyPartGroups.Count * 24f : 0f);

            Rect scrollRect = new Rect(inner.x, inner.y + 62f, inner.width, inner.height - 62f);
            Rect viewRect = new Rect(0f, 0f, Mathf.Max(0f, inner.width - 16f), Mathf.Max(scrollRect.height, contentHeight));
            Widgets.BeginScrollView(scrollRect, ref settingsScroll, viewRect);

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

            List<string> all = new List<string>(allTradeTags);
            foreach (string selectedOnlyTag in settings.TradeTags.ToList())
                if (!all.Contains(selectedOnlyTag)) all.Add(selectedOnlyTag);

            foreach (string tag in all.OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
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
                Widgets.CheckboxLabeled(new Rect(0f, y, width, 23f), (group.label ?? group.defName) + " [" + group.defName + "]", ref enabled);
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

        private void ResetFilters()
        {
            selectedMods.Clear();
            selectedApparelTags.Clear();
            selectedTradeTags.Clear();
            selectedCategories.Clear();
            selectedBodyPartGroups.Clear();
            selectedLayers.Clear();
            selectedOnly = false;
            filterSearchText = string.Empty;
            searchText = string.Empty;
            apparelScroll = Vector2.zero;
            filterScroll = Vector2.zero;
            filteredApparelDirty = true;
        }

        private void SaveFilterPreset()
        {
            string name = (filterPresetName ?? string.Empty).Trim();
            if (name.Length == 0) return;

            ApparelFilterPreset preset = settings.FilterPresets.FirstOrDefault(x =>
                string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase));
            if (preset == null)
            {
                preset = new ApparelFilterPreset();
                settings.FilterPresets.Add(preset);
            }

            preset.Name = name;
            preset.ModKeys = selectedMods.ToList();
            preset.ApparelTags = selectedApparelTags.ToList();
            preset.TradeTags = selectedTradeTags.ToList();
            preset.CategoryNames = selectedCategories.ToList();
            preset.BodyPartGroupNames = selectedBodyPartGroups.ToList();
            preset.LayerNames = selectedLayers.ToList();
            preset.SelectedOnly = selectedOnly;
            mod.WriteSettings();
        }

        private void LoadFilterPreset(ApparelFilterPreset preset)
        {
            if (preset == null) return;
            ReplaceSet(selectedMods, preset.ModKeys);
            ReplaceSet(selectedApparelTags, preset.ApparelTags);
            ReplaceSet(selectedTradeTags, preset.TradeTags);
            ReplaceSet(selectedCategories, preset.CategoryNames);
            ReplaceSet(selectedBodyPartGroups, preset.BodyPartGroupNames);
            ReplaceSet(selectedLayers, preset.LayerNames);
            selectedOnly = preset.SelectedOnly;
            filterSearchText = string.Empty;
            apparelScroll = Vector2.zero;
            filteredApparelDirty = true;
        }

        private static void ReplaceSet(HashSet<string> target, IEnumerable<string> source)
        {
            target.Clear();
            if (source == null) return;
            foreach (string value in source)
                if (!string.IsNullOrWhiteSpace(value)) target.Add(value);
        }

        private static string GetModKey(ThingDef def)
        {
            string packageId = def?.modContentPack?.PackageId;
            if (!string.IsNullOrWhiteSpace(packageId)) return packageId;
            string name = def?.modContentPack?.Name;
            return string.IsNullOrWhiteSpace(name) ? "unknown.source" : name;
        }

        private string GetModLabel(string key)
        {
            return modLabels.TryGetValue(key, out string label) ? label : key;
        }

        private string GetModTooltip(string key)
        {
            return "출처 모드: " + GetModLabel(key) + "\nPackageId: "
                + (modPackageIds.TryGetValue(key, out string packageId) && !string.IsNullOrEmpty(packageId) ? packageId : key);
        }

        private int GetModTotalCount(string key) => GetCount(modTotalCounts, key);
        private int GetModSelectedCount(string key) => GetCount(modSelectedCounts, key);

        private string GetCategoryLabel(string key)
        {
            return categoryLabels.TryGetValue(key, out string label) ? label : key;
        }

        private static string GetCategoryPath(ThingCategoryDef category)
        {
            if (category == null) return null;
            var labels = new Stack<string>();
            var visited = new HashSet<string>(StringComparer.Ordinal);
            for (ThingCategoryDef current = category; current != null && visited.Add(current.defName); current = current.parent)
                labels.Push(current.label ?? current.defName);
            return string.Join(" / ", labels);
        }

        private static IEnumerable<ThingCategoryDef> ExpandCategoryHierarchy(IEnumerable<ThingCategoryDef> categories)
        {
            var visited = new HashSet<string>(StringComparer.Ordinal);
            foreach (ThingCategoryDef category in categories)
            {
                for (ThingCategoryDef current = category; current != null;)
                {
                    if (!visited.Add(current.defName)) break;
                    yield return current;
                    current = current.parent;
                }
            }
        }

        private bool HasSelectedCategoryAncestor(ThingCategoryDef category)
        {
            var visited = new HashSet<string>(StringComparer.Ordinal);
            for (ThingCategoryDef current = category; current != null && visited.Add(current.defName); current = current.parent)
                if (selectedCategories.Contains(current.defName)) return true;
            return false;
        }

        private static bool ApparelHasCategory(ThingDef apparel, string categoryName)
        {
            if (apparel?.thingCategories == null) return false;
            foreach (ThingCategoryDef category in apparel.thingCategories)
            {
                var visited = new HashSet<string>(StringComparer.Ordinal);
                for (ThingCategoryDef current = category; current != null && visited.Add(current.defName); current = current.parent)
                    if (current.defName == categoryName) return true;
            }
            return false;
        }

        private string GetCategoryTooltip(string key)
        {
            return "ThingCategoryDef: " + key + "\n표시 이름: " + GetCategoryLabel(key);
        }

        private int GetCategoryTotalCount(string key) => GetCount(categoryTotalCounts, key);
        private int GetCategorySelectedCount(string key) => GetCount(categorySelectedCounts, key);
        private int GetApparelTagTotalCount(string key) => GetCount(apparelTagTotalCounts, key);
        private int GetApparelTagSelectedCount(string key) => GetCount(apparelTagSelectedCounts, key);
        private int GetTradeTagTotalCount(string key) => GetCount(tradeTagTotalCounts, key);
        private int GetTradeTagSelectedCount(string key) => GetCount(tradeTagSelectedCounts, key);

        private string GetBodyPartLabel(string key)
        {
            return bodyPartLabels.TryGetValue(key, out string label) ? label : key;
        }

        private string GetBodyPartTooltip(string key)
        {
            return "BodyPartGroupDef: " + key + "\n표시 이름: " + GetBodyPartLabel(key);
        }

        private int GetBodyPartTotalCount(string key) => GetCount(bodyPartTotalCounts, key);
        private int GetBodyPartSelectedCount(string key) => GetCount(bodyPartSelectedCounts, key);

        private string GetLayerLabel(string key)
        {
            return layerLabels.TryGetValue(key, out string label) ? label : key;
        }

        private string GetLayerTooltip(string key)
        {
            return "ApparelLayerDef: " + key + "\n표시 이름: " + GetLayerLabel(key);
        }

        private int GetLayerTotalCount(string key) => GetCount(layerTotalCounts, key);
        private int GetLayerSelectedCount(string key) => GetCount(layerSelectedCounts, key);

        private void BuildTotalFilterCounts()
        {
            foreach (ThingDef apparel in allApparel)
            {
                Increment(modTotalCounts, GetModKey(apparel));
                AddCategoryAncestorCounts(categoryTotalCounts, apparel);
                AddStringCounts(apparelTagTotalCounts, apparel.apparel.tags);
                AddStringCounts(tradeTagTotalCounts, apparel.tradeTags);
                AddBodyPartCounts(bodyPartTotalCounts, apparel.apparel.bodyPartGroups);
                AddLayerCounts(layerTotalCounts, apparel.apparel.layers);
            }
        }

        private void RebuildSelectedFilterCounts()
        {
            selectedDefNames.Clear();
            foreach (string defName in settings.SelectedThingDefNames)
                if (!string.IsNullOrWhiteSpace(defName)) selectedDefNames.Add(defName);

            modSelectedCounts.Clear();
            categorySelectedCounts.Clear();
            apparelTagSelectedCounts.Clear();
            tradeTagSelectedCounts.Clear();
            bodyPartSelectedCounts.Clear();
            layerSelectedCounts.Clear();

            foreach (ThingDef apparel in allApparel)
            {
                if (!selectedDefNames.Contains(apparel.defName)) continue;
                Increment(modSelectedCounts, GetModKey(apparel));
                AddCategoryAncestorCounts(categorySelectedCounts, apparel);
                AddStringCounts(apparelTagSelectedCounts, apparel.apparel.tags);
                AddStringCounts(tradeTagSelectedCounts, apparel.tradeTags);
                AddBodyPartCounts(bodyPartSelectedCounts, apparel.apparel.bodyPartGroups);
                AddLayerCounts(layerSelectedCounts, apparel.apparel.layers);
            }

            filteredApparelDirty = true;
        }

        private static int GetCount(Dictionary<string, int> counts, string key)
        {
            return counts.TryGetValue(key, out int count) ? count : 0;
        }

        private static void Increment(Dictionary<string, int> counts, string key)
        {
            if (string.IsNullOrEmpty(key)) return;
            counts[key] = GetCount(counts, key) + 1;
        }

        private static void AddStringCounts(Dictionary<string, int> counts, IEnumerable<string> values)
        {
            if (values == null) return;
            var unique = new HashSet<string>(StringComparer.Ordinal);
            foreach (string value in values)
                if (!string.IsNullOrWhiteSpace(value) && unique.Add(value))
                    Increment(counts, value);
        }

        private static void AddCategoryAncestorCounts(Dictionary<string, int> counts, ThingDef apparel)
        {
            if (apparel.thingCategories == null) return;
            var unique = new HashSet<string>(StringComparer.Ordinal);
            foreach (ThingCategoryDef category in apparel.thingCategories)
            {
                var visited = new HashSet<string>(StringComparer.Ordinal);
                for (ThingCategoryDef current = category; current != null && visited.Add(current.defName); current = current.parent)
                    if (unique.Add(current.defName)) Increment(counts, current.defName);
            }
        }

        private static void AddBodyPartCounts(Dictionary<string, int> counts, IEnumerable<BodyPartGroupDef> groups)
        {
            if (groups == null) return;
            var unique = new HashSet<string>(StringComparer.Ordinal);
            foreach (BodyPartGroupDef group in groups)
                if (group != null && unique.Add(group.defName)) Increment(counts, group.defName);
        }

        private static void AddLayerCounts(Dictionary<string, int> counts, IEnumerable<ApparelLayerDef> layers)
        {
            if (layers == null) return;
            var unique = new HashSet<string>(StringComparer.Ordinal);
            foreach (ApparelLayerDef layer in layers)
                if (layer != null && unique.Add(layer.defName)) Increment(counts, layer.defName);
        }

        private void AddSelected(string defName)
        {
            if (selectedDefNames.Add(defName))
                settings.SelectedThingDefNames.Add(defName);
        }

        private static void AddUnique(List<string> list, string value)
        {
            string trimmed = value.Trim();
            if (!list.Contains(trimmed)) list.Add(trimmed);
        }
    }
}
