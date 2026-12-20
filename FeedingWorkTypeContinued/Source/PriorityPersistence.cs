using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Xml;
using HarmonyLib;
using RimWorld;
using Verse;

namespace FeedingWorkTypeContinued
{
    [HarmonyPatch(typeof(Pawn_WorkSettings), nameof(Pawn_WorkSettings.ExposeData))]
    internal static class PriorityPersistence
    {
        private const string SaveKey = "fwtPrioritiesByName";

        // One short, immutable string per work type and ordinary priority. Only
        // text is retained. Each saving thread has its own bounded table.
        [ThreadStatic] private static string[] priorityText;

        internal static List<string> SaveEntries(List<WorkTypeDef> types, DefMap<WorkTypeDef, int> priorities)
        {
            const int levels = 5;
            var text = priorityText;
            if (text == null || text.Length != types.Count * levels)
                priorityText = text = new string[types.Count * levels];
            var entries = new List<string>(types.Count);
            for (int i = 0; i < types.Count; i++)
            {
                var type = types[i];
                int value = priorities[type];
                string name = type.defName;
                if ((uint)value >= levels)
                {
                    // Work-management mods can use additional priority levels.
                    entries.Add(name + "=" + value.ToString(CultureInfo.InvariantCulture));
                    continue;
                }
                int slot = i * levels + value;
                string entry = text[slot];
                // Defs can change order or name without changing the list length.
                if (entry == null || entry.Length != name.Length + 2 || !entry.StartsWith(name, StringComparison.Ordinal))
                    text[slot] = entry = name + "=" + value.ToString(CultureInfo.InvariantCulture);
                entries.Add(entry);
            }
            return entries;
        }

        // Use the stored number. GetPriority normalizes enabled jobs to 3 in simple mode.
        [HarmonyPrefix]
        static void Prefix(DefMap<WorkTypeDef, int> ___priorities, out int[] __state)
        {
            __state = null;
            if (Scribe.mode != LoadSaveMode.PostLoadInit || ___priorities == null) return;
            var types = DefDatabase<WorkTypeDef>.AllDefsListForReading;
            __state = new int[types.Count];
            for (int i = 0; i < types.Count; i++) __state[i] = ___priorities[types[i]];
        }

        [HarmonyPostfix]
        static void Postfix(Pawn ___pawn, DefMap<WorkTypeDef, int> ___priorities, int[] __state)
        {
            if (___priorities == null) return;
            var types = DefDatabase<WorkTypeDef>.AllDefsListForReading;
            if (Scribe.mode == LoadSaveMode.PostLoadInit && __state != null)
            {
                LoadEligibility pending = null;
                for (int i = 0; i < __state.Length; i++)
                {
                    if (__state[i] <= 0 || ___priorities[types[i]] != 0) continue;
                    pending ??= Current.Game?.GetComponent<LoadEligibility>();
                    pending?.Remember(___pawn, types[i], __state[i]);
                }
                return;
            }
            if (Scribe.mode != LoadSaveMode.Saving && Scribe.mode != LoadSaveMode.LoadingVars) return;
            List<string> entries = null;
            if (Scribe.mode == LoadSaveMode.Saving)
                entries = SaveEntries(types, ___priorities);
            Scribe_Collections.Look(ref entries, SaveKey, LookMode.Value);
            if (Scribe.mode == LoadSaveMode.LoadingVars && entries != null)
                Restore(entries, types, ___priorities);
            else if (Scribe.mode == LoadSaveMode.LoadingVars)
                RestoreLegacy(types, ___priorities);
        }

        internal static List<WorkTypeDef> PrepareLegacyOrder(List<WorkTypeDef> types, List<string> savedIds)
        {
            var mods = LoadedModManager.RunningModsListForReading;
            var patched = LoadedModManager.PatchedDefsForReading;
            var owners = types.Select(t => patched.Contains(t) ? null : t.modContentPack?.PackageId).ToArray();
            return LegacyOrder(types, owners, savedIds, mods.Select(m => m.PackageId).ToList());
        }

        // Native DefMap pads/truncates values. Read the original list before assigning anything.
        private static void RestoreLegacy(List<WorkTypeDef> types, DefMap<WorkTypeDef, int> priorities)
        {
            var savedIds = ScribeMetaHeaderUtility.loadedModIdsList;
            var vals = Scribe.loader.curXmlParent?["priorities"]?["vals"];
            if (savedIds == null || vals == null) return;
            var load = Current.Game?.GetComponent<LoadEligibility>();
            var order = load == null ? PrepareLegacyOrder(types, savedIds) : load.OrderForLoad(types, savedIds);
            if (order == null) return;
            var numbers = new List<int>(order.Count);
            foreach (XmlNode element in vals.ChildNodes)
            {
                if (element.NodeType != XmlNodeType.Element) continue;
                if (element.Name != "li" || !int.TryParse(element.InnerText, NumberStyles.None,
                    CultureInfo.InvariantCulture, out int value)) return;
                numbers.Add(value);
            }
            if (numbers.Count != order.Count) return;
            for (int i = 0; i < order.Count; i++) priorities[order[i]] = numbers[i];
            if (order.Count != types.Count)
                priorities[types.First(t => t.defName == "FWT_Feeding")] = 3;
        }

        private static string Package(string id) =>
            string.Equals(id, "gogatio.fwt", StringComparison.OrdinalIgnoreCase)
                ? "disk117.feedingworktypecontinued" : id?.ToLowerInvariant();

        // Reproduce DefDatabase's core-first, mod-order, then patched-def ordering.
        // Only migrate an insertion or move of Feeding. Defer ambiguous layouts to RimWorld.
        internal static List<WorkTypeDef> LegacyOrder(List<WorkTypeDef> types, string[] owners,
            List<string> savedIds, List<string> activeIds)
        {
            const string feeding = "disk117.feedingworktypecontinued";
            var saved = savedIds.Select(Package).ToList();
            var active = activeIds.Select(Package).ToList();
            if (!saved.Contains("ludeon.rimworld") || !active.Contains(feeding) ||
                saved.Distinct().Count() != saved.Count || active.Distinct().Count() != active.Count ||
                saved.Except(active).Any()) return null;
            int Rank(string id, List<string> packages) =>
                id == null ? int.MaxValue : id == "ludeon.rimworld" ? -1 : packages.IndexOf(id);
            var current = new List<(WorkTypeDef type, string owner)>();
            for (int i = 0; i < types.Count; i++)
            {
                string owner = Package(owners[i]);
                if (owner != null && (!active.Contains(owner) || (owner != feeding && !saved.Contains(owner)))) return null;
                if ((types[i].defName == "FWT_Feeding") != (owner == feeding)) return null;
                current.Add((types[i], owner));
            }
            if (current.Count(p => p.owner == feeding) != 1 ||
                !current.SequenceEqual(current.OrderBy(p => Rank(p.owner, active)))) return null;
            var former = current.Where(p => p.owner != feeding || saved.Contains(feeding))
                .OrderBy(p => Rank(p.owner, saved)).ToList();
            if (current.SequenceEqual(former) || !current.Where(p => p.owner != feeding)
                .SequenceEqual(former.Where(p => p.owner != feeding))) return null;
            return former.Select(p => p.type).ToList();
        }

        // Most saves already have exactly the same positional and named priorities.
        // Compare both fields without allocating substrings, then fall back to remapping if needed.
        private static bool AlreadyRestored(List<string> entries, List<WorkTypeDef> types, DefMap<WorkTypeDef, int> priorities)
        {
            if (entries.Count != types.Count) return false;
            for (int i = 0; i < types.Count; i++)
            {
                var entry = entries[i];
                var name = types[i].defName;
                if (entry == null || entry.Length <= name.Length + 1 || entry[name.Length] != '=' ||
                    !entry.StartsWith(name, StringComparison.Ordinal) ||
                    !int.TryParse(entry.AsSpan(name.Length + 1), NumberStyles.None, CultureInfo.InvariantCulture, out int value) ||
                    value != priorities[types[i]]) return false;
            }
            return true;
        }

        internal static void Restore(List<string> entries, List<WorkTypeDef> types, DefMap<WorkTypeDef, int> priorities)
        {
            if (entries.Count == 0 || AlreadyRestored(entries, types, priorities)) return;
            var saved = new Dictionary<string, int>(entries.Count, StringComparer.Ordinal);
            foreach (string item in entries)
            {
                int sep = item?.LastIndexOf('=') ?? -1;
                if (sep <= 0 || !int.TryParse(item.AsSpan(sep + 1), NumberStyles.None,
                    CultureInfo.InvariantCulture, out int value) || !saved.TryAdd(item.Substring(0, sep), value))
                {
                    Log.Warning("[Feeding Work Type] Invalid named priorities. Using the game's saved priorities for this pawn.");
                    return;
                }
            }
            foreach (var type in types)
                priorities[type] = saved.TryGetValue(type.defName, out int value) ? value : (type.alwaysStartActive ? 3 : 0);
        }
    }

    // Only reconsider assignments the game actually cleared during post-load capability checks.
    public sealed class LoadEligibility : GameComponent
    {
        // All pawns in a save share one mod order, including ambiguous layouts that return null.
        private bool orderReady;
        private List<WorkTypeDef> previousOrder;
        internal List<WorkTypeDef> OrderForLoad(List<WorkTypeDef> types, List<string> savedIds)
        {
            if (!orderReady)
            {
                previousOrder = PriorityPersistence.PrepareLegacyOrder(types, savedIds);
                orderReady = true;
            }
            return previousOrder;
        }

        private readonly Dictionary<Pawn, Dictionary<WorkTypeDef, int>> pending = new();
        private static readonly AccessTools.FieldRef<Pawn, List<WorkTypeDef>> Disabled =
            AccessTools.FieldRefAccess<Pawn, List<WorkTypeDef>>("cachedDisabledWorkTypes");
        private static readonly AccessTools.FieldRef<Pawn, List<WorkTypeDef>> Permanent =
            AccessTools.FieldRefAccess<Pawn, List<WorkTypeDef>>("cachedDisabledWorkTypesPermanent");
        private static readonly AccessTools.FieldRef<Pawn, Dictionary<WorkTypeDef, List<string>>> Reasons =
            AccessTools.FieldRefAccess<Pawn, Dictionary<WorkTypeDef, List<string>>>("cachedReasonsForDisabledWorkTypes");
        public LoadEligibility(Game game) { }
        internal void Remember(Pawn pawn, WorkTypeDef type, int priority)
        {
            if (pawn == null) return;
            if (!pending.TryGetValue(pawn, out var work)) pending[pawn] = work = new();
            work[type] = priority;
        }
        internal static void ClearWorkCaches(Pawn pawn)
        {
            Disabled(pawn) = null;
            Permanent(pawn) = null;
            Reasons(pawn) = null;
        }

        public override void LoadedGame()
        {
            previousOrder = null;
            orderReady = false;
            foreach (var row in pending)
            {
                var pawn = row.Key;
                if (pawn.Destroyed || pawn.workSettings == null) continue;
                // Refresh eligibility without a second Notify call, which also erases assignments.
                ClearWorkCaches(pawn);
                foreach (var job in row.Value)
                    if (!pawn.WorkTypeIsDisabled(job.Key) && pawn.workSettings.GetPriority(job.Key) == 0)
                        pawn.workSettings.SetPriority(job.Key, job.Value);
            }
            pending.Clear();
        }
    }
}
