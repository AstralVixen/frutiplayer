#!/usr/bin/env bash
set -e

for RID in osx-arm64 osx-x64; do
  dotnet publish -c Release -r "$RID" --self-contained true

  APP_DIR="dist/${RID}/FrutiPlayer.app"
  rm -rf "$APP_DIR"
  mkdir -p "${APP_DIR}/Contents/MacOS" "${APP_DIR}/Contents/Resources"

  cp -a "bin/Release/net10.0/${RID}/publish/." "${APP_DIR}/Contents/MacOS/"
  chmod +x "${APP_DIR}/Contents/MacOS/frutiplayer"

  if [ -f "AppIcon.icns" ]; then
    cp "AppIcon.icns" "${APP_DIR}/Contents/Resources/AppIcon.icns"
  fi

  cat << 'EOF' > "${APP_DIR}/Contents/Info.plist"
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
  <key>CFBundleName</key><string>FrutiPlayer</string>
  <key>CFBundleDisplayName</key><string>FrutiPlayer</string>
  <key>CFBundleIdentifier</key><string>com.frutiplayer.app</string>
  <key>CFBundleVersion</key><string>1.1.0</string>
  <key>CFBundleShortVersionString</key><string>1.1.0</string>
  <key>CFBundleExecutable</key><string>frutiplayer</string>
  <key>CFBundleIconFile</key><string>AppIcon</string>
  <key>CFBundlePackageType</key><string>APPL</string>
  <key>NSHighResolutionCapable</key><true/>
  <key>CFBundleTypeName</key>
      <string>Audio File</string>
      <key>CFBundleTypeRole</key>
      <string>Viewer</string>
      <key>LSHandlerRank</key>
      <string>Alternate</string>
      <key>LSItemContentTypes</key>
      <array>
        <string>public.audio</string>
        <string>public.mp3</string>
        <string>public.mpeg-4-audio</string>
        <string>com.microsoft.waveform-audio</string>
        <string>org.xiph.flac</string>
        <string>org.xiph.ogg-vorbis</string>
      </array>
</dict>
</plist>
EOF

  (cd "dist/${RID}" && zip -ry "../FrutiPlayer-${RID}.zip" "FrutiPlayer.app")
done
