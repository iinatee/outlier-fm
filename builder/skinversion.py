"""Outlier's version, and where it can be read in the game: the line under OUTLIER on the screens FM shows while it starts (owner, 29 Dec 2026: "could you
add a way of seeing in game the version of the skin? This could replace "data skin" when launching.").

The number stands here and in the plugin (plugin/Outlier/Plugin.cs, which BepInEx reads). What is made from it: the line in FM's own warning and loading
screen (menus.py) and the plugin's picture over FM's start-up film (tools/bootmark.py). tests/test_skinversion.py fails while any of them says another
number, and so does the app's build (app/build.sh), which runs

    python builder/skinversion.py <folder of patched bundles> [<Outlier.dll>]"""
import os
import sys

VERSION = '0.58.4'
LINE = f'Football Manager 27 · skin version {VERSION}'
SCREENS = {'LoadingScreen': 'global', 'PhotosensitivityWarning_SplashScreen': 'init'}      # the templates with the line, and their bundle


def wrong(folder, dll=None, version=VERSION):
    """what in these files doesn't say this version"""
    import UnityPy
    bad = []; line = LINE.replace(VERSION, version).encode()
    for screen, part in SCREENS.items():
        env = UnityPy.load(os.path.join(folder, f'ui-visualtreeassets_assets_{part}visualtreeassetpreload.bundle'))
        got = [o for o in env.objects if o.type.name == 'MonoBehaviour' and o.peek_name() == screen]
        if len(got) != 1 or line not in got[0].get_raw_data(): bad.append(screen)
    if dll:
        with open(dll, 'rb') as f: b = f.read()
        if version.encode('utf-16-le') not in b: bad.append('Outlier.dll')
    return bad


if __name__ == '__main__':
    folder, dll, version = (sys.argv[1:] + [None, None])[:3]
    bad = wrong(folder, dll or None, version or VERSION)
    if bad: sys.exit(f'not version {version or VERSION}: ' + ', '.join(bad))
    print(f'version {version or VERSION}: the screens' + (' and the plugin' if dll else '') + ' say so')
