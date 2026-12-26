#!/bin/bash
# Builds bin/PawCursor.app and bin/PawCursor-macos.dmg. Needs a Mac with the .NET 8 SDK (or later) and
# the Xcode command line tools. The result is native code: users need no .NET runtime.
#   ARCHS="arm64"                                   builds for this kind of Mac only (default: arm64 and x64)
#   SIGN_IDENTITY="Developer ID Application: ..."   signs with a certificate instead of ad hoc
set -euo pipefail
cd "$(dirname "$0")/.."

ARCHS="${ARCHS:-arm64 x64}"
SIGN_IDENTITY="${SIGN_IDENTITY:--}"
VERSION="$(sed -n 's/.*AssemblyFileVersion("\([0-9]*\.[0-9]*\.[0-9]*\).*/\1/p' src/Desktop.cs)"
APP=bin/PawCursor.app
WORK=bin/macos

rm -rf "$APP" "$WORK" bin/PawCursor-macos.dmg
mkdir -p "$APP/Contents/MacOS" "$APP/Contents/Resources" "$WORK/image"

binaries=()
for arch in $ARCHS; do
  dotnet publish macos/PawCursor.Mac.csproj -c Release -r "osx-$arch" -o "$WORK/$arch" --nologo -v minimal
  binaries+=("$WORK/$arch/PawCursor")
done
lipo -create "${binaries[@]}" -output "$APP/Contents/MacOS/PawCursor"
strip -x "$APP/Contents/MacOS/PawCursor"

# The Windows icon, in the sizes macOS asks for.
sips -s format png src/cat.ico --out "$WORK/icon.png" >/dev/null
mkdir "$WORK/icon.iconset"
for size in 16 32 128 256; do
  sips -z $size $size "$WORK/icon.png" --out "$WORK/icon.iconset/icon_${size}x${size}.png" >/dev/null
  sips -z $((size * 2)) $((size * 2)) "$WORK/icon.png" --out "$WORK/icon.iconset/icon_${size}x${size}@2x.png" >/dev/null
done
iconutil -c icns "$WORK/icon.iconset" -o "$APP/Contents/Resources/icon.icns"

cat > "$APP/Contents/Info.plist" <<PLIST
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0"><dict>
  <key>CFBundleName</key><string>PawCursor</string>
  <key>CFBundleIdentifier</key><string>io.github.alcatraz1337.pawcursor-mac</string>
  <key>CFBundleExecutable</key><string>PawCursor</string>
  <key>CFBundleIconFile</key><string>icon</string>
  <key>CFBundlePackageType</key><string>APPL</string>
  <key>CFBundleShortVersionString</key><string>$VERSION</string>
  <key>CFBundleVersion</key><string>$VERSION</string>
  <key>CFBundleDevelopmentRegion</key><string>en</string>
  <key>CFBundleLocalizations</key><array><string>en</string><string>zh-Hans</string><string>zh-Hant</string><string>ja</string><string>ko</string></array>
  <key>LSMinimumSystemVersion</key><string>12.0</string>
  <key>NSHumanReadableCopyright</key><string>Unofficial macOS port by Alcatraz1337. PawCursor © 2026 miniongk, MIT License.</string>
  <key>LSUIElement</key><true/>
  <key>NSHighResolutionCapable</key><true/>
</dict></plist>
PLIST

if [ "$SIGN_IDENTITY" = "-" ]; then
  codesign --force --sign - "$APP"
else
  codesign --force --options runtime --timestamp --sign "$SIGN_IDENTITY" "$APP"
fi
codesign --verify --strict "$APP"

cp -R "$APP" "$WORK/image/"
cp LICENSE "$WORK/image/LICENSE.txt"
ln -s /Applications "$WORK/image/Applications"
hdiutil create -quiet -volname PawCursor -srcfolder "$WORK/image" -ov -format UDZO bin/PawCursor-macos.dmg
rm -rf "$WORK"
ls -lh bin/PawCursor-macos.dmg
