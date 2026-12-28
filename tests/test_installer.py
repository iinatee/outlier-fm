"""Install / update / uninstall on a fake FM folder. Bundles are stand-in bytes; the patcher is replaced by a fake one."""
import hashlib, os, re, struct, sys, types

import pytest

sys.path.insert(0, os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), 'builder'))
import installer as I

A, B = 'ui-tableviews_assets_all.bundle', 'ui-tileslayouts_assets_all.bundle'
RT = b'{UnityEngine.AddressableAssets.Addressables.RuntimePath}'


def make_catalog(names):
    """bytes laid out like Addressables 2.x catalog.bin as far as catalog_crc_offset reads it; every CRC is 0xAABBCCDD"""
    cat = bytearray(b'\x00' * 16)
    def string(b):
        cat.extend(struct.pack('<I', len(b))); pos = len(cat); cat.extend(b)
        while len(cat) % 4: cat.append(0)
        return pos
    recs = {}
    for n in names:
        hs = string(hashlib.md5(n.encode()).hexdigest().encode())
        ps = string(RT + b'\\StandaloneWindows64\\' + n.encode())
        recs[n] = (hs, ps)
    crc_at = {}
    for n, (hs, ps) in recs.items():
        cat.extend(struct.pack('<I', hs)); crc_at[n] = len(cat)
        cat.extend(struct.pack('<I', 0xAABBCCDD)); cat.extend(b'\x11' * 20); cat.extend(struct.pack('<I', ps))
    return bytes(cat), crc_at


def sha(p): return I.sha(p)


REAL_PATCHER, REAL_FAULTS = I.patcher, I.faults


@pytest.fixture
def fm(tmp_path, monkeypatch):
    skins = tmp_path / 'skins'; skins.mkdir()
    game = tmp_path / 'game'; lay = game / I.LAYOUT_SUBDIR; lay.mkdir(parents=True)
    for n in (A, B, 'other.bundle'): (lay / n).write_bytes(b'original ' + n.encode())
    cat, crc_at = make_catalog([A, B, 'other.bundle'])
    (game / I.CATALOG).write_bytes(cat)
    targets = [A, B]; aspects = []
    def run(src, out, log=print, aspect='21:9'):
        aspects.append(aspect)
        written = []
        for b in targets:
            data = open(os.path.join(src, b), 'rb').read()
            open(os.path.join(out, b), 'wb').write(data + b' +patched'); written.append(b)
        return written
    fake = types.SimpleNamespace(bundles=lambda: list(targets), run=run, PATCHES=[])
    monkeypatch.setattr(I, 'patcher', lambda: fake)
    monkeypatch.setattr(I, 'faults', lambda orig, out, log: [])
    monkeypatch.setattr(I, 'ARGS', ['--yes', '--skin-only', '--skins-dir', str(skins)])      # the plugin: test_loader.py
    # the fake game is FM 'TEST', whose own files are the stand-ins above
    version = ['TEST']
    known = {'TEST': {n: sha(lay / n) for n in (A, B, 'other.bundle')}}
    known['TEST']['catalog.bin'] = sha(game / I.CATALOG)
    monkeypatch.setattr(I.fmversions, 'KNOWN', known)
    monkeypatch.setattr(I, 'fm_version', lambda g: version[0])
    return types.SimpleNamespace(skins=str(skins), game=str(game), lay=lay, cat=cat, crc_at=crc_at, targets=targets, aspects=aspects,
                                 version=version, known=known, eng=fake)


def crc(game, at): return struct.unpack('<I', open(os.path.join(game, I.CATALOG), 'rb').read()[at:at + 4])[0]


def test_catalog_offsets_found():
    cat, crc_at = make_catalog([A, B])
    for n in (A, B): assert I.catalog_crc_offset(cat, n) == crc_at[n]
    assert I.catalog_crc_offset(cat, 'missing.bundle') is None


def test_the_real_patcher_has_all_the_installer_asks_of_it():
    """the tests above use a stand-in, which hid that 0.10.23's installer asked for a check that wasn't there: no install could finish"""
    import re
    import patches
    code = open(I.__file__, encoding='utf-8').read()
    asked = set(re.findall(r'\beng\.(\w+)', code)) | set(re.findall(r'patcher\(\)\.(\w+)', code))
    assert {'bundles', 'run'} <= asked
    eng = REAL_PATCHER()
    for name in asked: assert hasattr(eng, name), name
    for name in set(re.findall(r'\bpatches\.(\w+)\(', code)): assert hasattr(patches, name), name


def test_the_check_before_an_install_is_the_builds_own(tmp_path, monkeypatch):
    import bindings
    seen = []
    monkeypatch.setattr(bindings, 'check', lambda orig, out, log: seen.append((orig, out)) or ['a fault'])
    assert REAL_FAULTS('a', 'b', print) == ['a fault'] and seen == [('a', 'b')]


def test_layouts_fm_could_not_run_are_never_installed(fm, monkeypatch):
    before = {n: sha(fm.lay / n) for n in os.listdir(fm.lay)}
    monkeypatch.setattr(I, 'faults', lambda orig, out, log: ['a fault'])
    with pytest.raises(SystemExit, match='could not run'): I.install(fm.skins, fm.game)
    assert {n: sha(fm.lay / n) for n in os.listdir(fm.lay)} == before


def test_install_then_uninstall_restores_everything(fm):
    before = {n: sha(fm.lay / n) for n in os.listdir(fm.lay)}; cat_before = sha(os.path.join(fm.game, I.CATALOG))
    I.install(fm.skins, fm.game)
    skin = os.path.join(fm.skins, 'outlier')
    for f in ('skin.json', 'main.uss', 'styles/theme.uss'): assert os.path.exists(os.path.join(skin, f))
    assert (fm.lay / A).read_bytes().endswith(b'+patched') and (fm.lay / B).read_bytes().endswith(b'+patched')
    assert (fm.lay / 'other.bundle').read_bytes() == b'original other.bundle'
    assert crc(fm.game, fm.crc_at[A]) == 0 and crc(fm.game, fm.crc_at[B]) == 0
    assert crc(fm.game, fm.crc_at['other.bundle']) == 0xAABBCCDD          # only Outlier's bundles lose their check
    st = I.load_state(os.path.join(fm.skins, 'outlier-backup'))
    assert set(st['patched']) == {A, B} and st['originals'][A] == before[A]

    I.uninstall(fm.skins, fm.game)
    assert not os.path.exists(skin)
    assert {n: sha(fm.lay / n) for n in os.listdir(fm.lay)} == before
    assert sha(os.path.join(fm.game, I.CATALOG)) == cat_before


def test_reinstall_patches_from_backup_not_twice(fm):
    I.install(fm.skins, fm.game); I.install(fm.skins, fm.game)
    assert (fm.lay / A).read_bytes() == b'original ' + A.encode() + b' +patched'


def test_game_update_is_backed_up_and_patched(fm):
    I.install(fm.skins, fm.game)
    (fm.lay / A).write_bytes(b'updated A')                                  # FM update replaced the bundle and catalog
    cat2, crc2 = make_catalog([A, B, 'other.bundle', 'new.bundle']); (fm.lay.parent / 'catalog.bin').write_bytes(cat2)
    # an Outlier release made for the new build (WTS idea 4: an older one refuses it, see the next test)
    fm.version[0] = 'TEST2'
    fm.known['TEST2'] = dict(fm.known['TEST'], **{A: sha(fm.lay / A), 'catalog.bin': sha(os.path.join(fm.game, I.CATALOG))})
    I.install(fm.skins, fm.game)
    assert (fm.lay / A).read_bytes() == b'updated A +patched'
    assert crc(fm.game, crc2[A]) == 0 and crc(fm.game, crc2['new.bundle']) == 0xAABBCCDD
    I.uninstall(fm.skins, fm.game)
    assert (fm.lay / A).read_bytes() == b'updated A'
    assert open(os.path.join(fm.game, I.CATALOG), 'rb').read() == cat2


def test_uninstall_leaves_files_it_did_not_write(fm):
    I.install(fm.skins, fm.game)
    (fm.lay / A).write_bytes(b'verified by steam')
    open(os.path.join(fm.skins, 'outlier', 'mine.uss'), 'w').write('/* user file */')
    I.uninstall(fm.skins, fm.game)
    assert (fm.lay / A).read_bytes() == b'verified by steam'
    assert os.path.exists(os.path.join(fm.skins, 'outlier', 'mine.uss'))


def test_no_patches_installs_skin_only(fm):
    fm.targets.clear()
    cat_before = open(os.path.join(fm.game, I.CATALOG), 'rb').read()
    I.install(fm.skins, fm.game)
    assert os.path.exists(os.path.join(fm.skins, 'outlier', 'skin.json'))
    assert (fm.lay / A).read_bytes() == b'original ' + A.encode()
    assert open(os.path.join(fm.game, I.CATALOG), 'rb').read() == cat_before


def test_dropping_a_patch_restores_its_bundle(fm):
    I.install(fm.skins, fm.game)
    fm.targets.remove(B)
    I.install(fm.skins, fm.game)
    assert (fm.lay / B).read_bytes() == b'original ' + B.encode()
    assert crc(fm.game, fm.crc_at[B]) == 0xAABBCCDD and crc(fm.game, fm.crc_at[A]) == 0


def test_switch_shape_and_back(fm, tmp_path, monkeypatch):
    import variants as V
    over = tmp_path / 'variants' / '16x9' / 'assets'; over.mkdir(parents=True)
    (over / 'only-16x9.png').write_bytes(b'16:9 picture')
    real = V.skin
    monkeypatch.setattr(I.variants, 'skin', lambda base, aspect: real(base, aspect, overlays=str(tmp_path / 'variants')))
    before = {n: sha(fm.lay / n) for n in os.listdir(fm.lay)}
    skin = os.path.join(fm.skins, 'outlier'); bdir = os.path.join(fm.skins, 'outlier-backup')

    I.install(fm.skins, fm.game, aspect='16:9')
    st = I.load_state(bdir)
    assert st['aspect'] == '16:9' and fm.aspects[-1] == '16:9'
    assert open(os.path.join(skin, 'assets', 'only-16x9.png'), 'rb').read() == b'16:9 picture'
    for rel, h in st['skin_files'].items(): assert sha(os.path.join(skin, *rel.split('/'))) == h
    assert (fm.lay / A).read_bytes() == b'original ' + A.encode() + b' +patched'      # from the backup, once

    I.install(fm.skins, fm.game, aspect='21:9')
    st = I.load_state(bdir)
    assert st['aspect'] == '21:9' and fm.aspects[-1] == '21:9'
    assert not os.path.exists(os.path.join(skin, 'assets', 'only-16x9.png'))           # a 16:9-only file goes
    assert 'assets/only-16x9.png' not in st['skin_files']
    assert (fm.lay / A).read_bytes() == b'original ' + A.encode() + b' +patched'

    I.uninstall(fm.skins, fm.game)
    assert not os.path.exists(skin)
    assert {n: sha(fm.lay / n) for n in os.listdir(fm.lay)} == before


def test_aspect_comes_from_the_option_then_the_package(monkeypatch, tmp_path):
    monkeypatch.setattr(I, 'ARGS', ['--aspect', '16:9'])
    assert I.chosen_aspect() == '16:9'
    monkeypatch.setattr(I, 'ARGS', [])
    monkeypatch.setattr(I, 'here', lambda *p: os.path.join(str(tmp_path), *p))
    assert I.chosen_aspect() == '21:9'                                                  # nothing packaged
    (tmp_path / 'variant.json').write_text('{"aspect": "16:9"}')
    assert I.chosen_aspect() == '16:9'
    monkeypatch.setattr(I, 'ARGS', ['--aspect', '4:3'])
    with pytest.raises(SystemExit):
        I.chosen_aspect()


def test_a_shape_switch_is_asked_first(fm, monkeypatch):
    """the other shape's installer run on an install (say after a game update) asks before switching (review)"""
    I.install(fm.skins, fm.game, aspect='21:9')
    asked = []
    monkeypatch.setattr(I, 'ask', lambda q, d='y': asked.append(q) or False)
    I.install(fm.skins, fm.game, aspect='16:9')
    assert asked and '16:9' in asked[0]
    assert I.load_state(os.path.join(fm.skins, 'outlier-backup'))['aspect'] == '21:9'


def test_an_unknown_shape_is_refused_before_anything_is_written(fm):
    with pytest.raises(SystemExit):
        I.install(fm.skins, fm.game, aspect='4:3')
    assert not os.path.exists(os.path.join(fm.skins, 'outlier-backup'))


# ---- FM version check (WTS idea 4, 21 Dec 2026) ----
def snapshot(fm):
    files = {}
    for root in (fm.skins, fm.game):
        for d, _, fs in os.walk(root):
            for f in fs: files[os.path.join(d, f)] = sha(os.path.join(d, f))
    return files


def test_an_unknown_fm_version_is_refused_before_anything_is_written(fm):
    fm.version[0] = '27.9.9.1'
    before = snapshot(fm)
    with pytest.raises(SystemExit) as e:
        I.install(fm.skins, fm.game)
    assert 'Nothing was changed' in str(e.value)
    assert snapshot(fm) == before and not os.path.exists(os.path.join(fm.skins, 'outlier-backup'))


def test_an_unreadable_version_is_refused(fm):
    fm.version[0] = None
    with pytest.raises(SystemExit):
        I.install(fm.skins, fm.game)
    assert not os.path.exists(os.path.join(fm.skins, 'outlier'))


def test_a_game_update_on_the_same_version_number_is_refused(fm, capsys):
    """Steam replaced a bundle (or another add-on patched it): the file is named and nothing is written"""
    I.install(fm.skins, fm.game)
    (fm.lay / A).write_bytes(b'updated A')
    cat2, _ = make_catalog([A, B, 'other.bundle', 'new.bundle']); (fm.lay.parent / 'catalog.bin').write_bytes(cat2)
    before = snapshot(fm)
    capsys.readouterr()
    with pytest.raises(SystemExit):
        I.install(fm.skins, fm.game)
    out = capsys.readouterr().out
    assert A in out and 'catalog.bin' in out and B not in out             # B is still Outlier's patch of FM's own file
    assert snapshot(fm) == before


def test_an_earlier_install_is_updated_on_a_known_version(fm):
    """the files in the game are Outlier's own patches: their backups are FM's originals, so an update goes ahead"""
    I.install(fm.skins, fm.game)
    assert I.check_game(fm.game, os.path.join(fm.skins, 'outlier-backup'),
                        I.load_state(os.path.join(fm.skins, 'outlier-backup')), [A, B]) == []
    I.install(fm.skins, fm.game)
    assert (fm.lay / A).read_bytes() == b'original ' + A.encode() + b' +patched'


def test_a_changed_backup_is_not_trusted(fm):
    I.install(fm.skins, fm.game)
    open(os.path.join(fm.skins, 'outlier-backup', 'originals', B), 'wb').write(b'something else')
    off = I.check_game(fm.game, os.path.join(fm.skins, 'outlier-backup'),
                       I.load_state(os.path.join(fm.skins, 'outlier-backup')), [A, B])
    assert len(off) == 1 and B in off[0]


def test_any_fm_version_installs_anyway(fm, monkeypatch):
    fm.version[0] = '27.9.9.1'
    monkeypatch.setattr(I, 'ARGS', I.ARGS + ['--any-fm-version'])
    I.install(fm.skins, fm.game)
    assert (fm.lay / A).read_bytes().endswith(b'+patched')


def test_uninstall_needs_no_known_version(fm):
    I.install(fm.skins, fm.game)
    fm.version[0] = '27.9.9.1'
    I.uninstall(fm.skins, fm.game)
    assert (fm.lay / A).read_bytes() == b'original ' + A.encode()


def test_the_plugin_knows_the_same_fm_versions():
    import fmversions, re
    src = open(os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), 'plugin', 'Outlier', 'Settings.cs')).read()
    m = re.search(r'KnownFm\s*=\s*\{([^}]*)\}', src)
    assert m and sorted(re.findall(r'"([^"]+)"', m.group(1))) == sorted(fmversions.KNOWN)


def test_known_versions_cover_every_patched_bundle():
    import engine, patches, fmversions  # noqa: F401
    for v, files in fmversions.KNOWN.items():
        assert set(engine.bundles()) <= set(files), v
        assert 'catalog.bin' in files
        for h in files.values(): assert re.fullmatch(r'[0-9a-f]{64}', h)
