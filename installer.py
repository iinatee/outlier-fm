"""Outlier installer for Football Manager 27.

Install or update:
  1. copies the Outlier skin folder into Documents\\Sports Interactive\\Football Manager 27\\skins\\outlier\\
  2. backs up the interface bundles Outlier patches, patches them (patches.py) and copies the results into the game
  3. backs up catalog.bin and turns off its load-time CRC check for the bundles Outlier replaced, and only those
  4. puts the Outlier plugin into the game, with BepInEx, the loader it runs in, when the game doesn't have it (loader.py)

Uninstall puts every original back and removes the skin folder's files and the plugin.

Backups and a record of what was installed (with SHA-256 hashes) are kept in
  Documents\\Sports Interactive\\Football Manager 27\\skins\\outlier-backup\\
Running it again after a game update backs up the game's new files and patches those.

Screen shape: Outlier is built for 21:9 (3440 x 1440) or 16:9 (docs/release-16x9.md). Each release's installer is
packaged with its shape (variant.json beside it; none means 21:9), and --aspect 16:9 or --aspect 21:9 overrides it.

FM version: Install stops before writing anything unless the game is an FM build this release was made for, with FM's
own copy of every file it replaces (fmversions.py). After a Steam update, wait for an Outlier release for that build (or
uninstall: that always works).

Options (mainly for testing):  --skins-dir <FM27 skins folder>  --game-dir <FM27 install folder>
                               --install | --uninstall  (skip the menu)   --yes  (no questions)
                               --aspect 21:9 | 16:9  (screen shape)
                               --any-fm-version  (install on a build or files not in fmversions.py: untested)
                               --files <folder>  (the plugin's files; default: outlier-files beside the installer)
                               --skin-only  (leave the plugin out)
                               --selftest  (check the packaged installer and exit)
"""
import hashlib, json, os, re, shutil, struct, subprocess, sys, tempfile, time

import fmversions
import loader
import variants

VERSION = '0.46.3'
NAME = 'Outlier'
SKIN_FOLDER = 'outlier'
BACKUP_FOLDER = 'outlier-backup'
GAME_FOLDER = 'Football Manager 27'
LAYOUT_SUBDIR = os.path.join('fm_Data', 'StreamingAssets', 'aa', 'StandaloneWindows64')
CATALOG = os.path.join('fm_Data', 'StreamingAssets', 'aa', 'catalog.bin')
GAME_SETTINGS = os.path.join('fm_Data', 'globalgamemanagers')        # holds FM's version (PlayerSettings.bundleVersion)
ARGS = sys.argv[1:]


def here(*p):
    """files packaged with the installer (PyInstaller unpacks them to _MEIPASS)"""
    base = getattr(sys, '_MEIPASS', os.path.dirname(os.path.abspath(__file__)))
    return os.path.join(base, *p)


def opt(name):
    if name in ARGS:
        i = ARGS.index(name)
        if i + 1 < len(ARGS): return ARGS[i + 1]
    return None


def package():
    """the plugin's files beside the installer, or None with --skin-only"""
    if '--skin-only' in ARGS: return None
    beside = os.path.dirname(os.path.abspath(sys.executable if getattr(sys, 'frozen', False) else __file__))
    return loader.Package(opt('--files') or os.path.join(beside, loader.FILES), VERSION)


def chosen_aspect():
    """the screen shape to install: --aspect, else the packaged variant.json, else 21:9"""
    a = opt('--aspect')
    if a is None:
        try:
            with open(here('variant.json')) as f: a = json.load(f)['aspect']
        except FileNotFoundError:
            a = '21:9'
    if a not in variants.ASPECTS: raise SystemExit(f'Unknown screen shape {a!r}: use {" or ".join(variants.ASPECTS)}.')
    return a


def say(msg=''):
    print(msg, flush=True)


def ask(q, default='y'):
    if '--yes' in ARGS: return default == 'y'
    a = input(f'{q} [{"Y/n" if default == "y" else "y/N"}] ').strip().lower()
    return (a or default) == 'y'


def sha(path):
    h = hashlib.sha256()
    with open(path, 'rb') as f:
        for chunk in iter(lambda: f.read(1 << 20), b''): h.update(chunk)
    return h.hexdigest()


# ---------------------------------------------------------------- finding things
def documents_folder():
    """the real Documents folder (it may have been moved, e.g. into OneDrive)"""
    if os.name == 'nt':
        try:
            import ctypes, uuid
            fid = uuid.UUID('{FDD39AD0-238F-46AF-ADB4-6C85480369C7}')   # FOLDERID_Documents
            buf = ctypes.c_wchar_p()
            guid = (ctypes.c_byte * 16).from_buffer_copy(fid.bytes_le)
            if ctypes.windll.shell32.SHGetKnownFolderPath(ctypes.byref(guid), 0, None, ctypes.byref(buf)) == 0:
                path = buf.value; ctypes.windll.ole32.CoTaskMemFree(buf); return path
        except Exception:
            pass
    return os.path.join(os.path.expanduser('~'), 'Documents')


def find_skins():
    return opt('--skins-dir') or os.path.join(documents_folder(), 'Sports Interactive', GAME_FOLDER, 'skins')


def steam_libraries():
    libs = []
    if os.name == 'nt':
        try:
            import winreg
            for hive, key in ((winreg.HKEY_CURRENT_USER, r'Software\Valve\Steam'),
                              (winreg.HKEY_LOCAL_MACHINE, r'SOFTWARE\WOW6432Node\Valve\Steam')):
                try:
                    with winreg.OpenKey(hive, key) as k:
                        for v in ('SteamPath', 'InstallPath'):
                            try: libs.append(winreg.QueryValueEx(k, v)[0])
                            except OSError: pass
                except OSError:
                    pass
        except Exception:
            pass
        libs.append(r'C:\Program Files (x86)\Steam')
    found = []
    for s in libs:
        s = os.path.normpath(s)
        if s not in found: found.append(s)
        vdf = os.path.join(s, 'steamapps', 'libraryfolders.vdf')
        try:
            for p in re.findall(r'"path"\s+"([^"]+)"', open(vdf, encoding='utf-8', errors='ignore').read()):
                p = os.path.normpath(p.replace('\\\\', '\\'))
                if p not in found: found.append(p)
        except OSError:
            pass
    return found


def find_game():
    d = opt('--game-dir')
    if d: return d
    for lib in steam_libraries():
        g = os.path.join(lib, 'steamapps', 'common', GAME_FOLDER)
        if os.path.isdir(os.path.join(g, LAYOUT_SUBDIR)): return g
    return None


def fm_running():
    if os.name != 'nt': return False
    try:
        out = subprocess.run(['tasklist', '/FI', 'IMAGENAME eq fm.exe', '/NH'], capture_output=True, text=True,
                             creationflags=0x08000000).stdout
        return 'fm.exe' in out.lower()
    except Exception:
        return False


def ask_folder(what, check):
    if '--yes' in ARGS: return None
    while True:
        p = input(f'Paste the full path of {what} (or press Enter to stop): ').strip().strip('"')
        if not p: return None
        if check(p): return p
        say('  That folder doesn\'t look right. Try again.')


# ---------------------------------------------------------------- state
def load_state(bdir):
    try:
        with open(os.path.join(bdir, 'state.json')) as f: st = json.load(f)
    except Exception:
        st = {}
    for k in ('skin_files', 'originals', 'patched'): st.setdefault(k, {})
    return st


def save_state(bdir, st):
    st['version'] = VERSION; st['updated'] = time.strftime('%Y-%m-%d %H:%M')
    with open(os.path.join(bdir, 'state.json'), 'w') as f: json.dump(st, f, indent=2)


# ---------------------------------------------------------------- part 1: the skin folder
def skin_source():
    return here('skin', SKIN_FOLDER)


def skin_files(root):
    out = []
    for d, _, files in os.walk(root):
        for n in files: out.append(os.path.relpath(os.path.join(d, n), root).replace(os.sep, '/'))
    return sorted(out)


def install_skin(skins, st, aspect='21:9'):
    dst = os.path.join(skins, SKIN_FOLDER)
    new = {}
    for rel, data in sorted(variants.skin(skin_source(), aspect).items()):
        to = os.path.join(dst, *rel.split('/'))
        os.makedirs(os.path.dirname(to), exist_ok=True)
        with open(to, 'wb') as f: f.write(data)
        new[rel] = sha(to)
    gone = [rel for rel in st['skin_files'] if rel not in new]       # files an earlier version installed and this one doesn't
    for rel in gone: _remove_skin_file(dst, rel, st['skin_files'][rel])
    st['skin_files'] = new
    say(f'  Skin folder installed: {dst} ({len(new)} files).')


def _remove_skin_file(root, rel, h):
    p = os.path.join(root, *rel.split('/'))
    if not os.path.exists(p): return
    if sha(p) != h:
        say(f'  {rel}: changed since it was installed; left in place.'); return
    os.remove(p)
    d = os.path.dirname(p)
    while os.path.normpath(d) != os.path.normpath(os.path.dirname(root)) and os.path.isdir(d) and not os.listdir(d):
        os.rmdir(d); d = os.path.dirname(d)


def remove_skin(skins, st):
    dst = os.path.join(skins, SKIN_FOLDER)
    for rel, h in st['skin_files'].items(): _remove_skin_file(dst, rel, h)
    st['skin_files'] = {}
    say('  Skin folder removed.' if not os.path.exists(dst) else f'  Skin folder kept (it holds files Outlier didn\'t install): {dst}')


# ---------------------------------------------------------------- part 2: layout patches
def patcher():
    """the patch registry (imported late: it loads UnityPy)"""
    import engine, patches  # noqa: F401  (patches registers itself with engine)
    return engine


def faults(orig, out, log):
    """what FM could not run in the bundles just made"""
    import patches
    return patches.unsafe(orig, out, log)


def other_patchers(game):
    """names of other add-ons whose patched bundles are in the game now (their own records say so)"""
    found = []
    rec = os.path.join(find_skins(), 'ctrl27-ultrawide-backup', 'state.json')
    try:
        with open(rec) as f: patched = json.load(f).get('patched', {})
        lay = os.path.join(game, LAYOUT_SUBDIR)
        if any(os.path.exists(os.path.join(lay, b)) and sha(os.path.join(lay, b)) == h for b, h in patched.items()):
            found.append('ctrl27-ultrawide')
    except Exception:
        pass
    return found


def restore_bundle(lay, bdir, st, b):
    cur, src = os.path.join(lay, b), os.path.join(bdir, 'originals', b)
    if os.path.exists(cur) and st['patched'].get(b) == sha(cur) and os.path.exists(src):
        shutil.copyfile(src, cur); say(f'  {b}: original restored.')
    else:
        say(f'  {b}: not Outlier\'s version (the game updated it?); left as it is.')
    st['patched'].pop(b, None)


def install_layouts(game, bdir, st, aspect='21:9'):
    eng = patcher()
    lay = os.path.join(game, LAYOUT_SUBDIR); orig = os.path.join(bdir, 'originals'); os.makedirs(orig, exist_ok=True)
    targets = eng.bundles()
    for b in [b for b in st['patched'] if b not in targets]:         # patched by an earlier version, not by this one
        restore_bundle(lay, bdir, st, b)
    if not targets:
        say('  No layout patches in this version: FM\'s own layouts are used.'); return
    for b in targets:
        cur = os.path.join(lay, b)
        if not os.path.exists(cur): raise SystemExit(f'  Not found: {cur}')
        h = sha(cur)
        if st['patched'].get(b) == h and os.path.exists(os.path.join(orig, b)):
            say(f'  {b}: already patched; patching again from the backup.')
        else:                                                          # the game's file (new after a game update)
            shutil.copyfile(cur, os.path.join(orig, b)); st['originals'][b] = h; st['patched'].pop(b, None)
            say(f'  {b}: backed up.')
    save_state(bdir, st)
    out = tempfile.mkdtemp(prefix='outlier-')
    try:
        say('  Patching. This can take up to ten minutes; leave the window open...')
        written = eng.run(orig, out, log=lambda m: say('    ' + m), aspect=aspect)
        if faults(orig, out, log=lambda m: say('    ' + m)): raise SystemExit('  FM could not run these layouts, so none were installed.')
        for b in targets:
            if b in written:
                shutil.copyfile(os.path.join(out, b), os.path.join(lay, b)); st['patched'][b] = sha(os.path.join(lay, b))
            elif b in st['patched']:
                restore_bundle(lay, bdir, st, b)
        save_state(bdir, st)
        say(f'  Layout patches applied to {len(written)} file(s).')
    finally:
        shutil.rmtree(out, ignore_errors=True)


def remove_layouts(game, bdir, st):
    lay = os.path.join(game, LAYOUT_SUBDIR)
    if not st['patched']: say('  No patched layout files to restore.')
    for b in list(st['patched']): restore_bundle(lay, bdir, st, b)


# ---------------------------------------------------------------- part 3: load-time checksums
# The game's Addressables catalog (catalog.bin) holds a CRC for every asset bundle. A replaced bundle no longer matches it, so
# at every start FM reads the whole bundle to check it (some are over 100 MB), logs a CRC mismatch, and loads it anyway.
# Setting the CRC of each bundle Outlier replaced to 0 tells Unity not to check that bundle; every other bundle keeps its check.
def catalog_crc_offset(cat, bundle):
    """position of a bundle's CRC in catalog.bin (Addressables 2.x binary catalog), found from the bundle's file name"""
    key = ('\\StandaloneWindows64\\' + bundle).encode()
    hits = [m.start() for m in re.finditer(re.escape(key), cat)]
    if len(hits) != 1: return None
    start = cat.rfind(b'{UnityEngine.AddressableAssets.Addressables.RuntimePath}', 0, hits[0])
    if start < 4 or struct.unpack('<I', cat[start - 4:start])[0] != hits[0] + len(key) - start: return None
    ptr = struct.pack('<I', start)              # a string is referenced by the position of its text; its length comes before it
    found = []
    for m in re.finditer(re.escape(ptr), cat):
        off = m.start() - 24                    # the request options: ..., hash string, CRC, ..., bundle path
        if m.start() % 2 or off < 4: continue
        hs = struct.unpack('<I', cat[off - 4:off])[0]
        if 4 <= hs < len(cat) - 32 and struct.unpack('<I', cat[hs - 4:hs])[0] == 32 and re.fullmatch(rb'[0-9a-f]{32}', cat[hs:hs + 32]):
            found.append(off)
    return found[0] if len(found) == 1 else None


def install_catalog(game, bdir, st):
    path = os.path.join(game, CATALOG); orig = os.path.join(bdir, 'originals', 'catalog.bin')
    if not os.path.exists(path): say('  catalog.bin not found; load-time check left as it is.'); return
    cur = sha(path)
    ours = st.get('catalog') == cur and os.path.exists(orig)
    if not st['patched']:
        if ours: shutil.copyfile(orig, path); say('  catalog.bin restored (no patched files).')
        st.pop('catalog', None); st.pop('catalog_unchecked', None); return
    if not ours:                                 # the game's own catalog (new after a game update or Verify)
        os.makedirs(os.path.dirname(orig), exist_ok=True); shutil.copyfile(path, orig); st['catalog_original'] = cur
    with open(orig, 'rb') as f: cat = bytearray(f.read())
    done, missed = [], []
    for b in st['patched']:
        off = catalog_crc_offset(bytes(cat), b)
        if off is None: missed.append(b); continue
        cat[off:off + 4] = b'\0\0\0\0'; done.append(b)
    with open(path, 'wb') as f: f.write(bytes(cat))
    st['catalog'] = sha(path); st['catalog_unchecked'] = done
    say(f'  Load-time check skipped for the {len(done)} replaced file(s).')
    for b in missed: say(f'  {b}: not found in catalog.bin; FM will check it at each start (slower, harmless).')


def remove_catalog(game, bdir, st):
    path = os.path.join(game, CATALOG); orig = os.path.join(bdir, 'originals', 'catalog.bin')
    if os.path.exists(path) and st.get('catalog') == sha(path) and os.path.exists(orig):
        shutil.copyfile(orig, path); say('  catalog.bin restored.')
    elif st.get('catalog'):
        say('  catalog.bin has changed since Outlier wrote it (game update or Verify); left as it is.')
    st.pop('catalog', None); st.pop('catalog_unchecked', None)


# ---------------------------------------------------------------- FM version (WTS idea 4, 21 Dec 2026)
def fm_version(game):
    """FM's version as the game reports it (e.g. 27.2.1.2536568), or None when it can't be read"""
    try:
        import UnityPy
        env = UnityPy.load(os.path.join(game, GAME_SETTINGS))
        for o in env.objects:
            if o.type.name == 'PlayerSettings':
                v = o.read_typetree(check_read=False).get('bundleVersion')    # FM 27's PlayerSettings reads 4 bytes short
                if v: return str(v)
    except Exception:
        pass
    return None


def check_game(game, bdir, st, targets):
    """[] when this release was made for the game as it is; else what isn't (nothing is written either way).
    A file counts as FM's own when it is, or when it is Outlier's earlier patch of it and the backup is FM's own."""
    known = fmversions.KNOWN
    ver = fm_version(game)
    if ver not in known:
        return [f'FM reports version {ver or "(not readable)"}; this Outlier release is made for FM {", ".join(known)}.']
    want, off = known[ver], []
    def ours(path, recorded, backup):
        return recorded == sha(path) and os.path.exists(backup) and sha(backup) == want.get(os.path.basename(backup))
    for b in targets:
        cur = os.path.join(game, LAYOUT_SUBDIR, b)
        if not os.path.exists(cur): off.append(f'{b} is missing.'); continue
        if b not in want: off.append(f'{b} has no known original for FM {ver}.'); continue
        if sha(cur) != want[b] and not ours(cur, st['patched'].get(b), os.path.join(bdir, 'originals', b)):
            off.append(f'{b} is not FM {ver}\'s own file (a game update, Verify, or another add-on changed it).')
    cat = os.path.join(game, CATALOG)
    if targets and os.path.exists(cat) and 'catalog.bin' in want:
        if sha(cat) != want['catalog.bin'] and not ours(cat, st.get('catalog'), os.path.join(bdir, 'originals', 'catalog.bin')):
            off.append(f'catalog.bin is not FM {ver}\'s own file.')
    return off


# ---------------------------------------------------------------- main
def install(skins, game, aspect=None):
    aspect = aspect or chosen_aspect()
    if aspect not in variants.ASPECTS:      # before anything is written
        raise SystemExit(f'Unknown screen shape {aspect!r}: use {" or ".join(variants.ASPECTS)}.')
    bdir = os.path.join(skins, BACKUP_FOLDER)
    off = check_game(game, bdir, load_state(bdir), patcher().bundles())
    if off:                                 # before anything is written
        say('This Outlier release doesn\'t match your game:'); [say('  ' + o) for o in off]
        if '--any-fm-version' not in ARGS:
            if fm_version(game) in fmversions.KNOWN:
                raise SystemExit('Nothing was changed. Put FM\'s own files back first: in Steam, right-click Football Manager 27, then '
                                 'Properties > Installed Files > Verify integrity of game files. Then run this again.')
            raise SystemExit('Nothing was changed. Use the Outlier release made for your FM version (or Uninstall).')
        say('  --any-fm-version: installing anyway (untested on this game).')
    try:                                    # the plugin's files and its place, also before anything is written
        pack = package()
        if pack: loader.plan(game, load_state(bdir), pack)
    except loader.Stop as e:
        raise SystemExit(f'{e}\nNothing was changed.')
    os.makedirs(bdir, exist_ok=True); st = load_state(bdir)
    was = st.get('aspect')
    if was and was != aspect:               # e.g. the 21:9 installer run again after a game update on a 16:9 install
        say(f'Outlier is installed for a {was} screen. This puts in the {aspect} build instead.')
        if not ask(f'  Switch to {aspect}?', 'y'): return bdir
    say(f'Installing (for a {aspect} screen)...')
    others = other_patchers(game)
    if others and patcher().bundles():
        say(f'  {", ".join(others)} has patched files in the game. Outlier patches FM\'s untouched files.')
        say('  Uninstall it, or use Steam\'s "Verify integrity of game files", then run this again.')
        if not ask('  Patch on top of it anyway?', 'n'): return bdir
    st['aspect'] = aspect
    install_skin(skins, st, aspect); save_state(bdir, st)
    install_layouts(game, bdir, st, aspect); save_state(bdir, st)
    install_catalog(game, bdir, st); save_state(bdir, st)
    if pack: loader.install(game, st, pack, lambda: save_state(bdir, st), say)
    say(); say('Done. Start Football Manager 27 and choose Outlier in Preferences (the skin list is at the bottom).')
    if pack and st.get('loader'):
        say('The first start takes a few minutes and needs the internet: BepInEx prepares itself for the game, once.')
    return bdir


def uninstall(skins, game):
    bdir = os.path.join(skins, BACKUP_FOLDER); os.makedirs(bdir, exist_ok=True); st = load_state(bdir)
    say('Removing...')
    remove_skin(skins, st); save_state(bdir, st)
    remove_layouts(game, bdir, st); save_state(bdir, st)
    remove_catalog(game, bdir, st); save_state(bdir, st)
    loader.remove(game, bdir, st, lambda: save_state(bdir, st), say, ask); save_state(bdir, st)
    say(); say('Done. Outlier has been removed. FM falls back to its default skin.')
    return bdir


def main():
    say(f'{NAME} installer {VERSION}  https://github.com/iinatee/outlier-fm'); say()
    skins = find_skins()
    if not os.path.isdir(skins):
        say(f'FM27\'s skins folder wasn\'t found at:\n  {skins}')
        skins = ask_folder('the "skins" folder in Documents\\Sports Interactive\\Football Manager 27', os.path.isdir)
        if not skins: return
    game = find_game()
    if not game:
        say('Football Manager 27 wasn\'t found in your Steam libraries.')
        game = ask_folder('the Football Manager 27 game folder', lambda p: os.path.isdir(os.path.join(p, LAYOUT_SUBDIR)))
        if not game: return
    say(f'Skins: {skins}'); say(f'Game:  {game}'); say()

    if '--install' in ARGS: choice = '1'
    elif '--uninstall' in ARGS: choice = '2'
    else:
        say('1  Install or update'); say('2  Uninstall'); say('3  Quit')
        choice = input('Choose 1, 2 or 3: ').strip()
    if choice not in ('1', '2'): return

    while fm_running():
        if '--yes' in ARGS: say('Football Manager is running. Close it and run this again.'); return
        say('Football Manager is running. Close it, then press Enter.'); input()

    try:
        bdir = install(skins, game) if choice == '1' else uninstall(skins, game)
        say(f'Backups and a record of this install: {bdir}')
    except PermissionError as e:
        say(f'\nWindows refused to write a file:\n  {e.filename}\nRight-click the installer and choose "Run as administrator", then try again.')
    except SystemExit as e:
        say(str(e))


def selftest():
    import UnityPy
    eng = patcher()
    files = skin_files(skin_source())
    for need in ('skin.json', 'main.uss', 'styles/theme.uss'):
        assert need in files, f'{need} missing from the packaged skin'
    with open(os.path.join(skin_source(), 'skin.json')) as f: assert json.load(f)['Name'] == NAME
    assert sorted(variants.skin(skin_source(), '21:9')) == files, 'the 21:9 skin is not the packaged folder'
    shapes = {a: len(variants.skin(skin_source(), a)) for a in variants.ASPECTS}       # raises if an edit can't apply
    for v, files_ in fmversions.KNOWN.items():
        assert set(eng.bundles()) <= set(files_), f'fmversions.py has no original for a patched bundle on FM {v}'
    say(f'selftest ok: {NAME} {VERSION}, UnityPy {UnityPy.__version__}, {len(files)} skin files, {len(eng.PATCHES)} patches, '
        f'installs for {chosen_aspect()} (skin files per shape: {shapes}), FM {", ".join(fmversions.KNOWN)}')


if __name__ == '__main__':
    if '--selftest' in ARGS:
        selftest(); sys.exit(0)
    try:
        main()
    except Exception as e:
        say(f'\nSomething went wrong: {e!r}')
    if '--yes' not in ARGS:
        input('\nPress Enter to close.')
