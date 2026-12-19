#!/usr/bin/env bash
set -euo pipefail

PROJECT="./frutiplayer.csproj"
APP_NAME="FrutiPlayer"
ICON="./Assets/icon.png"
ARCH="x64"
ARTIFACTS_DIR="./artifacts"
OUTPUT_FILE="$ARTIFACTS_DIR/${APP_NAME}-x86_64.AppImage"

dotnet tool restore
mkdir -p "$ARTIFACTS_DIR"
rm -f "$OUTPUT_FILE"

echo "Building $APP_NAME AppImage..."
dotnet tool run dotnetpackager appimage from-project \
  --project "$PROJECT" \
  --arch "$ARCH" \
  --output "$OUTPUT_FILE" \
  --icon "$ICON"

chmod +x "$OUTPUT_FILE"

echo "Done! AppImage created at: $OUTPUT_FILE"
