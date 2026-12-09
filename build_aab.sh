#!/usr/bin/env bash
# Builds Builds/Android/ArmyGrowth.aab for Google Play.
# Sign with your upload key by exporting AG_KEYSTORE, AG_KEYSTORE_PASS, AG_KEY_ALIAS, AG_KEY_PASS
# first (see Docs/RELEASE.md). Without them the bundle is debug-signed and Play will reject it.
set -euo pipefail

PROJECT="$(cd "$(dirname "$0")" && pwd)"
UNITY="${UNITY_PATH:-$(ls -d /Applications/Unity/Hub/Editor/6000*/Unity.app/Contents/MacOS/Unity 2>/dev/null | sort | tail -n 1 || true)}"
[ -x "$UNITY" ] || { echo "Unity 6 editor not found (set UNITY_PATH)." >&2; exit 1; }

mkdir -p "$PROJECT/Builds"
LOG="$PROJECT/Builds/build-aab.log"
echo "Building AAB... (log: $LOG)"
"$UNITY" -batchmode -nographics -projectPath "$PROJECT" -buildTarget Android \
  -executeMethod ArmyGrowth.EditorTools.ProjectSetup.BuildAabCommandLine -logFile "$LOG"
echo "AAB: $PROJECT/Builds/Android/ArmyGrowth.aab"
