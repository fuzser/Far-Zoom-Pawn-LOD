using UnityEngine;
using Verse;

namespace WorldLeader.FarZoomPawnLOD;

public sealed class FarZoomPawnLodSettings : ModSettings
{
    public bool enabled = true;
    public bool optimizeHumanlikes = true;
    public bool optimizeAnimals = true;
    public bool keepSelectedDetailed = true;
    public bool disableRealtimeSunShadows;
    public bool preventPennedAnimalWandering;
    public bool preventIdleMechWandering;

    public override void ExposeData()
    {
        Scribe_Values.Look(ref enabled, "enabled", true);
        Scribe_Values.Look(ref optimizeHumanlikes, "optimizeHumanlikes", true);
        Scribe_Values.Look(ref optimizeAnimals, "optimizeAnimals", true);
        Scribe_Values.Look(ref keepSelectedDetailed, "keepSelectedDetailed", true);
        Scribe_Values.Look(ref disableRealtimeSunShadows, "disableRealtimeSunShadows", false);
        Scribe_Values.Look(ref preventPennedAnimalWandering, "preventPennedAnimalWandering", false);
        Scribe_Values.Look(ref preventIdleMechWandering, "preventIdleMechWandering", false);
    }
}

public sealed class FarZoomPawnLodMod : Mod
{
    internal static FarZoomPawnLodSettings Settings;

    public FarZoomPawnLodMod(ModContentPack content) : base(content)
    {
        Settings = GetSettings<FarZoomPawnLodSettings>();
    }

    public override string SettingsCategory()
    {
        return "FZPL_SettingsCategory".Translate();
    }

    public override void DoSettingsWindowContents(Rect inRect)
    {
        Listing_Standard listing = new Listing_Standard();
        listing.Begin(inRect);
        listing.Label("FZPL_Description".Translate());
        listing.GapLine();
        listing.CheckboxLabeled("FZPL_Enabled".Translate(), ref Settings.enabled, "FZPL_EnabledTooltip".Translate());
        listing.CheckboxLabeled("FZPL_OptimizeHumanlikes".Translate(), ref Settings.optimizeHumanlikes);
        listing.CheckboxLabeled("FZPL_OptimizeAnimals".Translate(), ref Settings.optimizeAnimals);
        listing.CheckboxLabeled("FZPL_KeepSelectedDetailed".Translate(), ref Settings.keepSelectedDetailed,
            "FZPL_KeepSelectedDetailedTooltip".Translate());
        listing.GapLine();
        listing.Label("FZPL_ShadowSection".Translate());
        listing.CheckboxLabeled("FZPL_DisableRealtimeSunShadows".Translate(), ref Settings.disableRealtimeSunShadows,
            "FZPL_DisableRealtimeSunShadowsTooltip".Translate());
        listing.GapLine();
        listing.Label("FZPL_IdleMovementSection".Translate());
        listing.CheckboxLabeled("FZPL_PreventPennedAnimalWandering".Translate(), ref Settings.preventPennedAnimalWandering,
            "FZPL_PreventPennedAnimalWanderingTooltip".Translate());
        listing.CheckboxLabeled("FZPL_PreventIdleMechWandering".Translate(), ref Settings.preventIdleMechWandering,
            "FZPL_PreventIdleMechWanderingTooltip".Translate());
        listing.GapLine();
        FarZoomPawnLodPatch.DisplayStats stats = FarZoomPawnLodPatch.GetDisplayStats();
        listing.Label("FZPL_SessionStats".Translate(
            stats.SkippedHumanlikes,
            stats.SkippedAnimals));
        listing.Label("FZPL_DiagnosticStats".Translate(
            stats.DrawDispatches,
            stats.PawnCandidates,
            stats.SilhouetteRejected,
            stats.CameraPlusMarkerSkips));
        listing.Label("FZPL_IdleMovementStats".Translate(
            IdleWanderPatches.PennedAnimalWaits,
            IdleWanderPatches.IdleMechWaits));
        listing.End();
    }
}
