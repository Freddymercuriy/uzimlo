#!/usr/bin/env bash
# Builds the self-contained portable package.
# Usage: scripts/publish.sh [RID=win-x64] [VERSION=from Directory.Build.props]
# Output: artifacts/dist/UzImlo-<version>-portable-<rid>.zip (folder "UzImlo/" inside)
set -euo pipefail
cd "$(dirname "$0")/.."
RID="${1:-win-x64}"
VERSION="${2:-$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' Directory.Build.props | head -1)}"
STAGE="artifacts/stage/$RID/UzImlo"
DIST="artifacts/dist"
rm -rf "artifacts/stage/$RID"
mkdir -p "$STAGE" "$DIST"
common=(-c Release -r "$RID" --self-contained true -p:Version="$VERSION" -p:DebugType=embedded -o "$STAGE")
dotnet publish src/UzImlo.App/UzImlo.App.csproj "${common[@]}"
dotnet publish src/UzImlo.Cli/UzImlo.Cli.csproj "${common[@]}"
find "$STAGE" -name '*.pdb' -delete
cp LICENSE THIRD_PARTY_NOTICES.md "$STAGE/"
cp README.md "$STAGE/README.txt"
zip_name="UzImlo-$VERSION-portable-$RID.zip"
rm -f "$DIST/$zip_name"
(cd "artifacts/stage/$RID" && zip -qr -9 "../../dist/$zip_name" UzImlo)
echo "publish: $DIST/$zip_name ($(du -h "$DIST/$zip_name" | cut -f1))"
