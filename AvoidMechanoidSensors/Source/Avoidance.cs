using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using RimWorld;
using Unity.Collections;
using Verse;
using Verse.AI;

namespace SensorAvoidance
{
    public sealed class SensorMap : MapComponent, IDisposable
    {
        // Vanilla treats an offset of 10000 or more as impassable.
        private const ushort DetourCost = 5000;
        private static readonly ConditionalWeakTable<Map, SensorMap> Maps = new();
        private static readonly Action<PathFinder> CompleteJobs = (Action<PathFinder>)
            AccessTools.Method(typeof(PathFinder), "ForceCompleteScheduledJobs")
                .CreateDelegate(typeof(Action<PathFinder>));

        private bool dirty = true;
        private bool disposed;
        private NativeArray<ushort> costs;
        private Grid overlay;

        public SensorMap(Map map) : base(map)
        {
            // Loading a save can replace the component constructed during map setup.
            For(map)?.Dispose();
            Maps.Add(map, this);
            map.events.BuildingSpawned += BuildingChanged;
            map.events.BuildingDespawned += BuildingChanged;
        }

        // Avoid a linear component search for every wander candidate.
        internal static SensorMap For(Map map) =>
            map != null && Maps.TryGetValue(map, out var sensors) ? sensors : null;

        private void BuildingChanged(Building building)
        {
            if (building.def == ThingDefOf.ActivatorProximity)
                Invalidate();
        }

        internal void Invalidate() => dirty = true;

        internal PathRequest.IPathGridCustomizer Overlay
        {
            get
            {
                Refresh();
                return overlay;
            }
        }

        internal bool Contains(IntVec3 cell) =>
            Overlay != null && cell.InBounds(map) && costs[map.cellIndices.CellToIndex(cell)] != 0;

        private void Refresh()
        {
            if (!dirty || disposed)
                return;

            ReleaseGrid();
            dirty = false;
            var def = ThingDefOf.ActivatorProximity;
            if (def == null)
                return;

            var activators = map.listerThings.ThingsOfDef(def);
            for (int i = 0; i < activators.Count; i++)
            {
                var building = activators[i];
                var sensor = building.TryGetComp<CompSendSignalOnMotion>();
                // Include the arming period so pawns do not linger in the circle.
                if (sensor == null || sensor.Sent || sensor.Props.radius <= 0f)
                    continue;

                if (!costs.IsCreated)
                {
                    costs = new NativeArray<ushort>(map.cellIndices.NumGridCells,
                        Allocator.Persistent, NativeArrayOptions.ClearMemory);
                    overlay = new Grid(this);
                }

                var center = building.Position;
                int count = GenRadial.NumCellsInRadius(sensor.Props.radius);
                for (int j = 0; j < count; j++)
                {
                    var cell = center + GenRadial.RadialPattern[j];
                    if (cell.InBounds(map))
                        costs[map.cellIndices.CellToIndex(cell)] = DetourCost;
                }
            }
        }

        private void ReleaseGrid()
        {
            if (!costs.IsCreated)
                return;

            // Grid jobs read the native buffer asynchronously. Map.Dispose also
            // disposes components before the pathfinder finishes those jobs.
            if (map.pathFinder != null)
                CompleteJobs(map.pathFinder);
            costs.Dispose();
            costs = default;
            overlay = null;
        }

        public void Dispose()
        {
            if (disposed)
                return;
            disposed = true;
            map.events.BuildingSpawned -= BuildingChanged;
            map.events.BuildingDespawned -= BuildingChanged;
            Maps.Remove(map);
            ReleaseGrid();
        }

        // Pathfinder caches computed grids by customizer identity. A new identity
        // invalidates that cache, while queued requests still see the live buffer.
        private sealed class Grid : PathRequest.IPathGridCustomizer
        {
            private readonly SensorMap owner;
            internal Grid(SensorMap owner) => this.owner = owner;

            public NativeArray<ushort> GetOffsetGrid()
            {
                owner.Refresh();
                return owner.costs;
            }
        }
    }

    internal static class Avoidance
    {
        internal static bool Applies(Pawn pawn) =>
            pawn?.RaceProps?.Humanlike == true && (!SensorMod.AllowDrafted || !pawn.Drafted);

        internal static void Apply(PathRequest request, Pawn pawn)
        {
            if (request != null && request.customizer == null && Applies(pawn))
                request.customizer = SensorMap.For(request.map)?.Overlay;
        }

        internal static bool CanWander(IntVec3 cell, Pawn pawn) =>
            !Applies(pawn) || SensorMap.For(pawn.Map)?.Contains(cell) != true;
    }

    [HarmonyPatch(typeof(PathFinder), nameof(PathFinder.CreateRequest),
        new Type[] { typeof(IntVec3), typeof(LocalTargetInfo), typeof(IntVec3?),
            typeof(TraverseParms), typeof(PathFinderCostTuning?), typeof(PathEndMode),
            typeof(Pawn), typeof(PathRequest.IPathGridCustomizer) })]
    internal static class RequestPatch
    {
        internal static void Postfix(PathRequest __result, Pawn pawn) =>
            Avoidance.Apply(__result, pawn);
    }

    [HarmonyPatch(typeof(RCellFinder), "CanWanderToCell")]
    internal static class WanderPatch
    {
        internal static void Postfix(IntVec3 c, Pawn pawn, ref bool __result)
        {
            if (__result)
                __result = Avoidance.CanWander(c, pawn);
        }
    }

    [HarmonyPatch]
    internal static class MotionPatch
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            var type = typeof(CompSendSignalOnMotion);
            yield return AccessTools.Method(type, "Trigger");
            yield return AccessTools.Method(type, "Notify_SignalReceived");
            yield return AccessTools.Method(type, "Expire");
        }

        internal static void Prefix(CompSendSignalOnMotion __instance, out bool __state) =>
            __state = __instance.Sent;

        internal static void Postfix(CompSendSignalOnMotion __instance, bool __state)
        {
            var parent = __instance.parent;
            if (!__state && __instance.Sent && parent != null && parent.def == ThingDefOf.ActivatorProximity)
                SensorMap.For(parent.Map)?.Invalidate();
        }
    }
}
