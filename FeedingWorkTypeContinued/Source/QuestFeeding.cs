using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

[assembly: AssemblyVersion("1.0.4.0")]

namespace FeedingWorkTypeContinued
{
    public sealed class FeedingSettings : ModSettings
    {
        public bool allowQuestPawns = true;

        public override void ExposeData()
        {
            Scribe_Values.Look(ref allowQuestPawns, "allowQuestPawns", true);
        }
    }

    public sealed class FeedingMod : Mod
    {
        internal static FeedingSettings Settings;

        public FeedingMod(ModContentPack pack) : base(pack)
        {
            Settings = GetSettings<FeedingSettings>();
            new Harmony("disk117.feedingworktypecontinued").PatchAll(typeof(FeedingMod).Assembly);
        }

        public override string SettingsCategory() => "FWT_SettingsTitle".Translate();

        public override void DoSettingsWindowContents(Rect rect)
        {
            var list = new Listing_Standard();
            list.Begin(rect);
            bool previous = Settings.allowQuestPawns;
            list.CheckboxLabeled("FWT_AllowQuestPawns".Translate(), ref Settings.allowQuestPawns);
            list.Gap(6f);
            list.Label("FWT_QuestExplanation".Translate());
            list.End();
            if (previous != Settings.allowQuestPawns) QuestFeeding.RefreshGuests();
        }
    }

    // Only remove the quest's blanket ban on Feeding. Other sources of incapacity
    // (age, health, backstory, title, etc.) still go through the game's own checks.
    [HarmonyPatch(typeof(QuestPart_WorkDisabled), nameof(QuestPart_WorkDisabled.DisabledWorkTypes), MethodType.Getter)]
    internal static class QuestFeeding
    {
        private static bool RestrictsAllWork(QuestPart_WorkDisabled part)
            => part.State == QuestPartState.Enabled && (part.disabledWorkTags & WorkTags.AllWork) != 0;

        [HarmonyPostfix]
        static void Postfix(QuestPart_WorkDisabled __instance, ref IEnumerable<WorkTypeDef> __result)
        {
            if (FeedingMod.Settings?.allowQuestPawns == true && RestrictsAllWork(__instance))
                __result = ExceptFeeding(__result);
        }

        private static IEnumerable<WorkTypeDef> ExceptFeeding(IEnumerable<WorkTypeDef> disabled)
        {
            foreach (var work in disabled)
                if (work.defName != "FWT_Feeding") yield return work;
        }

        // Called only when the checkbox changes. Refresh the same cached work lists
        // the game consults for automatic and player-ordered jobs, without cancelling jobs.
        internal static void RefreshGuests()
        {
            if (Current.Game == null || Find.QuestManager == null) return;
            foreach (var quest in Find.QuestManager.ActiveQuestsListForReading)
            {
                if (quest.State != QuestState.Ongoing) continue;
                foreach (var entry in quest.PartsListForReading)
                {
                    if (!(entry is QuestPart_WorkDisabled part) || !RestrictsAllWork(part)) continue;
                    foreach (var pawn in part.pawns)
                        if (pawn != null && !pawn.Destroyed) LoadEligibility.ClearWorkCaches(pawn);
                }
            }
        }
    }

    // The right-click menu skips its incapacity check for nonzero priorities.
    // After a live toggle, respect the quest restriction without erasing the player's priority.
    [HarmonyPatch(typeof(FloatMenuOptionProvider_WorkGivers), "ScannerShouldSkip")]
    internal static class FeedingOrders
    {
        [HarmonyPostfix]
        static void Postfix(Pawn pawn, WorkGiver_Scanner scanner, ref bool __result)
        {
            if (__result || FeedingMod.Settings?.allowQuestPawns != false) return;
            var work = scanner.def?.workType;
            if (work?.defName == "FWT_Feeding" && pawn.workSettings?.Initialized == true &&
                pawn.workSettings.GetPriority(work) > 0 && pawn.WorkTypeIsDisabled(work))
                __result = true;
        }
    }
}
