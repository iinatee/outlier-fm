"""The plugin part of the installer: Outlier.dll and BepInEx, the loader it runs in.

The download is a zip: the installer, and beside it the folder `outlier-files` with
  release.json   which release this is, and the SHA-256 of the two files below (tools/pack_release.py writes it)
  Outlier.dll    the plugin
  BepInEx.zip    BepInEx's own release for Unity IL2CPP games (win-x64), as BepInEx published it
  licences/      BepInEx's licence and where its source is

BepInEx already in the game (put there by hand or by another add-on) is used as it is, wherever its doorstop_config.ini
says it lives. Otherwise it is unpacked into the game folder, and every file written is recorded with its hash. Nothing
that was there before is overwritten, except an earlier Outlier.dll.
"""
import hashlib, io, json, os, re, shutil, zipfile

FILES = 'outlier-files'
LOADER = 'BepInEx.Unity.IL2CPP.dll'
# made by BepInEx itself while the game runs; removed again only when Outlier brought BepInEx and nothing else uses it
GENERATED_DIRS = ('interop', 'cache', 'unity-libs')
GENERATED_FILES = ('LogOutput.log', 'ErrorLog.log')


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


def plan(game, st, package):
    """(BepInEx's folder, the loader files to write, where Outlier.dll goes). Reads only."""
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
    there = [p for p in dlls(plugins) if os.path.basename(p).lower() == 'outlier.dll']
    if len(there) > 1: raise Stop('Outlier.dll is in the plugins folder more than once: ' + ', '.join(rel_to(game, p) for p in there) + '. Keep one.')
    return root, write, there[0] if there else os.path.join(plugins, 'Outlier', 'Outlier.dll')


def install(game, st, package, save, say):
    root, write, dll = plan(game, st, package)
    if write or st.get('loader'):
        rec = st.setdefault('loader', {})
        for rel, data in write.items():
            to = at(game, rel); os.makedirs(os.path.dirname(to), exist_ok=True)
            rec[rel] = sha(data); save()                     # recorded first: an install cut short can still be taken out
            with open(to, 'wb') as f: f.write(data)
        say(f'  BepInEx {package.loader_version} installed ({len(package.loader)} files).')
    else:
        say(f'  BepInEx {package.loader_version} is in the game already; used as it is.')
    os.makedirs(os.path.dirname(dll), exist_ok=True)
    st['plugin'] = {'path': rel_to(game, dll), 'sha256': sha(package.plugin)}; save()
    with open(dll, 'wb') as f: f.write(package.plugin)
    say(f'  Outlier plugin installed: {rel_to(game, dll)}')


def prune(folder, stop):
    """remove empty folders upwards, never `stop` itself"""
    while os.path.normpath(folder) != os.path.normpath(stop) and os.path.isdir(folder) and not os.listdir(folder):
        os.rmdir(folder); folder = os.path.dirname(folder)


def remove(game, st, save, say):
    p = st.pop('plugin', None)
    if p:
        dll = at(game, p['path'])
        if not os.path.exists(dll): pass
        elif sha(read(dll)) == p['sha256']:
            os.remove(dll); prune(os.path.dirname(dll), game); say('  Outlier plugin removed.')
        else: say(f'  {p["path"]}: changed since it was installed; left in place.')
        save()
    files = st.get('loader')
    if not files: return
    root = os.path.join(game, 'BepInEx')
    others = dlls(os.path.join(root, 'plugins')) + dlls(os.path.join(root, 'patchers'))
    if others:
        say('  BepInEx kept: other plugins use it (' + ', '.join(sorted({os.path.basename(o) for o in others})) + ').'); return
    for rel, h in files.items():
        f = at(game, rel)
        if os.path.exists(f) and sha(read(f)) == h: os.remove(f); prune(os.path.dirname(f), game)
    for d in GENERATED_DIRS: shutil.rmtree(os.path.join(root, d), ignore_errors=True)
    for n in GENERATED_FILES:
        if os.path.exists(os.path.join(root, n)): os.remove(os.path.join(root, n))
    prune(os.path.join(root, 'plugins'), game); prune(os.path.join(root, 'patchers'), game); prune(root, game)
    st.pop('loader'); save()
    say('  BepInEx removed.' + (' Your Outlier settings and bookmarks stay in BepInEx.' if os.path.isdir(root) else ''))
