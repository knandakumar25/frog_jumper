#!/bin/sh
# One-shot Unity player export for the Axiom Force Unity rebuild, run only through the opt-in
# Compose service:  docker compose run --rm export <linux|windows|web|android>
# Adapted from Drift Circuit's export script. Inert by default: with no target (or "help") it
# prints usage and exits 0. It refuses GitHub Actions and more than one target, needs the Unity
# project at /workspace/AxiomForce and a license file in ./unity-license, and builds through
# AxiomForce.Editor.BuildScript.PerformBuild. iOS and macOS are finished on a Mac.
set -eu

case "${1:-help}" in
  help|-h|--help)
    echo 'After owner authorization: docker compose run --rm export <linux|windows|web|android>'
    exit 0 ;;
  linux) target=Linux64; output=AxiomForce.x86_64 ;;
  windows) target=Win64; output=AxiomForce.exe ;;
  web) target=WebGL; output=site ;;
  android) target=Android; output=AxiomForce.aab ;;
  ios|macos) echo 'iOS and macOS signing require a native Mac workflow.' >&2; exit 2 ;;
  *) echo 'Select one supported target: linux, windows, web, android.' >&2; exit 2 ;;
esac

if [ "$#" -ne 1 ] || [ "${GITHUB_ACTIONS:-false}" = true ]; then
  echo 'Use a local invocation with exactly one target.' >&2
  exit 2
fi

project=/workspace/AxiomForce
if [ ! -f "$project/ProjectSettings/ProjectVersion.txt" ]; then
  echo 'Unity project not found at /workspace/AxiomForce.' >&2
  exit 2
fi

if [ ! -f /root/.local/share/unity3d/Unity/Unity_lic.ulf ]; then
  echo 'Missing /root/.local/share/unity3d/Unity/Unity_lic.ulf. Activate a Unity license into ./unity-license first.' >&2
  exit 2
fi

destination="/workspace/Builds/$1/$output"
mkdir -p "$(dirname "$destination")"
exec unity-editor -quit -batchmode -nographics \
  -projectPath "$project" \
  -buildTarget "$target" \
  -executeMethod AxiomForce.Editor.BuildScript.PerformBuild \
  -buildOutput "$destination" \
  -logFile -
