#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")"
if [[ -f "$LOCALAPPDATA/Microsoft/dotnet/dotnet.exe" ]]; then
  export PATH="$(cygpath -u "$LOCALAPPDATA")/Microsoft/dotnet:$PATH"
fi
for p in Titan.Shell Titan.Service Titan.Cli Titan.Control; do
  dotnet build "src/$p" -c Release -v q --nologo -o dist/app
done
[ -d src/Titan.Browser/node_modules/playwright-core ] || npm ci --prefix src/Titan.Browser --ignore-scripts --no-fund --no-audit
mkdir -p dist/app/browser
cp -R src/Titan.Browser/. dist/app/browser/
dotnet publish src/Titan.ASR -c Release -r win-x64 --self-contained false -v q --nologo -o dist/app/asr
dotnet build src/Titan.Spatial -c Release -v q --nologo -o dist/v2
if [[ "${1:-}" != --build-only ]]; then ./dist/v2/TitanSpatial.exe & fi
