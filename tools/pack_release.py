"""Make the zip people download: installer, plugin, BepInEx and licences.

  python tools/pack_release.py --exe outlier-installer.exe --plugin Outlier.dll --bepinex <BepInEx's zip> --out <folder>

BepInEx's zip is the Unity IL2CPP win-x64 build 791 from https://builds.bepinex.dev/projects/bepinex_be, checked against
the hash below. The plugin must be the build of installer.VERSION: its own version string is read and compared.
"""
import argparse, hashlib, json, os, re, sys, zipfile

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, ROOT)
import installer, loader  # noqa: E402

BEPINEX = '6.0.0-be.791'
BEPINEX_SHA256 = 'bb1c510909b69522733791f3a0817a487379a52da6468a492f1c9c19b3ec6f9a'
READ_ME = '''Outlier {version} for Football Manager 27 (FM {fm}), for 21:9 screens

Install
1. Extract this whole zip into a folder. Don't run the installer from inside the zip.
2. Close Football Manager 27. If you have used another skin or add-on that changes FM's files, put FM's own files back:
   in Steam, right-click Football Manager 27, then Properties > Installed Files > Verify integrity of game files.
3. Run outlier-installer.exe and choose 1, Install or update.
   It can take up to ten minutes; leave the window open.
   Windows may warn about an unknown publisher, because the installer isn't signed: More info, then Run anyway.
4. Start FM and choose Outlier in Preferences (the skin list is at the bottom).
   The first start takes a few minutes and needs the internet.

Update: do the same with the new zip. An older Outlier plugin is replaced, and your settings stay.

Uninstall: run outlier-installer.exe again and choose 2.

After an FM update, wait for the Outlier release for that version. The installer checks this and changes nothing if
it doesn't match.

Report a bug: https://github.com/iinatee/outlier-fm/issues/new?template=bug.yml

Unofficial. Not made or endorsed by Sports Interactive or SEGA.
'''


def plugin_version(data):
    """the version in Outlier.dll's BepInPlugin attribute"""
    m = re.search(rb'\x07Outlier.(\d+\.\d+\.\d+)', data, re.S)
    return m.group(1).decode() if m else None


def pack(exe, plugin, bepinex, out, bepinex_sha256=BEPINEX_SHA256):
    version = installer.VERSION
    dll, packed = loader.read(plugin), loader.read(bepinex)
    if loader.sha(packed) != bepinex_sha256: raise SystemExit('That is not BepInEx ' + BEPINEX + ' as published.')
    if plugin_version(dll) != version: raise SystemExit(f'Outlier.dll is {plugin_version(dll)}, the installer {version}.')
    about = {'version': version, 'bepinex': BEPINEX, 'sha256': {'Outlier.dll': loader.sha(dll), 'BepInEx.zip': loader.sha(packed)}}
    path = os.path.join(out, f'Outlier-{version}-21x9.zip')
    with zipfile.ZipFile(path, 'w', zipfile.ZIP_DEFLATED) as z:
        z.write(exe, 'outlier-installer.exe')
        z.writestr('README.txt', READ_ME.format(version=version, fm=', '.join(installer.fmversions.KNOWN)).replace('\n', '\r\n'))
        z.writestr(f'{loader.FILES}/release.json', json.dumps(about, indent=2))
        z.writestr(f'{loader.FILES}/Outlier.dll', dll)
        z.writestr(f'{loader.FILES}/BepInEx.zip', packed, zipfile.ZIP_STORED)
        for n in sorted(os.listdir(os.path.join(ROOT, 'licences'))): z.write(os.path.join(ROOT, 'licences', n), f'{loader.FILES}/licences/{n}')
        z.write(os.path.join(ROOT, 'LICENSE'), f'{loader.FILES}/licences/Outlier-MIT.txt')
    return path


if __name__ == '__main__':
    p = argparse.ArgumentParser()
    for a in ('exe', 'plugin', 'bepinex', 'out'): p.add_argument('--' + a, required=True)
    a = p.parse_args()
    path = pack(a.exe, a.plugin, a.bepinex, a.out)
    print(path, os.path.getsize(path), loader.sha(loader.read(path)))
