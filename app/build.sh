#!/bin/sh
# Builds Outlier.exe, the app people download. Needs the .NET SDK 8 and Python 3 (Linux, macOS or Windows with a shell).
#   app/build.sh <version> <FM's own files> <Outlier.dll> <FM version> <output folder> <21:9 files> [<16:9 files>]
# FM's own files: the ten bundles and catalog.bin as FM ships them (never committed). The 21:9 and 16:9 files: the same names,
# made by builder/patches.py from those. The app carries only the differences, and refuses a pair that doesn't match.
# Without 16:9 files the app is for 21:9 only, and says so. KEEP_PAYLOAD=1 leaves payload.zip there, for the tests.
set -e
here=$(cd "$(dirname "$0")" && pwd); mkdir -p "$5"; out=$(cd "$5" && pwd); tall=$7
python3 "$here/../builder/skinversion.py" "$6" "$3" "$1"      # the version FM's start-up screens and the plugin say is the one asked for
[ -z "$tall" ] || python3 "$here/../builder/skinversion.py" "$tall" "$3" "$1"
set -- "$1" "$2" "$3" "$4" "$out/payload.zip" 21:9 "$6" "$here/../skin/outlier"
if [ -n "$tall" ]; then
  python3 - "$here/../builder" "$here/../skin/outlier" "$out/skin-16x9" <<'PY'
import os, sys
sys.path.insert(0, sys.argv[1])
import variants
for name, data in variants.skin(sys.argv[2], '16:9').items():
    to = os.path.join(sys.argv[3], name); os.makedirs(os.path.dirname(to), exist_ok=True)
    with open(to, 'wb') as f: f.write(data)
PY
  set -- "$@" 16:9 "$tall" "$out/skin-16x9"
fi
dotnet run -c Release --project "$here/Outlier.Pack" -- "$@"
dotnet build -v q -c Release "$here/Outlier.App" -p:OutlierVersion="$1" -p:Payload="$out/payload.zip"
cp "$here/Outlier.App/bin/Release/net48/Outlier.exe" "$out/Outlier.exe"; rm -rf "$out/skin-16x9"
[ -n "$KEEP_PAYLOAD" ] || rm "$out/payload.zip"
