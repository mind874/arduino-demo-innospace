#!/usr/bin/env sh
set -eu

SCRIPT_DIR=$(CDPATH= cd -- "$(dirname -- "$0")" && pwd)
PROJECT_PATH="$SCRIPT_DIR/src/PressureValveDashboard.App/PressureValveDashboard.App.csproj"

if [ ! -f "$PROJECT_PATH" ]; then
  echo "Could not find app project at: $PROJECT_PATH" >&2
  exit 1
fi

find_dotnet() {
  if [ -n "${DOTNET_ROOT:-}" ] && [ -x "${DOTNET_ROOT}/dotnet" ]; then
    printf '%s\n' "${DOTNET_ROOT}/dotnet"
    return 0
  fi

  if command -v dotnet >/dev/null 2>&1; then
    command -v dotnet
    return 0
  fi

  for candidate in \
    "/c/Program Files/dotnet/dotnet.exe" \
    "/mnt/c/Program Files/dotnet/dotnet.exe" \
    "C:/Program Files/dotnet/dotnet.exe"
  do
    if [ -x "$candidate" ]; then
      printf '%s\n' "$candidate"
      return 0
    fi
  done

  return 1
}

DOTNET_BIN=$(find_dotnet || true)

if [ -z "$DOTNET_BIN" ]; then
  echo "dotnet was not found. Install the .NET 8 SDK or set DOTNET_ROOT first." >&2
  exit 1
fi

echo "Launching Pressure Valve Dashboard..."
exec "$DOTNET_BIN" run --project "$PROJECT_PATH" "$@"
