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
        Log.Message("[Far Zoom Pawn LOD] Active. Detailed pawn rendering will be skipped only when the vanilla far-zoom silhouette is visible.");
    }
}

[HarmonyPatch(typeof(PawnRenderer), nameof(PawnRenderer.DynamicDrawPhaseAt))]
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
    private static bool SkipDetailedRenderAtMaximumZoom(PawnRenderer __instance, DrawPhase phase, Vector3 drawLoc)
    {
        // Initialization is cheap after the first pass and supplies the fallback body graphic used by some animals.
        if (phase == DrawPhase.EnsureInitialized)
        {
            return true;
        }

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

        if (phase == DrawPhase.ParallelPreDraw)
        {
            // ParallelPreDraw runs on worker threads. Use only immutable preference/definition data here;
            // the complete vanilla visibility check is performed later on the main draw thread.
            return !IsFarZoomSilhouetteCandidate(pawn);
        }

        if (phase != DrawPhase.Draw)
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

    private static bool IsFarZoomSilhouetteCandidate(Pawn pawn)
    {
        return Prefs.HighlightStyleMode == HighlightStyleMode.Silhouettes
            && pawn.def.drawHighlight
            && SilhouetteUtility.CanHighlightAny();
    }
}
