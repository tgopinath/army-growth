#!/usr/bin/env bash
# Runs the EditMode test suite headlessly. Results: Builds/test-results.xml
set -euo pipefail
PROJECT="$(cd "$(dirname "$0")" && pwd)"
UNITY="${UNITY_PATH:-$(ls -d /Applications/Unity/Hub/Editor/6000*/Unity.app/Contents/MacOS/Unity 2>/dev/null | sort | tail -n 1 || true)}"
[ -x "$UNITY" ] || { echo "Unity 6 editor not found (set UNITY_PATH)." >&2; exit 1; }
mkdir -p "$PROJECT/Builds"
"$UNITY" -batchmode -nographics -projectPath "$PROJECT" -runTests -testPlatform EditMode \
  -testResults "$PROJECT/Builds/test-results.xml" -logFile "$PROJECT/Builds/test.log"
echo "Tests passed. Results: $PROJECT/Builds/test-results.xml"
