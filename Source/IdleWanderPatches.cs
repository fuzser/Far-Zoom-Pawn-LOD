using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace WorldLeader.FarZoomPawnLOD;

[HarmonyPatch(typeof(JobGiver_Wander), "TryGiveJob")]
internal static class IdleWanderPatches
{
    private const int StationaryWaitTicks = 600;

    private static readonly AccessTools.FieldRef<ThinkNode_JobGiver, string> ReportStringOverrideRef =
        AccessTools.FieldRefAccess<ThinkNode_JobGiver, string>("reportStringOverride");

    private static long pennedAnimalWaits;
    private static long idleMechWaits;

    internal static long PennedAnimalWaits => pennedAnimalWaits;
    internal static long IdleMechWaits => idleMechWaits;

    [HarmonyPrefix]
    private static bool ReplaceIdleWanderWithWait(JobGiver_Wander __instance, Pawn pawn, ref Job __result)
    {
        FarZoomPawnLodSettings settings = FarZoomPawnLodMod.Settings;
        if (settings == null || pawn == null || !pawn.Spawned || pawn.Dead)
        {
            return true;
        }

        if (settings.preventPennedAnimalWandering && ShouldKeepPennedAnimalStill(__instance, pawn))
        {
            __result = MakeStationaryWaitJob();
            pennedAnimalWaits++;
            return false;
        }

        if (settings.preventIdleMechWandering && ShouldKeepIdleMechStill(__instance, pawn))
        {
            __result = MakeStationaryWaitJob();
            idleMechWaits++;
            return false;
        }

        return true;
    }

    private static bool ShouldKeepPennedAnimalStill(JobGiver_Wander giver, Pawn pawn)
    {
        if (pawn.Faction != Faction.OfPlayer || !pawn.RaceProps.Animal || pawn.mindState?.duty != null)
        {
            return false;
        }

        // Preserve the special bad-weather job that moves penned animals under a roof.
        if (giver is JobGiver_WanderInRoofedCellsInPen)
        {
            return false;
        }

        if (giver is not JobGiver_WanderInPen && giver is not JobGiver_WanderAnywhere)
        {
            return false;
        }

        return AnimalPenUtility.GetCurrentPenOf(pawn, allowUnenclosedPens: false) != null;
    }

    private static bool ShouldKeepIdleMechStill(JobGiver_Wander giver, Pawn pawn)
    {
        if (!pawn.IsColonyMechPlayerControlled || pawn.mindState?.duty != null)
        {
            return false;
        }

        // The same class is also used for combat-mech patrols. Patrol instances carry
        // a report override ("Patrolling"), while the final idle node does not.
        return giver is JobGiver_WanderColony && ReportStringOverrideRef(giver).NullOrEmpty();
    }

    private static Job MakeStationaryWaitJob()
    {
        Job job = JobMaker.MakeJob(JobDefOf.Wait_Wander);
        job.expiryInterval = StationaryWaitTicks;
        job.checkOverrideOnExpire = true;
        return job;
    }
}
