using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using Verse;

namespace WorldLeader.FarZoomPawnLOD;

[HarmonyPatch]
internal static class SunShadowLayerVisibilityPatch
{
    private static MethodBase TargetMethod()
    {
        Type layerType = AccessTools.TypeByName("Verse.SectionLayer_SunShadows");
        return layerType == null ? null : AccessTools.PropertyGetter(layerType, "Visible");
    }

    [HarmonyPrefix]
    private static bool HideRealtimeSunShadowLayer(ref bool __result)
    {
        if (FarZoomPawnLodMod.Settings?.disableRealtimeSunShadows != true)
        {
            return true;
        }

        __result = false;
        return false;
    }
}

[HarmonyPatch(typeof(Graphic_Shadow), nameof(Graphic_Shadow.DrawWorker))]
internal static class DynamicSunShadowDrawPatch
{
    [HarmonyPrefix]
    private static bool SkipDynamicSunShadowDraw()
    {
        return FarZoomPawnLodMod.Settings?.disableRealtimeSunShadows != true;
    }
}
