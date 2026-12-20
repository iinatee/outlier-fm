"""Install / update / uninstall on a fake FM folder. Bundles are stand-in bytes; the patcher is replaced by a fake one."""
import hashlib, os, struct, sys, types

import pytest

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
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
    monkeypatch.setattr(I, 'ARGS', ['--yes', '--skins-dir', str(skins)])
    return types.SimpleNamespace(skins=str(skins), game=str(game), lay=lay, cat=cat, crc_at=crc_at, targets=targets, aspects=aspects)


def crc(game, at): return struct.unpack('<I', open(os.path.join(game, I.CATALOG), 'rb').read()[at:at + 4])[0]


def test_catalog_offsets_found():
    cat, crc_at = make_catalog([A, B])
    for n in (A, B): assert I.catalog_crc_offset(cat, n) == crc_at[n]
    assert I.catalog_crc_offset(cat, 'missing.bundle') is None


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
