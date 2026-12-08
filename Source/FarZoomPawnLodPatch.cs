using System.Collections.Generic;
using System.Threading;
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
            Log.Message($"[Far Zoom Pawn LOD] Active. Dynamic draw dispatcher installed; replaced {FarZoomPawnLodPatch.ReplacedDispatchCalls} call sites.");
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

    internal static int ReplacedDispatchCalls { get; private set; }

    public static long SkippedHumanlikeDraws => Interlocked.Read(ref skippedHumanlikeDraws);
    public static long SkippedAnimalDraws => Interlocked.Read(ref skippedAnimalDraws);
    public static long DispatcherCalls => Interlocked.Read(ref dispatcherCalls);
    public static long PawnDrawCandidates => Interlocked.Read(ref pawnDrawCandidates);
    public static long SilhouetteRejected => Interlocked.Read(ref silhouetteRejected);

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
        Interlocked.Increment(ref dispatcherCalls);

        if (phase == DrawPhase.Draw && thing is Pawn pawn)
        {
            Interlocked.Increment(ref pawnDrawCandidates);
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

        // This is the same vanilla eligibility check used by DynamicDrawManager for the white far-zoom silhouette.
        // It also excludes screenshot mode, hidden pawns, fogged enemies and non-silhouette highlight styles.
        if (!SilhouetteUtility.ShouldDrawSilhouette(pawn))
        {
            Interlocked.Increment(ref silhouetteRejected);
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

        if (humanlike)
        {
            Interlocked.Increment(ref skippedHumanlikeDraws);
        }
        else
        {
            Interlocked.Increment(ref skippedAnimalDraws);
        }

        return true;
    }
}
