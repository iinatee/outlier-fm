"""The plugin part of the installer: Outlier.dll and BepInEx, the loader it runs in.

The download is a zip: the installer, and beside it the folder `outlier-files` with
  release.json   which release this is, and the SHA-256 of the two files below (tools/pack_release.py writes it)
  Outlier.dll    the plugin
  BepInEx.zip    BepInEx's own release for Unity IL2CPP games (win-x64), as BepInEx published it
  licences/      BepInEx's licence and where its source is

BepInEx already in the game (put there by hand or by another add-on) is used as it is, wherever its doorstop_config.ini
says it lives. Otherwise it is unpacked into the game folder, and every file written is recorded with its hash. Nothing
that was there before is overwritten, except an earlier Outlier.dll, however it got there.

Uninstall takes out Outlier.dll, also one put in by hand. BepInEx that was there before Outlier's installer stays, unless
the person says it may go: then its two starting files move to the backup folder, so FM no longer starts it, and the next
install brings its own and takes the Outlier settings along.
"""
import hashlib, io, json, os, re, shutil, zipfile

FILES = 'outlier-files'
LOADER = 'BepInEx.Unity.IL2CPP.dll'
# made by BepInEx itself while the game runs; removed again only when Outlier brought BepInEx and nothing else uses it
GENERATED_DIRS = ('interop', 'cache', 'unity-libs')
GENERATED_FILES = ('LogOutput.log', 'ErrorLog.log')
STARTERS = ('winhttp.dll', 'doorstop_config.ini')      # what makes FM start BepInEx
BEFORE = 'bepinex-before'                              # where they go in the backup folder


class Stop(Exception):
    """why the plugin can't go in; raised before anything is written"""


def sha(data):
    return hashlib.sha256(data).hexdigest()


def read(path):
    with open(path, 'rb') as f: return f.read()


def at(root, rel):
    return os.path.join(root, *rel.split('/'))


def rel_to(root, path):
    return os.path.relpath(path, root).replace(os.sep, '/')


class Package:
    """the plugin and BepInEx as they came in the download"""
    def __init__(self, folder, version):
        try:
            with open(os.path.join(folder, 'release.json'), encoding='utf-8') as f: self.about = json.load(f)
            self.plugin, packed = read(os.path.join(folder, 'Outlier.dll')), read(os.path.join(folder, 'BepInEx.zip'))
        except FileNotFoundError as e:
            raise Stop(f'{os.path.basename(e.filename)} is missing. Extract the whole zip into a folder, then run the installer from there.')
        if self.about['version'] != version:
            raise Stop(f'The {FILES} folder is from Outlier {self.about["version"]}, this installer from {version}. Extract the zip into an empty folder.')
        for name, data in (('Outlier.dll', self.plugin), ('BepInEx.zip', packed)):
            if sha(data) != self.about['sha256'][name]: raise Stop(f'{name} is damaged. Download the zip again.')
        with zipfile.ZipFile(io.BytesIO(packed)) as z:
            self.loader = {i.filename: z.read(i) for i in z.infolist() if not i.is_dir()}
        self.loader_version = self.about['bepinex']


def find_loader(game):
    """the BepInEx folder the game starts, or None. Stop when something else holds its place."""
    ini, dll = os.path.join(game, 'doorstop_config.ini'), os.path.join(game, 'winhttp.dll')
    if not os.path.exists(ini):
        if os.path.exists(dll): raise Stop('winhttp.dll in the game folder belongs to another add-on. Remove that add-on first.')
        return None
    m = re.search(r'(?m)^\s*target_assembly\s*=\s*(.+?)\s*$', read(ini).decode('utf-8', 'replace'))
    target = os.path.join(game, *re.split(r'[\\/]', m.group(1))) if m else ''
    if os.path.basename(target) != LOADER or not os.path.exists(target) or not os.path.exists(dll): return None
    return os.path.dirname(os.path.dirname(target))


def loader_version(root):
    """BepInEx's version as its own file gives it, e.g. 6.0.0-be.791, or None"""
    try: data = read(os.path.join(root, 'core', 'BepInEx.Core.dll'))
    except OSError: return None
    m = re.search(rb'P\0r\0o\0d\0u\0c\0t\0V\0e\0r\0s\0i\0o\0n\0(?:\0\0)+((?:[0-9A-Za-z.\-]\0)+)', data)
    return m.group(1).decode('utf-16-le') if m else None


def dlls(folder):
    return [os.path.join(d, n) for d, _, files in os.walk(folder) for n in files if n.lower().endswith('.dll')]


def is_outlier(path):
    return os.path.basename(path).lower() == 'outlier.dll' and b'fm.outlier' in read(path)


def other_plugins(root):
    """what else uses this BepInEx (Outlier.Probe.dll was Outlier's own test plugin)"""
    found = dlls(os.path.join(root, 'plugins')) + dlls(os.path.join(root, 'patchers'))
    return sorted({os.path.basename(p) for p in found if not is_outlier(p) and os.path.basename(p).lower() != 'outlier.probe.dll'})


def plan(game, st, package):
    """(BepInEx's folder, the loader files to write, where Outlier.dll goes, older copies to remove). Reads only."""
    ours = st.get('loader', {})
    root = find_loader(game)
    write = {}
    if root is None or ours:
        for rel, data in package.loader.items():
            to = at(game, rel)
            if os.path.exists(to):
                now = sha(read(to))
                if now == sha(data): continue
                if ours.get(rel) != now: raise Stop(f'{rel} is in the game folder already and isn\'t from Outlier. Remove the add-on it belongs to first.')
            write[rel] = data
        root = os.path.join(game, 'BepInEx')
    else:
        have = loader_version(root)
        if have != package.loader_version:
            raise Stop(f'The game has BepInEx {have or "of an unknown version"}; Outlier is made for {package.loader_version}. Remove the other one first.')
    plugins = os.path.join(root, 'plugins')
    usual = os.path.join(plugins, 'Outlier', 'Outlier.dll')
    there = [p for p in dlls(plugins) if is_outlier(p)]
    dll = usual if usual in there or not there else there[0]
    return root, write, dll, [p for p in there if p != dll]


def install(game, st, package, save, say):
    root, write, dll, older = plan(game, st, package)
    if write or st.get('loader'):
        rec = st.setdefault('loader', {})
        for rel, data in write.items():
            to = at(game, rel); os.makedirs(os.path.dirname(to), exist_ok=True)
            rec[rel] = sha(data); save()                     # recorded first: an install cut short can still be taken out
            with open(to, 'wb') as f: f.write(data)
        say(f'  BepInEx {package.loader_version} installed ({len(package.loader)} files).')
        if st.get('loader_before'): carry_settings(at(game, st['loader_before']), root, say)
    else:
        say(f'  BepInEx {package.loader_version} is in the game already; used as it is.')
    for p in older:
        os.remove(p); prune(os.path.dirname(p), game); say(f'  An older copy of the plugin removed: {rel_to(game, p)}')
    os.makedirs(os.path.dirname(dll), exist_ok=True)
    st['plugin'] = {'path': rel_to(game, dll), 'sha256': sha(package.plugin)}; save()
    with open(dll, 'wb') as f: f.write(package.plugin)
    say(f'  Outlier plugin installed: {rel_to(game, dll)}')


def prune(folder, stop):
    """remove empty folders upwards, never `stop` itself"""
    while os.path.normpath(folder) != os.path.normpath(stop) and os.path.isdir(folder) and not os.listdir(folder):
        os.rmdir(folder); folder = os.path.dirname(folder)


def carry_settings(old, new, say):
    """Outlier's settings and bookmarks from the BepInEx that was there before; never over newer ones"""
    src, dst = os.path.join(old, 'config'), os.path.join(new, 'config')
    names = [n for n in (os.listdir(src) if os.path.isdir(src) else []) if n.lower().startswith('outlier')
             and os.path.isfile(os.path.join(src, n)) and not os.path.exists(os.path.join(dst, n))]
    if not names: return
    os.makedirs(dst, exist_ok=True)
    for n in names: shutil.copyfile(os.path.join(src, n), os.path.join(dst, n))
    say('  Your Outlier settings and bookmarks were taken along.')


def remove(game, bdir, st, save, say, ask):
    p = st.pop('plugin', None)
    try: root = find_loader(game)
    except Stop: root = None                             # another add-on's: nothing of ours in it
    dll = at(game, p['path']) if p else None
    if dll and os.path.exists(dll) and sha(read(dll)) != p['sha256'] and not is_outlier(dll):
        say(f'  {p["path"]}: changed since it was installed; left in place.')
    gone = [dll] if dll and os.path.exists(dll) and (sha(read(dll)) == p['sha256'] or is_outlier(dll)) else []
    gone += [f for f in (dlls(os.path.join(root, 'plugins')) if root else []) if f not in gone and is_outlier(f)]
    for f in gone: os.remove(f); prune(os.path.dirname(f), game)
    if gone: say('  Outlier plugin removed.')
    save()
    files = st.get('loader')
    if not files:
        if root: switch_off(game, bdir, root, st, save, say, ask)
        return
    root = os.path.join(game, 'BepInEx')
    others = other_plugins(root)
    if others:
        say('  BepInEx kept: other plugins use it (' + ', '.join(others) + ').'); return
    for rel, h in files.items():
        f = at(game, rel)
        if os.path.exists(f) and sha(read(f)) == h: os.remove(f); prune(os.path.dirname(f), game)
    for d in GENERATED_DIRS: shutil.rmtree(os.path.join(root, d), ignore_errors=True)
    for n in GENERATED_FILES:
        if os.path.exists(os.path.join(root, n)): os.remove(os.path.join(root, n))
    prune(os.path.join(root, 'plugins'), game); prune(os.path.join(root, 'patchers'), game); prune(root, game)
    st.pop('loader'); save()
    say('  BepInEx removed.' + (' Your Outlier settings and bookmarks stay in BepInEx.' if os.path.isdir(root) else ''))


def switch_off(game, bdir, root, st, save, say, ask):
    """BepInEx that Outlier's installer didn't bring: kept, or no longer started by FM"""
    others = other_plugins(root)
    if others:
        say('  BepInEx kept: other plugins use it (' + ', '.join(others) + ').'); return
    say('  BepInEx, the plugin loader, was in the game before this installer, and no other plugin uses it.')
    if not ask('  Switch it off too? Its files and your settings stay.', 'n'): say('  BepInEx kept.'); return
    to = os.path.join(bdir, BEFORE); os.makedirs(to, exist_ok=True)
    for n in STARTERS: shutil.copyfile(os.path.join(game, n), os.path.join(to, n))
    st['loader_before'] = rel_to(game, root); save()
    for n in STARTERS: os.remove(os.path.join(game, n))
    say(f'  BepInEx switched off. To switch it on again, copy the two files in {to} back into the game folder.')
