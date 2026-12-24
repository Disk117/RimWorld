using System;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

[assembly: AssemblyTitle("[1.7] Avoid Mechanoid Sensors [Fork]")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

namespace SensorAvoidance
{
    public sealed class SensorSettings : ModSettings
    {
        public bool allowDrafted;

        public override void ExposeData()
        {
            Scribe_Values.Look(ref allowDrafted, "allowDrafted", false);
        }
    }

    public sealed class SensorMod : Mod
    {
        internal static SensorSettings Settings;
        internal static bool AllowDrafted => Settings?.allowDrafted == true;

        public SensorMod(ModContentPack content) : base(content)
        {
            Settings = GetSettings<SensorSettings>();
            new Harmony("disk117.avoidmechanoidsensorscontinued").PatchAll(typeof(SensorMod).Assembly);
        }

        // The options dialog searches titles, not checkbox labels. For an
        // option-specific search, show the matching term beside the title.
        private static readonly FieldInfo Filter = typeof(Dialog_Options).GetField(
            "modFilter", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly string[] Terms = {
            "[1.7] 避开机械族探测激活器 [Fork]", "[1.7] 避開機械族探測啟動器 [Fork]",
            "Drafted pawns", "征召", "徵召", "Proximity activator",
            "机械族传感器", "機械族感應器", "機械族傳感器", "探测范围", "偵測範圍"
        };

        public override string SettingsCategory()
        {
            string title = "AMS17_Title".Translate();
            var dialog = Find.WindowStack?.WindowOfType<Dialog_Options>();
            if (dialog == null || !(Filter?.GetValue(dialog) is string query) || query.Length < 2 ||
                title.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0 ||
                Content.Name.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)
                return title;

            foreach (var term in Terms)
                if (term.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)
                    return title + " (" + term + ")";
            return title;
        }

        public override void DoSettingsWindowContents(Rect inRect)
        {
            var list = new Listing_Standard();
            list.Begin(inRect);
            list.CheckboxLabeled("AMS17_AllowDrafted".Translate(), ref Settings.allowDrafted);
            list.Gap(6f);
            list.Label("AMS17_Explanation".Translate());
            list.End();
        }
    }
}
