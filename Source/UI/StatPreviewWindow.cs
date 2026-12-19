using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Lilly.ApparelStatCloner.Generation;
using Lilly.ApparelStatCloner.Settings;

namespace Lilly.ApparelStatCloner.UI
{
    /// <summary>
    /// Compares a clean, temporary humanlike pawn with and without one selected preview apparel.
    /// No live pawn, source Def, generated Def or DefDatabase entry is changed.
    /// </summary>
    public sealed class StatPreviewWindow : Window
    {
        private enum PreviewTab { Pawn, Apparel }

        private sealed class StatComparison
        {
            public float Before;
            public float After;
        }

        private const float HeaderHeight = 25f;
        private const float RowHeight = 24f;
        private const string UnclassifiedCategoryKey = "__LILLY_PREVIEW_UNCLASSIFIED__";

        private readonly LillyApparelStatClonerMod mod;
        private readonly ApparelClonerSettings settings;
        private readonly List<StatDef> pawnStats;
        private readonly List<StatDef> apparelStats;
        private readonly Dictionary<StatDef, StatComparison> pawnComparisons =
            new Dictionary<StatDef, StatComparison>();
        private readonly Dictionary<StatDef, StatComparison> apparelComparisons =
            new Dictionary<StatDef, StatComparison>();
        private readonly Dictionary<string, bool> collapsedCategories =
            new Dictionary<string, bool>(StringComparer.Ordinal);

        private Pawn previewPawn;
        private Apparel previewApparel;
        private ThingDef previewApparelDef;
        private ThingDef sourceApparelDef;
        private ThingDef previewStuff;
        private string selectedApparelDefName;
        private string statusMessage = "미리보기를 초기화하는 중입니다.";
        private string searchText = string.Empty;
        private Vector2 scrollPosition;
        private PreviewTab selectedTab = PreviewTab.Pawn;
        private bool onlyChanged;
        private bool initialized;

        public StatPreviewWindow(LillyApparelStatClonerMod mod)
        {
            this.mod = mod;
            settings = mod.Settings;
            settings.EnsureDefaults();

            pawnStats = DefDatabase<StatDef>.AllDefsListForReading
                .Where(stat => stat != null && !stat.alwaysHide
                    && stat.showOnPawns && stat.showOnHumanlikes
                    && stat.showOnNonWildManHumanlikes)
                .OrderBy(stat => stat.category == null ? int.MaxValue : stat.category.displayOrder)
                .ThenBy(stat => stat.category?.label ?? "미분류", StringComparer.OrdinalIgnoreCase)
                .ThenBy(stat => stat.label ?? stat.defName, StringComparer.OrdinalIgnoreCase)
                .ThenBy(stat => stat.defName, StringComparer.Ordinal)
                .ToList();

            apparelStats = DefDatabase<StatDef>.AllDefsListForReading
                .Where(stat => stat != null && !stat.alwaysHide && stat.showOnNonWorkTables)
                .OrderBy(stat => stat.category == null ? int.MaxValue : stat.category.displayOrder)
                .ThenBy(stat => stat.category?.label ?? "미분류", StringComparer.OrdinalIgnoreCase)
                .ThenBy(stat => stat.label ?? stat.defName, StringComparer.OrdinalIgnoreCase)
                .ThenBy(stat => stat.defName, StringComparer.Ordinal)
                .ToList();

            selectedApparelDefName = GetAvailableApparelDefNames().FirstOrDefault();

            forcePause = true;
            absorbInputAroundWindow = true;
            closeOnClickedOutside = false;
            doCloseX = true;
            doCloseButton = false;
            draggable = false;
            resizeable = false;
            preventCameraMotion = true;
        }

        public override Vector2 InitialSize =>
            new Vector2(global::Verse.UI.screenWidth * 0.94f, global::Verse.UI.screenHeight * 0.92f);

        protected override float Margin => 0f;

        public override void DoWindowContents(Rect inRect)
        {
            Widgets.DrawMenuSection(inRect);
            Rect content = inRect.ContractedBy(10f);

            if (!initialized)
                InitializePreviewPawn();

            DrawTopBar(content);
            float controlsY = content.y + 54f;
            DrawControls(content, controlsY);

            float tableHeaderY = controlsY + 32f;
            Rect tableHeader = new Rect(content.x, tableHeaderY, content.width, HeaderHeight);
            DrawTableHeader(tableHeader);

            Rect listRect = new Rect(content.x, tableHeader.yMax + 2f,
                content.width, Mathf.Max(100f, content.yMax - tableHeader.yMax - 2f));
            DrawStatList(listRect);
        }

        public override void PreClose()
        {
            CleanupPreviewObjects();
            base.PreClose();
        }

        private void DrawTopBar(Rect content)
        {
            Rect titleRect = new Rect(content.x, content.y, Mathf.Max(0f, content.width - 420f), 27f);
            Widgets.Label(titleRect, "폰 통계 미리보기");

            const float buttonGap = 5f;
            const float refreshWidth = 80f;
            const float chooseWidth = 300f;
            Rect refreshRect = new Rect(content.xMax - refreshWidth, content.y,
                refreshWidth, 27f);
            Rect chooseRect = new Rect(refreshRect.x - buttonGap - chooseWidth, content.y,
                chooseWidth, 27f);

            if (Widgets.ButtonText(chooseRect, GetSelectedApparelLabel()))
                OpenApparelMenu();
            if (Widgets.ButtonText(refreshRect, "재계산"))
                RefreshPreview();

            Widgets.Label(new Rect(content.x, content.y + 29f, content.width, 22f),
                "기준 폰: 성인 인간형 / 남성 / 25세 / 백스토리·이념·장비 없음    |    " + statusMessage);
            TooltipHandler.TipRegion(new Rect(content.x, content.y + 29f, content.width, 22f),
                "기본 정착민을 대표하는 고정 조건의 임시 폰입니다. 실제 정착민이나 월드 폰을 선택하거나 변경하지 않습니다.");
        }

        private void DrawControls(Rect content, float y)
        {
            Rect pawnTabRect = new Rect(content.x, y, 135f, 25f);
            Rect apparelTabRect = new Rect(pawnTabRect.xMax + 4f, y, 135f, 25f);
            if (Widgets.ButtonText(pawnTabRect, selectedTab == PreviewTab.Pawn
                ? "▶ 폰 통계 변화" : "폰 통계 변화"))
            {
                selectedTab = PreviewTab.Pawn;
                scrollPosition = Vector2.zero;
            }
            if (Widgets.ButtonText(apparelTabRect, selectedTab == PreviewTab.Apparel
                ? "▶ 의류 자체 스탯" : "의류 자체 스탯"))
            {
                selectedTab = PreviewTab.Apparel;
                scrollPosition = Vector2.zero;
            }

            Rect changedRect = new Rect(apparelTabRect.xMax + 14f, y, 145f, 25f);
            Widgets.CheckboxLabeled(changedRect, "변화 있는 항목만", ref onlyChanged);

            float searchWidth = Mathf.Min(360f, content.width * 0.3f);
            Rect searchRect = new Rect(content.xMax - searchWidth, y, searchWidth, 25f);
            GUI.SetNextControlName("LillyApparelStatPreview_Search");
            searchText = Widgets.TextField(searchRect, searchText);
            TooltipHandler.TipRegion(searchRect, "표시 이름, StatDefName 또는 설명을 검색합니다.");
        }

        private void DrawTableHeader(Rect rect)
        {
            float nameWidth = rect.width * 0.42f;
            float valueWidth = (rect.width - nameWidth) / 3f;
            Widgets.DrawMenuSection(rect);

            Widgets.Label(new Rect(rect.x + 6f, rect.y, nameWidth - 6f, rect.height), "통계 항목");
            if (selectedTab == PreviewTab.Pawn)
            {
                Widgets.Label(new Rect(rect.x + nameWidth, rect.y, valueWidth, rect.height), "착용 전");
                Widgets.Label(new Rect(rect.x + nameWidth + valueWidth, rect.y, valueWidth, rect.height), "착용 후");
                Widgets.Label(new Rect(rect.x + nameWidth + valueWidth * 2f, rect.y, valueWidth, rect.height), "변화");
            }
            else
            {
                Widgets.Label(new Rect(rect.x + nameWidth, rect.y, valueWidth, rect.height), "원본 의류");
                Widgets.Label(new Rect(rect.x + nameWidth + valueWidth, rect.y, valueWidth, rect.height), "설정 적용");
                Widgets.Label(new Rect(rect.x + nameWidth + valueWidth * 2f, rect.y, valueWidth, rect.height), "변화");
            }
        }

        private void DrawStatList(Rect outRect)
        {
            List<StatDef> source = selectedTab == PreviewTab.Pawn ? pawnStats : apparelStats;
            IEnumerable<StatDef> filtered = FilterStats(source);
            if (onlyChanged)
                filtered = filtered.Where(HasMeaningfulChange);

            List<IGrouping<string, StatDef>> groups = filtered
                .GroupBy(GetCategoryKey)
                .OrderBy(group => group.First().category == null
                    ? int.MaxValue : group.First().category.displayOrder)
                .ThenBy(group => group.First().category?.label ?? "미분류", StringComparer.OrdinalIgnoreCase)
                .ThenBy(group => group.Key, StringComparer.Ordinal)
                .ToList();

            if (groups.Count == 0)
            {
                Widgets.Label(new Rect(outRect.x, outRect.y, outRect.width, 30f),
                    selectedTab == PreviewTab.Pawn
                        ? "표시할 폰 통계가 없습니다. 미리보기 폰이나 의류 선택 상태를 확인하세요."
                        : "표시할 의류 스탯이 없습니다.");
                return;
            }

            float viewHeight = 0f;
            foreach (IGrouping<string, StatDef> group in groups)
                viewHeight += HeaderHeight + (IsCategoryCollapsed(group.Key) ? 0f : group.Count() * RowHeight);

            float viewWidth = Mathf.Max(0f, outRect.width - 16f);
            Rect viewRect = new Rect(0f, 0f, viewWidth, Mathf.Max(outRect.height, viewHeight));
            Widgets.BeginScrollView(outRect, ref scrollPosition, viewRect);

            float y = 0f;
            foreach (IGrouping<string, StatDef> group in groups)
            {
                bool collapsed = IsCategoryCollapsed(group.Key);
                Rect categoryRect = new Rect(0f, y, viewWidth, HeaderHeight);
                string marker = collapsed ? "▶ " : "▼ ";
                Widgets.DrawMenuSection(categoryRect);
                if (Widgets.ButtonText(categoryRect,
                    marker + GetCategoryLabel(group.First()) + " (" + group.Count() + ")"))
                    collapsedCategories[group.Key] = !collapsed;
                y += HeaderHeight;

                if (collapsed)
                    continue;

                foreach (StatDef stat in group)
                {
                    DrawStatRow(new Rect(0f, y, viewWidth, RowHeight), stat);
                    y += RowHeight;
                }
            }

            Widgets.EndScrollView();
        }

        private void DrawStatRow(Rect rowRect, StatDef stat)
        {
            float nameWidth = rowRect.width * 0.42f;
            float valueWidth = (rowRect.width - nameWidth) / 3f;
            Rect nameRect = new Rect(rowRect.x + 6f, rowRect.y, nameWidth - 6f, rowRect.height);
            Widgets.Label(nameRect, stat.LabelCap.ToString());
            TooltipHandler.TipRegion(nameRect,
                stat.LabelCap + "\n" + stat.defName + "\n" + (stat.description ?? string.Empty));

            Dictionary<StatDef, StatComparison> values =
                selectedTab == PreviewTab.Pawn ? pawnComparisons : apparelComparisons;
            if (!values.TryGetValue(stat, out StatComparison comparison))
                return;

            float delta = comparison.After - comparison.Before;
            Rect beforeRect = new Rect(rowRect.x + nameWidth, rowRect.y, valueWidth, rowRect.height);
            Rect afterRect = new Rect(beforeRect.xMax, rowRect.y, valueWidth, rowRect.height);
            Rect deltaRect = new Rect(afterRect.xMax, rowRect.y, valueWidth, rowRect.height);

            Widgets.Label(beforeRect, FormatValue(stat, comparison.Before));
            Widgets.Label(afterRect, FormatValue(stat, comparison.After));

            Color oldColor = GUI.color;
            if (delta > 0.0001f)
                GUI.color = new Color(0.68f, 1f, 0.68f, 1f);
            else if (delta < -0.0001f)
                GUI.color = new Color(1f, 0.72f, 0.72f, 1f);
            Widgets.Label(deltaRect, FormatDelta(stat, delta));
            GUI.color = oldColor;
        }

        private void InitializePreviewPawn()
        {
            initialized = true;
            if (Current.Game == null)
            {
                statusMessage = "게임 내에서만 미리보기를 사용할 수 있습니다.";
                return;
            }

            try
            {
                // Isolate pawn-generation randomness so opening the preview does not advance
                // the colony's current random sequence.
                Rand.PushState(1280064579);
                try
                {
                    var request = new PawnGenerationRequest(
                        PawnKindDefOf.Colonist,
                        faction: null,
                        context: PawnGenerationContext.NonPlayer,
                        forceGenerateNewPawn: true,
                        canGeneratePawnRelations: false,
                        allowFood: false,
                        allowAddictions: false,
                        fixedBiologicalAge: 25f,
                        fixedChronologicalAge: 25f,
                        fixedGender: Gender.Male,
                        forceNoIdeo: true,
                        forceNoBackstory: true,
                        maximumAgeTraits: 0,
                        minimumAgeTraits: 0,
                        forceNoGear: true);

                    previewPawn = PawnGenerator.GeneratePawn(request);
                }
                finally
                {
                    Rand.PopState();
                }

                if (previewPawn == null)
                {
                    statusMessage = "기본 테스트 폰을 생성하지 못했습니다.";
                    return;
                }

                CaptureBaselinePawnStats();
                RefreshPreview();
            }
            catch (Exception ex)
            {
                statusMessage = "미리보기 초기화 실패: " + ex.GetType().Name;
                Log.Error("[Lilly Apparel Stat Cloner] 스탯 미리보기 초기화 실패:\n" + ex);
                CleanupPreviewObjects();
            }
        }

        private void CaptureBaselinePawnStats()
        {
            pawnComparisons.Clear();
            foreach (StatDef stat in pawnStats)
            {
                try
                {
                    float baseline = stat.Worker.GetValue(StatRequest.For(previewPawn), true);
                    pawnComparisons[stat] = new StatComparison { Before = baseline, After = baseline };
                }
                catch (Exception ex)
                {
                    Log.Warning("[Lilly Apparel Stat Cloner] 미리보기 기준 스탯 계산 생략: "
                        + stat.defName + " (" + ex.GetType().Name + ")");
                }
            }
        }

        private void RefreshPreview()
        {
            if (previewPawn == null || previewPawn.Destroyed)
            {
                statusMessage = "테스트 폰을 사용할 수 없습니다.";
                return;
            }

            ClearPreviewApparel();
            apparelComparisons.Clear();
            sourceApparelDef = null;
            previewApparelDef = null;
            previewStuff = null;

            if (string.IsNullOrWhiteSpace(selectedApparelDefName))
            {
                statusMessage = "의류 설정에서 복제 대상으로 선택한 의류가 없습니다.";
                ResetPawnAfterValuesToBaseline();
                return;
            }

            sourceApparelDef = DefDatabase<ThingDef>.GetNamedSilentFail(selectedApparelDefName);
            if (sourceApparelDef == null || sourceApparelDef.apparel == null)
            {
                statusMessage = "선택한 원본 의류를 찾을 수 없습니다.";
                ResetPawnAfterValuesToBaseline();
                return;
            }

            try
            {
                previewApparelDef = ApparelDefGenerator.CreatePreviewApparelDef(sourceApparelDef, settings);
                if (previewApparelDef == null)
                    throw new InvalidOperationException("미리보기용 의류 Def 생성 실패");

                if (previewApparelDef.MadeFromStuff)
                {
                    previewStuff = GenStuff.DefaultStuffFor(sourceApparelDef);
                    if (previewStuff == null)
                        throw new InvalidOperationException("기본 재료를 찾을 수 없습니다.");
                }

                previewApparel = ThingMaker.MakeThing(previewApparelDef, previewStuff) as Apparel;
                if (previewApparel == null)
                    throw new InvalidOperationException("미리보기 의류 Thing 생성 실패");

                if (!ApparelUtility.HasPartsToWear(previewPawn, previewApparelDef)
                    || !previewApparel.PawnCanWear(previewPawn, true))
                {
                    previewApparel.Destroy(DestroyMode.Vanish);
                    previewApparel = null;
                    statusMessage = "기본 테스트 폰이 이 의류를 착용할 수 없습니다.";
                    ResetPawnAfterValuesToBaseline();
                    CalculateApparelComparisons();
                    return;
                }

                previewPawn.apparel.Wear(previewApparel, false);
                if (!previewPawn.apparel.WornApparel.Contains(previewApparel))
                {
                    previewApparel.Destroy(DestroyMode.Vanish);
                    previewApparel = null;
                    statusMessage = "테스트 폰에 의류를 착용하지 못했습니다.";
                    ResetPawnAfterValuesToBaseline();
                    CalculateApparelComparisons();
                    return;
                }

                CalculatePawnAfterValues();
                CalculateApparelComparisons();
                statusMessage = "현재 입력값을 임시 의류에 적용했습니다.";
            }
            catch (Exception ex)
            {
                ClearPreviewApparel();
                ResetPawnAfterValuesToBaseline();
                statusMessage = "의류 미리보기 실패: " + ex.GetType().Name;
                Log.Error("[Lilly Apparel Stat Cloner] 의류 스탯 미리보기 실패:\n" + ex);
            }
        }

        private void CalculatePawnAfterValues()
        {
            foreach (StatDef stat in pawnStats)
            {
                if (!pawnComparisons.TryGetValue(stat, out StatComparison comparison))
                    continue;

                try
                {
                    comparison.After = stat.Worker.GetValue(StatRequest.For(previewPawn), true);
                }
                catch (Exception ex)
                {
                    Log.Warning("[Lilly Apparel Stat Cloner] 미리보기 적용 스탯 계산 생략: "
                        + stat.defName + " (" + ex.GetType().Name + ")");
                }
            }
        }

        private void ResetPawnAfterValuesToBaseline()
        {
            foreach (StatComparison comparison in pawnComparisons.Values)
                comparison.After = comparison.Before;
        }

        private void CalculateApparelComparisons()
        {
            if (sourceApparelDef == null || previewApparelDef == null)
                return;

            foreach (StatDef stat in apparelStats)
            {
                try
                {
                    float before = stat.Worker.GetValue(
                        StatRequest.For(sourceApparelDef, previewStuff, QualityCategory.Normal), true);
                    float after = stat.Worker.GetValue(
                        StatRequest.For(previewApparelDef, previewStuff, QualityCategory.Normal), true);

                    apparelComparisons[stat] = new StatComparison { Before = before, After = after };
                }
                catch (Exception ex)
                {
                    Log.Warning("[Lilly Apparel Stat Cloner] 의류 자체 스탯 계산 생략: "
                        + stat.defName + " (" + ex.GetType().Name + ")");
                }
            }
        }

        private void ClearPreviewApparel()
        {
            if (previewApparel == null)
                return;

            if (previewPawn?.apparel != null
                && previewPawn.apparel.WornApparel.Contains(previewApparel))
                previewPawn.apparel.Remove(previewApparel);

            if (!previewApparel.Destroyed)
                previewApparel.Destroy(DestroyMode.Vanish);
            previewApparel = null;
        }

        private void CleanupPreviewObjects()
        {
            ClearPreviewApparel();

            if (previewPawn != null && !previewPawn.Destroyed)
                previewPawn.Destroy(DestroyMode.Vanish);

            previewPawn = null;
            previewApparelDef = null;
            sourceApparelDef = null;
        }

        private void OpenApparelMenu()
        {
            List<ThingDef> choices = GetAvailableApparelDefNames()
                .Select(name => DefDatabase<ThingDef>.GetNamedSilentFail(name))
                .Where(def => def != null && def.apparel != null)
                .OrderBy(def => def.label ?? def.defName, StringComparer.OrdinalIgnoreCase)
                .ThenBy(def => def.defName, StringComparer.Ordinal)
                .ToList();

            if (choices.Count == 0)
            {
                Messages.Message("의류 설정에서 복제 대상으로 선택한 의류가 없습니다.",
                    MessageTypeDefOf.RejectInput, false);
                return;
            }

            var options = choices.Select(def =>
            {
                ThingDef captured = def;
                string label = captured.LabelCap + " [" + captured.defName + "]";
                return new FloatMenuOption(label, () => SetSelectedApparel(captured.defName));
            }).ToList();

            Find.WindowStack.Add(new FloatMenu(options));
        }

        private void SetSelectedApparel(string defName)
        {
            if (string.Equals(selectedApparelDefName, defName, StringComparison.Ordinal))
                return;

            selectedApparelDefName = defName;
            RefreshPreview();
            scrollPosition = Vector2.zero;
        }

        private List<string> GetAvailableApparelDefNames()
        {
            return (settings.SelectedThingDefNames ?? new List<string>())
                .Where(name => !string.IsNullOrWhiteSpace(name))
                .Distinct(StringComparer.Ordinal)
                .Where(name =>
                {
                    ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail(name);
                    return def != null && def.apparel != null;
                })
                .ToList();
        }

        private string GetSelectedApparelLabel()
        {
            ThingDef def = string.IsNullOrWhiteSpace(selectedApparelDefName)
                ? null : DefDatabase<ThingDef>.GetNamedSilentFail(selectedApparelDefName);
            string label = def == null
                ? "미리보기 의류 선택"
                : def.LabelCap + " [" + def.defName + "]";
            return "의류: " + label;
        }

        private IEnumerable<StatDef> FilterStats(IEnumerable<StatDef> source)
        {
            string query = (searchText ?? string.Empty).Trim();
            if (query.Length == 0)
                return source;

            return source.Where(stat =>
                (stat.label ?? string.Empty).IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0
                || stat.defName.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0
                || (stat.description ?? string.Empty).IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0);
        }

        private bool HasMeaningfulChange(StatDef stat)
        {
            Dictionary<StatDef, StatComparison> values =
                selectedTab == PreviewTab.Pawn ? pawnComparisons : apparelComparisons;
            return values.TryGetValue(stat, out StatComparison comparison)
                && Mathf.Abs(comparison.After - comparison.Before) > 0.0001f;
        }

        private bool IsCategoryCollapsed(string key)
        {
            return collapsedCategories.TryGetValue(key, out bool collapsed) && collapsed;
        }

        private static string GetCategoryKey(StatDef stat)
        {
            return stat.category == null ? UnclassifiedCategoryKey : stat.category.defName;
        }

        private static string GetCategoryLabel(StatDef stat)
        {
            return stat.category == null ? "미분류" : stat.category.LabelCap.ToString();
        }

        private static string FormatValue(StatDef stat, float value)
        {
            return stat.Worker.ValueToString(value, true, ToStringNumberSense.Absolute);
        }

        private static string FormatDelta(StatDef stat, float delta)
        {
            string formatted = FormatValue(stat, delta);
            return delta > 0.0001f ? "+" + formatted : formatted;
        }
    }
}
