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
            Rect buttonRect = inRect.ContractedBy(4f);
            if (Widgets.ButtonText(buttonRect, "전체 화면 의류 설정 열기"))
            {
                Find.WindowStack.Add(new ApparelClonerWindow(this));
            }
        }

        public override void WriteSettings()
        {
            base.WriteSettings();
        }
    }
}
