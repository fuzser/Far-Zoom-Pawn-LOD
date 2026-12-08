# Far Zoom Pawn LOD

Far Zoom Pawn LOD is a focused rendering optimization for RimWorld 1.7 Waylith.

At maximum camera zoom, vanilla still runs the normal visible-pawn render path before drawing its white silhouette highlight. This Harmony add-on transpiles `DynamicDrawManager.DrawDynamicThings` so its draw calls route through an LOD dispatcher. The dispatcher skips detailed pawn drawing only when `SilhouetteUtility.ShouldDrawSilhouette` confirms that the vanilla silhouette will be shown. Replaced call sites are verified at startup and runtime diagnostics are shown in Mod Settings.

## Safety and scope

- Normal and medium camera zoom are unchanged.
- Humanlikes and animals can be toggled independently.
- Selected pawns stay detailed by default.
- Screenshot mode and non-silhouette highlight styles retain vanilla rendering.
- An optional, default-off setting disables angle-dependent map and dynamic sun shadows.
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
