using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;
using Verse;

namespace WorldLeader.FarZoomPawnLOD;

[StaticConstructorOnStartup]
public static class FarZoomPawnLodBootstrap
{
    private const string HarmonyId = "worldleader.farzoompawnlod";

    static FarZoomPawnLodBootstrap()
    {
        new Harmony(HarmonyId).PatchAll(Assembly.GetExecutingAssembly());
        MethodBase target = AccessTools.Method(typeof(DynamicDrawManager), nameof(DynamicDrawManager.DrawDynamicThings));
        Patches patchInfo = target == null ? null : Harmony.GetPatchInfo(target);
        bool lodPatchInstalled = false;
        if (patchInfo != null)
        {
            foreach (Patch patch in patchInfo.Transpilers)
            {
                if (patch.owner == HarmonyId)
                {
                    lodPatchInstalled = true;
                    break;
                }
            }
        }

        if (lodPatchInstalled && FarZoomPawnLodPatch.ReplacedDispatchCalls >= 2)
        {
            string cameraPlusStatus = FarZoomPawnLodPatch.CameraPlusIntegrationAvailable
                ? " Camera+ marker integration linked."
                : string.Empty;
            Log.Message($"[Far Zoom Pawn LOD] Active. Dynamic draw dispatcher installed; replaced {FarZoomPawnLodPatch.ReplacedDispatchCalls} call sites.{cameraPlusStatus}");
        }
        else
        {
            Log.Error($"[Far Zoom Pawn LOD] Failed to verify the dynamic draw dispatcher. Replaced call sites: {FarZoomPawnLodPatch.ReplacedDispatchCalls}.");
        }
    }
}

[HarmonyPatch(typeof(DynamicDrawManager), nameof(DynamicDrawManager.DrawDynamicThings))]
public static class FarZoomPawnLodPatch
{
    public readonly struct DisplayStats
    {
        public readonly long SkippedHumanlikes;
        public readonly long SkippedAnimals;
        public readonly long DrawDispatches;
        public readonly long PawnCandidates;
        public readonly long SilhouetteRejected;
        public readonly long CameraPlusMarkerSkips;

        public DisplayStats(
            long skippedHumanlikes,
            long skippedAnimals,
            long drawDispatches,
            long pawnCandidates,
            long silhouetteRejected,
            long cameraPlusMarkerSkips)
        {
            SkippedHumanlikes = skippedHumanlikes;
            SkippedAnimals = skippedAnimals;
            DrawDispatches = drawDispatches;
            PawnCandidates = pawnCandidates;
            SilhouetteRejected = silhouetteRejected;
            CameraPlusMarkerSkips = cameraPlusMarkerSkips;
        }
    }

    private static readonly AccessTools.FieldRef<PawnRenderer, Pawn> PawnRef =
        AccessTools.FieldRefAccess<PawnRenderer, Pawn>("pawn");

    private static readonly AccessTools.FieldRef<PawnRenderer, Graphic> SilhouetteGraphicRef =
        AccessTools.FieldRefAccess<PawnRenderer, Graphic>("silhouetteGraphic");

    private static readonly AccessTools.FieldRef<PawnRenderer, Vector3> SilhouettePosRef =
        AccessTools.FieldRefAccess<PawnRenderer, Vector3>("silhouettePos");

    private static long skippedHumanlikeDraws;
    private static long skippedAnimalDraws;
    private static long dispatcherCalls;
    private static long pawnDrawCandidates;
    private static long silhouetteRejected;
    private static long cameraPlusMarkerSkips;
    private static float nextDisplayStatsRefresh;
    private static DisplayStats displayStats;

    private static readonly Func<Pawn, bool> CameraPlusShouldRenderPawn = ResolveCameraPlusShouldRenderPawn();

    internal static int ReplacedDispatchCalls { get; private set; }

    internal static bool CameraPlusIntegrationAvailable => CameraPlusShouldRenderPawn != null;

    public static DisplayStats GetDisplayStats()
    {
        float now = Time.realtimeSinceStartup;
        if (now < nextDisplayStatsRefresh)
        {
            return displayStats;
        }

        nextDisplayStatsRefresh = now + 1f;
        displayStats = new DisplayStats(
            skippedHumanlikeDraws,
            skippedAnimalDraws,
            dispatcherCalls,
            pawnDrawCandidates,
            silhouetteRejected,
            cameraPlusMarkerSkips);
        return displayStats;
    }

    [HarmonyTranspiler]
    [HarmonyPriority(Priority.First)]
    private static IEnumerable<CodeInstruction> RouteDynamicDrawCalls(IEnumerable<CodeInstruction> instructions)
    {
        MethodInfo original = AccessTools.Method(typeof(Thing), nameof(Thing.DynamicDrawPhase), new[] { typeof(DrawPhase) });
        MethodInfo replacement = AccessTools.Method(typeof(FarZoomPawnLodPatch), nameof(DynamicDrawPhaseWithLod));
        int replaced = 0;

        foreach (CodeInstruction instruction in instructions)
        {
            if (instruction.Calls(original))
            {
                instruction.opcode = OpCodes.Call;
                instruction.operand = replacement;
                replaced++;
            }

            yield return instruction;
        }

        ReplacedDispatchCalls = replaced;
    }

    public static void DynamicDrawPhaseWithLod(Thing thing, DrawPhase phase)
    {
        // EnsureInitialized and ParallelPreDraw may run on worker threads. Count only
        // the main-thread Draw phase so diagnostics need no atomic operations.
        if (phase != DrawPhase.Draw)
        {
            thing.DynamicDrawPhase(phase);
            return;
        }

        dispatcherCalls++;
        if (thing is Pawn pawn)
        {
            pawnDrawCandidates++;
            if (TryDrawFarZoomSilhouetteOnly(pawn, pawn.DrawPos))
            {
                return;
            }
        }

        thing.DynamicDrawPhase(phase);
    }

    private static bool TryDrawFarZoomSilhouetteOnly(Pawn pawn, Vector3 drawLoc)
    {
        FarZoomPawnLodSettings settings = FarZoomPawnLodMod.Settings;
        if (settings == null || !settings.enabled)
        {
            return false;
        }

        if (pawn == null || !pawn.Spawned || pawn.Dead)
        {
            return false;
        }

        bool humanlike = pawn.RaceProps.Humanlike;
        if ((humanlike && !settings.optimizeHumanlikes) || (!humanlike && !settings.optimizeAnimals))
        {
            return false;
        }

        if (settings.keepSelectedDetailed && Find.Selector.IsSelected(pawn))
        {
            return false;
        }

        // Camera+ replaces distant pawns with its own marker and deliberately forces
        // SilhouetteUtility.ShouldDrawSilhouette to false while that marker is active.
        // Reuse Camera+'s own decision so we can stop the higher-level pawn draw path
        // without interfering with the marker rendered by its DrawDynamicThings postfix.
        if (CameraPlusOwnsPawnDisplay(pawn))
        {
            CountSkippedDraw(humanlike);
            cameraPlusMarkerSkips++;
            return true;
        }

        // This is the same vanilla eligibility check used by DynamicDrawManager for the white far-zoom silhouette.
        // It also excludes screenshot mode, hidden pawns, fogged enemies and non-silhouette highlight styles.
        if (!SilhouetteUtility.ShouldDrawSilhouette(pawn))
        {
            silhouetteRejected++;
            return false;
        }

        PawnRenderer renderer = pawn.Drawer?.renderer;
        if (renderer == null)
        {
            return false;
        }

        Graphic silhouetteGraphic;
        if (humanlike)
        {
            silhouetteGraphic = pawn.ageTracker.CurLifeStage.silhouetteGraphicData.Graphic;
        }
        else
        {
            GraphicData graphicData = pawn.ageTracker.CurKindLifeStage.silhouetteGraphicData;
            if (graphicData != null)
            {
                silhouetteGraphic = graphicData.Graphic;
            }
            else
            {
                renderer.EnsureGraphicsInitialized();
                silhouetteGraphic = renderer.BodyGraphic;
            }
        }

        if (silhouetteGraphic == null)
        {
            return false;
        }

        SilhouetteGraphicRef(renderer) = silhouetteGraphic;
        SilhouettePosRef(renderer) = drawLoc;

        CountSkippedDraw(humanlike);

        return true;
    }

    private static void CountSkippedDraw(bool humanlike)
    {
        if (humanlike)
        {
            skippedHumanlikeDraws++;
        }
        else
        {
            skippedAnimalDraws++;
        }
    }

    private static Func<Pawn, bool> ResolveCameraPlusShouldRenderPawn()
    {
        Type dotTools = AccessTools.TypeByName("CameraPlus.DotTools");
        MethodInfo method = dotTools == null
            ? null
            : AccessTools.Method(dotTools, "ShouldRenderPawn", new[] { typeof(Pawn) });
        if (method == null)
        {
            return null;
        }

        try
        {
            return (Func<Pawn, bool>)Delegate.CreateDelegate(typeof(Func<Pawn, bool>), method);
        }
        catch (Exception exception)
        {
            Log.Warning($"[Far Zoom Pawn LOD] Camera+ was detected, but its marker decision could not be linked: {exception.Message}");
            return null;
        }
    }

    private static bool CameraPlusOwnsPawnDisplay(Pawn pawn)
    {
        if (CameraPlusShouldRenderPawn == null)
        {
            return false;
        }

        try
        {
            return !CameraPlusShouldRenderPawn(pawn);
        }
        catch (Exception exception)
        {
            Log.WarningOnce(
                $"[Far Zoom Pawn LOD] Camera+ marker decision failed; falling back to vanilla rendering: {exception.Message}",
                197421631);
            return false;
        }
    }
}
