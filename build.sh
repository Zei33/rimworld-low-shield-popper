#!/bin/bash
set -e

export FrameworkPathOverride=/opt/homebrew/opt/mono/lib/mono/4.7.2-api

if [ -z "${RimWorldDir}" ]; then
  echo "RimWorldDir is not set. Export it to your RimWorld install before building." >&2
  exit 1
fi

# Local mods sit beside the game's own Data folder, because GenFilePaths.GetOrCreateModsFolder
# takes the parent of the data path. 1.6 and 1.7.4985 kept Data directly in RimWorldDir;
# 1.7.5037 moved it into RimWorld.app, and with it the folder the game reads mods from.
# RimWorldModsDir overrides the lookup.
if [ -n "${RimWorldModsDir}" ]; then
  MODS_DIR="${RimWorldModsDir}"
elif [ -d "${RimWorldDir}/Data" ]; then
  MODS_DIR="${RimWorldDir}/Mods"
elif [ -d "${RimWorldDir}/RimWorld.app/Data" ]; then
  MODS_DIR="${RimWorldDir}/RimWorld.app/Mods"
else
  echo "No Data folder in ${RimWorldDir} or its RimWorld.app, so the mods folder is unknown." >&2
  echo "Set RimWorldModsDir to the folder the game reads local mods from." >&2
  exit 1
fi

rm -Rf release
dotnet build rimworld-low-shield-popper.sln -c Release
mkdir -p release

cp -r About release/About
cp -r 1.6 release

# Ship only our own assembly. Anything else in here is a build artefact or a
# game assembly that RimWorld already has loaded, and shipping it breaks mods.
find release/1.6/Assemblies/net472 -type f ! -name 'LowShieldPopper.dll' -delete
rm -f release/1.6/Libraries/0Harmony.dll

mkdir -p "${MODS_DIR}"
rm -Rf "${MODS_DIR}/LowShieldPopper"
cp -r release "${MODS_DIR}/LowShieldPopper"
rm -Rf release
