#!/usr/bin/env bash
# Builds Builds/Android/ArmyGrowth.apk headlessly.
# Requires Unity 6 (6000.x) with Android Build Support, installed via Unity Hub.
# Override the editor path with: UNITY_PATH=/path/to/Unity ./build_apk.sh
set -euo pipefail

PROJECT="$(cd "$(dirname "$0")" && pwd)"
UNITY="${UNITY_PATH:-}"
if [ -z "$UNITY" ]; then
  UNITY="$(ls -d /Applications/Unity/Hub/Editor/6000*/Unity.app/Contents/MacOS/Unity 2>/dev/null | sort | tail -n 1 || true)"
fi
if [ -z "$UNITY" ] || [ ! -x "$UNITY" ]; then
  echo "Unity 6 editor not found. Install it with Android Build Support from Unity Hub, or set UNITY_PATH." >&2
  exit 1
fi

mkdir -p "$PROJECT/Builds"
LOG="$PROJECT/Builds/build.log"
echo "Using $UNITY"
echo "Building... (log: $LOG)"
"$UNITY" -batchmode -nographics -projectPath "$PROJECT" -buildTarget Android \
  -executeMethod ArmyGrowth.EditorTools.ProjectSetup.BuildApkCommandLine -logFile "$LOG"
echo "APK: $PROJECT/Builds/Android/ArmyGrowth.apk"
