using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Lilly.ApparelStatCloner.Settings;
using Lilly.ApparelStatCloner.UI;

namespace Lilly.ApparelStatCloner
{
    public sealed class LillyApparelStatClonerMod : Mod
    {
        public const string HarmonyId = "Lilly.ApparelStatCloner";
        private static bool harmonyPatched;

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
            float y = area.y;

            float buttonGap = 8f;
            float buttonWidth = (area.width - buttonGap) / 2f;
            Rect apparelButtonRect = new Rect(area.x, y, buttonWidth, 30f);
            Rect statButtonRect = new Rect(apparelButtonRect.xMax + buttonGap, y, buttonWidth, 30f);
            if (Widgets.ButtonText(apparelButtonRect, "의류 설정 열기"))
                Find.WindowStack.Add(new ApparelClonerWindow(this));
            if (Widgets.ButtonText(statButtonRect, "스탯 설정"))
                Find.WindowStack.Add(new StatSettingsWindow(this));
            y += 36f;

            Widgets.Label(new Rect(area.x, y, area.width, 58f),
                "선택한 원본 의류 ThingDef를 복제해 별도 의류 Def로 등록합니다.\n원본 의류는 변경하지 않으며, 이름과 복제 설정은 게임 재시작 후 반영됩니다.\n의류가 아닌 ThingDef는 처리하지 않습니다.");
            y += 62f;

            Widgets.Label(new Rect(area.x, y, 150f, 24f), "Def 이름 앞에 추가할 문자열");
            Rect defNameRect = new Rect(area.x + 154f, y, Mathf.Max(80f, area.width - 154f), 24f);
            string nextPrefix = Widgets.TextField(defNameRect, Settings.DefNamePrefix);
            if (nextPrefix != Settings.DefNamePrefix)
            {
                Settings.DefNamePrefix = nextPrefix;
                WriteSettings();
            }
            y += 28f;

            Widgets.Label(new Rect(area.x, y, 150f, 24f), "Label 뒤에 추가할 문자열");
            Rect labelRect = new Rect(area.x + 154f, y, Mathf.Max(80f, area.width - 154f), 24f);
            string nextSuffix = Widgets.TextField(labelRect, Settings.LabelSuffix);
            if (nextSuffix != Settings.LabelSuffix)
            {
                Settings.LabelSuffix = nextSuffix;
                WriteSettings();
            }
            y += 30f;

            string previewDefName = Settings.EffectiveDefNamePrefix + "Apparel_CollarShirt";
            Widgets.Label(new Rect(area.x, y, area.width, 42f),
                "생성 예시: " + previewDefName + "  |  셔츠" + Settings.EffectiveLabelSuffix);
            TooltipHandler.TipRegion(new Rect(area.x, y, area.width, 42f),
                "DefName에는 영문자, 숫자, 밑줄(_)만 반영됩니다. Label 문자열은 입력한 그대로 붙습니다.");
        }

        public override void WriteSettings()
        {
            base.WriteSettings();
        }
    }
}
