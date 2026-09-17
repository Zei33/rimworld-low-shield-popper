# Low Shield Popper

A RimWorld 1.6 mod that adds a stationary popper, in the spirit of the firefoam
popper, which deploys a single-use low shield. It watches for incoming doomsday
and triple rocket launcher projectiles and raises the shield before they land.

Unreleased. Not published to the Steam Workshop.

Requires Royalty, for the low shield.

## Layout

| Path | Contents |
| --- | --- |
| `1.6/Core/` | `Building_LowShieldPopper`, the tracker, and the Harmony bootstrap |
| `1.6/Jobs/` | Work giver and job driver for manually triggering a popper |
| `1.6/Designators/` | `PlaceWorker_ShowShieldRadius` |
| `1.6/Patches/` | Combat Extended projectile intersection patch |
| `1.6/Defs/` | Building, recipe, job, work giver and work type defs |
| `1.6/Languages/` | Keyed strings in nine languages |

`About/LoadFolders.xml` declares a `1.6-CE` folder for Combat Extended
compatibility, but it has no effect. RimWorld reads `LoadFolders.xml` from the
mod root, not from `About/` (`Verse.ModMetaData.Init` resolves it against
`RootDir.FullName`), so the file is never opened. The `1.6-CE` folder does not
exist either, and `1.6/Patches/CE_IntersectionPoint_Patch.cs` therefore loads
whether or not Combat Extended is present. That is harmless: the patch resolves
its target with `AccessTools.Method`, returns early when the lookup comes back
null, and wraps the whole thing in a try/catch. Without CE it does nothing.

## Building

Requires the `RimWorldDir` environment variable pointing at the RimWorld install,
the .NET SDK, and Mono for the 4.7.2 reference assemblies.

```sh
./build.sh
```

That builds Release and installs the mod into `$RimWorldDir/Mods/LowShieldPopper`.
Build output under `1.6/Assemblies/net472/` is not tracked in git.

## Licence

GPL-3.0. See [LICENSE](LICENSE).
