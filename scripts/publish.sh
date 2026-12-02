#!/usr/bin/env bash
# Builds the self-contained Windows package (F-13): stage folder for the installer and portable zip.
# Usage: scripts/publish.sh [RID=win-x64] [VERSION=from Directory.Build.props]
# Output:
#   artifacts/stage/<rid>/UzImlo/                       (installer input; portable.txt is excluded there)
#   artifacts/dist/UzImlo-<version>-portable-<rid>.zip  (folder "UzImlo/" inside, with portable.txt)
# Works on Linux and on Windows (Git Bash). The automata are compiled here, from the same data that
# is shipped, so the first start never compiles (their metadata carries the data hash).
set -euo pipefail
cd "$(dirname "$0")/.."
RID="${1:-win-x64}"
VERSION="${2:-$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' Directory.Build.props | head -1)}"
STAGE="artifacts/stage/$RID/UzImlo"
DIST="artifacts/dist"
rm -rf "artifacts/stage/$RID"
mkdir -p "$STAGE" "$DIST"

common=(-c Release -r "$RID" --self-contained true -p:Version="$VERSION" -p:DebugType=none -p:PublishReadyToRun=true -o "$STAGE")
dotnet publish src/UzImlo.App/UzImlo.App.csproj "${common[@]}"
dotnet publish src/UzImlo.Cli/UzImlo.Cli.csproj "${common[@]}"
find "$STAGE" -name '*.pdb' -delete

# Precompiled automata for the shipped data (host build of the CLI; same files → same hash).
dotnet build src/UzImlo.Cli/UzImlo.Cli.csproj -c Release -v quiet -nologo
dotnet src/UzImlo.Cli/bin/Release/net10.0/uzimlo-cli.dll build-data --out "$STAGE/data/compiled"

cp LICENSE THIRD_PARTY_NOTICES.md "$STAGE/"
cp README.md "$STAGE/README.txt"
if [ -f docs/QOLLANMA.md ]; then cp docs/QOLLANMA.md "$STAGE/QOLLANMA.txt"; fi
printf 'UzImlo portable edition: settings, personal dictionary and exceptions are kept in the UserData folder next to UzImlo.exe.\r\n' > "$STAGE/portable.txt"

zip_name="UzImlo-$VERSION-portable-$RID.zip"
rm -f "$DIST/$zip_name"
(
  cd "artifacts/stage/$RID"
  if command -v zip >/dev/null 2>&1; then
    zip -qr -9 "../../dist/$zip_name" UzImlo
  elif command -v 7z >/dev/null 2>&1; then
    7z a -tzip -mx=9 "../../dist/$zip_name" UzImlo >/dev/null
  else
    python3 - "$zip_name" <<'PY' || python - "$zip_name" <<'PY2'
import os, sys, zipfile
with zipfile.ZipFile(os.path.join("..", "..", "dist", sys.argv[1]), "w", zipfile.ZIP_DEFLATED, compresslevel=9) as z:
    for root, _, files in os.walk("UzImlo"):
        for f in files:
            z.write(os.path.join(root, f))
PY
import os, sys, zipfile
with zipfile.ZipFile(os.path.join("..", "..", "dist", sys.argv[1]), "w", zipfile.ZIP_DEFLATED, compresslevel=9) as z:
    for root, _, files in os.walk("UzImlo"):
        for f in files:
            z.write(os.path.join(root, f))
PY2
  fi
)
echo "publish: $STAGE ($(du -sh "$STAGE" | cut -f1)), $DIST/$zip_name ($(du -h "$DIST/$zip_name" | cut -f1))"
