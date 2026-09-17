# LowShieldPopper

A buildable single-use popper, in the spirit of the firefoam popper, that spawns Royalty's
`BroadshieldProjector` on its own cell and destroys itself. A map component watches hostile projectiles
and pops it automatically when a big explosive is predicted to land inside the shield. Unreleased, 934
lines, recovered from `$RimWorldDir/Mods/LowShieldPopper` and committed for the first time on 2026-09-17.
Never reviewed or play-tested since recovery. Hard dependency on Royalty (`About/About.xml`).

Two Harmony ids, `com.zei33.lowshieldpopper` and `lowshieldpopper.ce.intersection.epsilonfix`
(see below), namespace `LowShieldPopper`.

## Types and patches

| File | Type | Role |
| --- | --- | --- |
| `1.6/Core/Building_LowShieldPopper.cs` | `Building` | `TryTrigger` spawns the projector, calls `CompProjectileInterceptor.Activate()`, then self-destructs |
| `1.6/Core/LowShieldPopperTracker.cs` | `MapComponent` | Threat scan, impact prediction, trajectory test, auto trigger |
| `1.6/Core/Harmony/Bootstrap.cs` | `[StaticConstructorOnStartup]` | Empty placeholder, patches nothing |
| `1.6/Patches/CE_IntersectionPoint_Patch.cs` | manual Harmony prefix | Reimplements `CombatExtended.CE_Utility.IntersectionPoint` with a 1e-4 determinant clamp |
| `1.6/Jobs/WorkGiver_TriggerLowShieldPopper.cs` | `WorkGiver_Scanner` | Offers every untriggered popper as work |
| `1.6/Jobs/JobDriver_TriggerPopper.cs` | `JobDriver` | Walk to it, trigger it |
| `1.6/Designators/PlaceWorker_ShowShieldRadius.cs` | `PlaceWorker` | Draws the projector's radius ring while placing |

Defs: building `LSP_LowShieldPopper` (Security category, costs steel, plasteel, a component and one
`Apparel_PackBroadshield`), job `LSP_TriggerLowShieldPopper`, work giver on `BasicWorker` with
`emergency=true`. `LowShieldPopper_Recipes.xml` and `LowShieldPopper_WorkTypes.xml` are comments only.

Royalty's `BroadshieldProjector` supplies the numbers: radius 4.9, `interceptGroundProjectiles=true`.

## About/LoadFolders.xml is never read

`Verse.ModMetaData.Init` loads `About.xml` from `<mod root>/About`, but it loads `LoadFolders.xml` from
the mod root itself:

```
loadFolders = DirectXmlLoader.ItemFromXmlFile<ModLoadFolders>(
    GenFile.ResolveCaseInsensitiveFilePath(RootDir.FullName, "LoadFolders.xml"), resolveCrossRefs: false);
```

This mod's copy sits in `About/`, so nothing ever opens it. It is not parsed, `ModMetaData.loadFolders`
stays null, no version key is registered, and `ModLoadFolders.GetIssueList` is never reached, so it
produces no mod-issue warnings either. Checked against 1.6.4871 with `ilspycmd -t Verse.ModMetaData`.

So the file is inert, and both gates it declares do nothing:

- the Royalty gate on `1.6`. With `loadFolders` null, `ModContentPack.InitLoadFolders` falls through to
  its default, which loads `<root>/1.6` because that folder matches the current version. `1.6` loads
  unconditionally whether or not Royalty is active. The hard dependency in `About.xml` is what actually
  keeps Royalty present.
- the Combat Extended gate on `1.6-CE`. There is no `1.6-CE` folder in the repo, and nothing looks for
  one.

The consequence is that `1.6/Patches/CE_IntersectionPoint_Patch.cs` is compiled into the mod assembly
and its `[StaticConstructorOnStartup]` runs for every player, CE or not. Without CE that is currently
harmless, but only because the patch checks for itself rather than because the load gate stopped it. It
resolves its target by name, `AccessTools.TypeByName("CombatExtended.CE_Utility")`, and returns when
that is null (`:24-28`), then returns again if the eight-argument `IntersectionPoint` overload is not
found (`:30-41`). It names no CE type in any signature, so the class loads fine with CE absent. The
whole constructor body also sits inside a bare `catch {}`, which would swallow a real CE-side signature
change just as quietly as it swallows CE being missing.

Record this as a defect: a file that reads like a compatibility gate and is not wired to anything.
Either delete it, or move it to the mod root and restructure it. Moving it alone is not enough, because
the `<li>` elements sit directly under `<loadFolders>` with no `<v1.6>` wrapper, and
`ModLoadFolders.LoadDataFromXmlCustom` reads each child of the root as a version group. At the root as
written it would register one version named `li` with an empty folder list, which is what
`ModLoadFolderListEmpty` and `ModLoadFolderMalformedVersion` report.

## Other things worth knowing

- There are two Harmony instances, not one. `1.6/ModEntry.cs:24` creates `com.zei33.lowshieldpopper` and
  calls `PatchAll()`; `1.6/Patches/CE_IntersectionPoint_Patch.cs:43` creates a second instance,
  `lowshieldpopper.ce.intersection.epsilonfix`, for the CE prefix alone. Both ids appear in conflict
  logs and in `GetPatchedMethods()`, and the second breaks the house `com.zei33.<modname>` convention,
  so a log search for `com.zei33` will not turn it up.
- The work giver has no designation or gate. `HasJobOnThing` accepts any spawned, untriggered popper that
  the pawn can reserve and reach, on `BasicWorker` with `emergency=true`. Reading it, a colonist should
  walk over and pop a newly built popper unprompted. Untested, but check this first.
- Translation keys live in `1.6/Languages/English/Keyed/ModTemplate_Keys.xml` (the scaffold filename) and
  the other eight languages are empty, so every non-English player sees raw `LSP_*` keys.
- `LowShieldPopperTracker` returns early unless `map.IsPlayerHome`, so poppers never fire on caravan,
  quest or camp maps. It scans every 10 ticks and rebuilds a static def cache every 6000 ticks; the
  comment calls that one in-game minute, it is about 2.4 in-game hours.
- Threat selection is a heuristic score normalised against the triple rocket (radius 3.9, damage 50), not
  a def list, so modded projectiles qualify or not by their numbers.
- Impact prediction reflects into `Verse.Projectile.destination` (protected, still present in 1.6.4871)
  when `intendedTarget` is invalid, and reads CE projectiles' `Destination` field by name.
- `Building_LowShieldPopper.ProjectorDef` hits `DefDatabase` on every access, including from
  `ShieldRadius` inside the per-scan loop.

## Build

```sh
export FrameworkPathOverride=/opt/homebrew/opt/mono/lib/mono/4.7.2-api
dotnet build rimworld-low-shield-popper.sln -c Release
```

`./build.sh` builds Release then deletes and replaces `$RimWorldDir/Mods/LowShieldPopper`, where the
recovered copy still lives. Destructive to that folder. There is also a stale `LowShieldPopper.zip`
sitting next to it in `$RimWorldDir/Mods`.
