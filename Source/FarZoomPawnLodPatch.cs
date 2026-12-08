using System.Threading;
using System.Reflection;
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
        MethodBase target = AccessTools.Method(typeof(PawnRenderer), nameof(PawnRenderer.RenderPawnAt));
        Patches patchInfo = target == null ? null : Harmony.GetPatchInfo(target);
        bool lodPatchInstalled = false;
        if (patchInfo != null)
        {
            foreach (Patch patch in patchInfo.Prefixes)
            {
                if (patch.owner == HarmonyId)
                {
                    lodPatchInstalled = true;
                    break;
                }
            }
        }

        if (lodPatchInstalled)
        {
            Log.Message("[Far Zoom Pawn LOD] Active. PawnRenderer.RenderPawnAt LOD prefix verified.");
        }
        else
        {
            Log.Error("[Far Zoom Pawn LOD] Failed to verify the PawnRenderer.RenderPawnAt LOD prefix.");
        }
    }
}

[HarmonyPatch(typeof(PawnRenderer), nameof(PawnRenderer.RenderPawnAt))]
public static class FarZoomPawnLodPatch
{
    private static readonly AccessTools.FieldRef<PawnRenderer, Pawn> PawnRef =
        AccessTools.FieldRefAccess<PawnRenderer, Pawn>("pawn");

    private static readonly AccessTools.FieldRef<PawnRenderer, Graphic> SilhouetteGraphicRef =
        AccessTools.FieldRefAccess<PawnRenderer, Graphic>("silhouetteGraphic");

    private static readonly AccessTools.FieldRef<PawnRenderer, Vector3> SilhouettePosRef =
        AccessTools.FieldRefAccess<PawnRenderer, Vector3>("silhouettePos");

    private static long skippedHumanlikeDraws;
    private static long skippedAnimalDraws;

    public static long SkippedHumanlikeDraws => Interlocked.Read(ref skippedHumanlikeDraws);
    public static long SkippedAnimalDraws => Interlocked.Read(ref skippedAnimalDraws);

    [HarmonyPrefix]
    [HarmonyPriority(Priority.First)]
    private static bool SkipDetailedRenderAtMaximumZoom(PawnRenderer __instance, Vector3 drawLoc)
    {
        FarZoomPawnLodSettings settings = FarZoomPawnLodMod.Settings;
        if (settings == null || !settings.enabled)
        {
            return true;
        }

        Pawn pawn = PawnRef(__instance);
        if (pawn == null || !pawn.Spawned || pawn.Dead)
        {
            return true;
        }

        bool humanlike = pawn.RaceProps.Humanlike;
        if ((humanlike && !settings.optimizeHumanlikes) || (!humanlike && !settings.optimizeAnimals))
        {
            return true;
        }

        if (settings.keepSelectedDetailed && Find.Selector.IsSelected(pawn))
        {
            return true;
        }

        // RenderPawnAt normally receives fresh pre-render results from the parallel draw pass.
        // Keep the vanilla path in the developer-only single-threaded drawing mode, where that pass is absent.
        if (DebugViewSettings.singleThreadedDrawing)
        {
            return true;
        }

        // This is the same vanilla eligibility check used by DynamicDrawManager for the white far-zoom silhouette.
        // It also excludes screenshot mode, hidden pawns, fogged enemies and non-silhouette highlight styles.
        if (!SilhouetteUtility.ShouldDrawSilhouette(pawn))
        {
            return true;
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
                __instance.EnsureGraphicsInitialized();
                silhouetteGraphic = __instance.BodyGraphic;
            }
        }

        if (silhouetteGraphic == null)
        {
            return true;
        }

        SilhouetteGraphicRef(__instance) = silhouetteGraphic;
        SilhouettePosRef(__instance) = drawLoc;

        if (humanlike)
        {
            Interlocked.Increment(ref skippedHumanlikeDraws);
        }
        else
        {
            Interlocked.Increment(ref skippedAnimalDraws);
        }

        return false;
    }
}
