#!/usr/bin/env bash
# Baut LimitGlance für ein angeschlossenes iPhone und installiert es.
# Aufruf aus dem Repo-Ordner:   apple/scripts/install-iphone.sh
#
# Voraussetzungen (siehe docs/IPHONE.md):
#   - Xcode ist installiert und du bist in Xcode mit deiner Apple-ID angemeldet
#   - apple/Config/Signing.local.xcconfig enthält DEVELOPMENT_TEAM und BUNDLE_ID_PREFIX
#   - das iPhone ist per Kabel (oder im selben WLAN) verbunden, entsperrt, und der Entwicklermodus ist an
set -euo pipefail

cd "$(dirname "$0")/.."   # -> apple/

if [[ ! -f Config/Signing.local.xcconfig ]]; then
  echo "FEHLER: apple/Config/Signing.local.xcconfig fehlt. Siehe docs/IPHONE.md, Schritt 4." >&2
  exit 1
fi
if ! grep -Eq '^DEVELOPMENT_TEAM *= *[A-Z0-9]{10}' Config/Signing.local.xcconfig; then
  echo "FEHLER: In Signing.local.xcconfig fehlt eine gültige DEVELOPMENT_TEAM (10 Zeichen)." >&2
  exit 1
fi

# Xcode-Projekt bei Bedarf erzeugen
if [[ ! -d LimitGlance.xcodeproj || project.yml -nt LimitGlance.xcodeproj/project.pbxproj ]]; then
  if ! command -v xcodegen >/dev/null; then
    echo "Installiere XcodeGen über Homebrew …"
    brew install xcodegen
  fi
  xcodegen generate
fi

# iPhone finden
DEVICE_ID="${DEVICE_ID:-}"
if [[ -z "$DEVICE_ID" ]]; then
  JSON="$(mktemp)"
  xcrun devicectl list devices --json-output "$JSON" >/dev/null
  DEVICE_ID="$(/usr/bin/python3 - "$JSON" <<'PY'
import json, sys
data = json.load(open(sys.argv[1]))
for d in data.get("result", {}).get("devices", []):
    hw = d.get("hardwareProperties", {})
    if hw.get("platform") == "iOS" and hw.get("deviceType") == "iPhone":
        print(hw.get("udid", ""))
        break
PY
)"
  rm -f "$JSON"
fi
if [[ -z "$DEVICE_ID" ]]; then
  echo "FEHLER: Kein iPhone gefunden. Ist es verbunden, entsperrt und vertraut es diesem Mac?" >&2
  exit 1
fi
echo "iPhone: $DEVICE_ID"

echo "Baue LimitGlance … (das dauert beim ersten Mal ein paar Minuten)"
xcodebuild \
  -project LimitGlance.xcodeproj \
  -scheme LimitGlance \
  -configuration Release \
  -destination "id=$DEVICE_ID" \
  -derivedDataPath build \
  -allowProvisioningUpdates \
  -quiet \
  build

APP="build/Build/Products/Release-iphoneos/LimitGlance.app"
echo "Installiere auf dem iPhone …"
xcrun devicectl device install app --device "$DEVICE_ID" "$APP"

echo
echo "Fertig. Beim ersten Mal auf dem iPhone:"
echo "  Einstellungen > Allgemein > VPN und Geräteverwaltung > dein Entwicklerprofil > Vertrauen"
echo "Mit kostenloser Apple-ID läuft die App 7 Tage. Danach dieses Skript einfach erneut ausführen."
