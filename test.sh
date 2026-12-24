#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")"
if [[ -f "$LOCALAPPDATA/Microsoft/dotnet/dotnet.exe" ]]; then
  export PATH="$(cygpath -u "$LOCALAPPDATA")/Microsoft/dotnet:$PATH"
fi
export PATH="$PATH:$(cygpath -u "$LOCALAPPDATA")/Titan/tools/media"
exec dotnet test tests/Titan.Tests --nologo "$@"
