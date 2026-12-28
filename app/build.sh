#!/bin/sh
# Builds Outlier.exe, the app people download. Needs the .NET SDK 8 (Linux, macOS or Windows with a shell).
#   app/build.sh <version> <FM's own files> <Outlier's files> <Outlier.dll> <FM version> <output folder>
# FM's own files: the ten bundles and catalog.bin as FM ships them (never committed). Outlier's files: the same names, made
# by builder/patches.py from those. The app carries only the differences, and refuses a pair that doesn't match.
set -e
here=$(cd "$(dirname "$0")" && pwd); out=$6; mkdir -p "$out"
dotnet run -c Release --project "$here/Outlier.Pack" -- "$1" "$2" "$3" "$here/../skin/outlier" "$4" "$5" "$out/payload.zip"
dotnet build -v q -c Release "$here/Outlier.App" -p:OutlierVersion="$1" -p:Payload="$(cd "$out" && pwd)/payload.zip"
cp "$here/Outlier.App/bin/Release/net48/Outlier.exe" "$out/Outlier.exe"; rm "$out/payload.zip"
