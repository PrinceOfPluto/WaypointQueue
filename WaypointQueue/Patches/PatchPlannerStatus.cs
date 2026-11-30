using HarmonyLib;
using Model;
using Model.AI;
using System;
using System.Linq;
using Game;
using WaypointQueue.Services;

namespace WaypointQueue.Patches
{
    /**
     * Replaces the game's generic "At waypoint" planner status with a short description of what
     * WPQ is doing (e.g. "Fueling coal", "Wait for unspot"), so "At waypoint" keeps meaning
     * "this engine needs new orders". The status is a synced KeyValue, so clients see it too.
     */
    [HarmonyPatch(typeof(AutoEngineerPlanner))]
    internal class PatchPlannerStatus
    {
        private const string GameAtWaypointStatus = "At waypoint";

        [HarmonyPostfix]
        [HarmonyPatch("SetPlannerStatus")]
        private static void SetPlannerStatusPostfix(BaseLocomotive ____locomotive, ref AutoEngineerPersistence ____persistence)
        {
            try
            {
                if (____persistence.PlannerStatus != GameAtWaypointStatus)
                    return;

                if (!WaypointQueueController.Shared.TryGetActiveWaypointFor(____locomotive, out ManagedWaypoint wp))
                    return;

                string status = GetShortStatus(wp);
                if (status != null)
                {
                    ____persistence.PlannerStatus = status;
                }
            }
            catch (Exception ex)
            {
                ModLocator.Loader.LogError($"SetPlannerStatusPostfix failed: {ex}");
            }
        }

        /**
         * Kept to ~16 chars: the roster truncates anything longer.
     * Derived from WPQ's phase flags rather than StatusLabel so it can't go stale.
         * Returns null when WPQ isn't in a known busy phase, leaving "At waypoint" alone.
         */
        internal static string GetShortStatus(ManagedWaypoint wp)
        {
            if (wp.Errors.Any())
                return "Paused on error";

            if (wp.CurrentlyRefueling)
                return $"Fueling {RefuelService.GetLabelForLoadId(wp.RefuelLoadId).Split(' ')[0].ToLowerInvariant()}";

            if (wp.CurrentlyWaiting)
            {
                if (wp.WaitMode == ManagedWaypoint.WaitType.CarsNotSpotted)
                    return "Wait for unspot";

                if (wp.WaitUntilGameTotalSeconds > 0)
                    return $"Wait until {new GameDateTime(wp.WaitUntilGameTotalSeconds).TimeString()}";

                return "Waiting";
            }

            if (wp.CurrentlyWaitingBeforeCutting)
                return "Preparing to cut";

            return null;
        }
    }
}
