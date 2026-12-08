# Far Zoom Pawn LOD

Far Zoom Pawn LOD is a focused rendering optimization for RimWorld 1.7 Waylith.

At maximum camera zoom, vanilla still runs the normal visible-pawn render path before drawing its white silhouette highlight. This Harmony add-on transpiles `DynamicDrawManager.DrawDynamicThings` so its draw calls route through an LOD dispatcher. The dispatcher skips detailed pawn drawing when the vanilla silhouette is active. When Camera+ owns distant pawn display, it reuses Camera+'s own marker decision to skip the remaining higher-level pawn draw phase while preserving the marker. Replaced call sites are verified at startup and runtime diagnostics are shown in Mod Settings.

## Safety and scope

- Normal and medium camera zoom are unchanged.
- Humanlikes and animals can be toggled independently.
- Selected pawns stay detailed by default.
- Screenshot mode and non-silhouette highlight styles retain vanilla rendering.
- Camera+ markers are detected without a hard dependency; Camera+ remains optional.
- An optional, default-off setting disables angle-dependent map and dynamic sun shadows.
- Optional, default-off settings replace ordinary idle wandering with stationary waits for colony animals inside enclosed pens and for controlled colony mechs.
- Penned animals may still seek roof during dangerous weather. Needs, work, charging, escort, combat and combat-mech patrols are not suppressed.
- Render diagnostics use main-thread counters without atomics and refresh their displayed snapshot at most once per second.
- AI, pathfinding, simulation ticks and save data are untouched.
- Safe to add or remove from an existing save.

## Requirements

- RimWorld 1.7
- Harmony

## Build

```powershell
dotnet build .\FarZoomPawnLOD.csproj -c Release
```

The release assembly is written to `1.7/Assemblies`.

`LoadFolders.xml` loads both the runtime root (metadata-independent languages) and the `1.7` assembly folder.

## License

MIT
