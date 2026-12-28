"""The plugin's part of the installer on a stand-in game folder: BepInEx put in, used where it is, or refused."""
import io, json, os, sys, zipfile

import pytest

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path[:0] = [ROOT, os.path.join(ROOT, 'tools'), os.path.dirname(os.path.abspath(__file__))]
import installer as I
import loader as L
import pack_release
from test_installer import A, B, fm, snapshot  # noqa: F401  (fm: the stand-in game)

CORE = 'P\0r\0o\0d\0u\0c\0t\0V\0e\0r\0s\0i\0o\0n\0\0\0\0\0'.encode()
def core(v): return b'MZ' + CORE + v.encode('utf-16-le') + b'\0\0'
INI = b'[General]\r\ntarget_assembly = BepInEx\\core\\BepInEx.Unity.IL2CPP.dll\r\n'
LOADER = {'winhttp.dll': b'doorstop', 'doorstop_config.ini': INI, 'dotnet/coreclr.dll': b'clr',
          'BepInEx/core/BepInEx.Unity.IL2CPP.dll': b'il2cpp', 'BepInEx/core/BepInEx.Core.dll': core('6.0.0-be.791+abc')}
DLL = b'fm.outlier\x07Outlier\x06' + I.VERSION.encode() + b'\0'


@pytest.fixture
def files(tmp_path, monkeypatch, fm):
    """the download's folder, made by the tool that makes the real one"""
    exe, dll, bep = tmp_path / 'i.exe', tmp_path / 'Outlier.dll', tmp_path / 'b.zip'
    exe.write_bytes(b'exe'); dll.write_bytes(DLL)
    with zipfile.ZipFile(bep, 'w') as z:
        for n, d in LOADER.items(): z.writestr(n, d)
    path = pack_release.pack(str(exe), str(dll), str(bep), str(tmp_path), L.sha(bep.read_bytes()))
    with zipfile.ZipFile(path) as z: z.extractall(tmp_path / 'download')
    folder = tmp_path / 'download' / L.FILES
    monkeypatch.setattr(I, 'ARGS', ['--yes', '--skins-dir', fm.skins, '--files', str(folder)])
    return folder


def put(game, items):
    for rel, data in items.items():
        p = L.at(game, rel); os.makedirs(os.path.dirname(p), exist_ok=True)
        with open(p, 'wb') as f: f.write(data)


def state(fm): return I.load_state(os.path.join(fm.skins, I.BACKUP_FOLDER))


def refused(fm, text):
    before = snapshot(fm)
    with pytest.raises(SystemExit) as e: I.install(fm.skins, fm.game)
    assert text in str(e.value) and 'Nothing was changed' in str(e.value)
    assert snapshot(fm) == before


def test_put_in_and_taken_out_leaves_the_game_as_it_was(fm, files):
    before = {k: v for k, v in snapshot(fm).items() if k.startswith(fm.game)}
    I.install(fm.skins, fm.game)
    for rel, data in LOADER.items(): assert L.read(L.at(fm.game, rel)) == data
    assert L.read(L.at(fm.game, 'BepInEx/plugins/Outlier/Outlier.dll')) == DLL
    put(fm.game, {'BepInEx/interop/x.dll': b'made', 'BepInEx/cache/c': b'made', 'BepInEx/LogOutput.log': b'log'})     # FM ran
    I.uninstall(fm.skins, fm.game)
    assert {k: v for k, v in snapshot(fm).items() if k.startswith(fm.game)} == before
    assert not os.path.exists(os.path.join(fm.game, 'BepInEx')) and not os.path.exists(os.path.join(fm.game, 'dotnet'))


def test_settings_stay_after_uninstall(fm, files):
    I.install(fm.skins, fm.game)
    put(fm.game, {'BepInEx/config/outlier.cfg': b'mine'})
    I.uninstall(fm.skins, fm.game)
    assert L.read(L.at(fm.game, 'BepInEx/config/outlier.cfg')) == b'mine'


def test_a_loader_elsewhere_is_used_and_kept(fm, files):
    """Nathan's PC: doorstop_config.ini points at backup\\BepInEx"""
    there = {('backup/' + n if '/' in n else n): d for n, d in LOADER.items()}
    there['doorstop_config.ini'] = INI.replace(b'BepInEx\\core', b'backup\\BepInEx\\core')
    put(fm.game, {**there, 'backup/BepInEx/plugins/Outlier/Outlier.dll': b'fm.outlier older'})
    I.install(fm.skins, fm.game)
    assert L.read(L.at(fm.game, 'backup/BepInEx/plugins/Outlier/Outlier.dll')) == DLL
    assert not os.path.exists(os.path.join(fm.game, 'BepInEx')) and 'loader' not in state(fm)
    I.uninstall(fm.skins, fm.game)
    assert not os.path.exists(L.at(fm.game, 'backup/BepInEx/plugins/Outlier/Outlier.dll'))
    for rel, data in there.items(): assert L.read(L.at(fm.game, rel)) == data


def test_installed_again_replaces_only_its_own(fm, files):
    I.install(fm.skins, fm.game); first = snapshot(fm)
    I.install(fm.skins, fm.game)
    assert {k: v for k, v in snapshot(fm).items() if 'state.json' not in k} == {k: v for k, v in first.items() if 'state.json' not in k}


def test_other_plugins_keep_the_loader(fm, files):
    I.install(fm.skins, fm.game)
    put(fm.game, {'BepInEx/plugins/Other.dll': b'other'})
    I.uninstall(fm.skins, fm.game)
    assert os.path.exists(L.at(fm.game, 'winhttp.dll')) and os.path.exists(L.at(fm.game, 'BepInEx/plugins/Other.dll'))
    assert not os.path.exists(L.at(fm.game, 'BepInEx/plugins/Outlier'))
    os.remove(L.at(fm.game, 'BepInEx/plugins/Other.dll'))
    I.uninstall(fm.skins, fm.game)                                      # the record of the loader was kept
    assert not os.path.exists(L.at(fm.game, 'winhttp.dll'))


def test_another_version_of_the_loader_is_refused(fm, files):
    put(fm.game, {**LOADER, 'BepInEx/core/BepInEx.Core.dll': core('6.0.0-be.700')})
    refused(fm, '6.0.0-be.700')


def test_another_add_ons_winhttp_is_refused(fm, files):
    put(fm.game, {'winhttp.dll': b'someone else'})
    refused(fm, 'winhttp.dll')


def test_files_in_the_way_are_refused(fm, files):
    put(fm.game, {'dotnet/coreclr.dll': b'someone else'})
    refused(fm, 'dotnet/coreclr.dll')


OLD = b'fm.outlier an older one'


def test_older_copies_of_the_plugin_are_replaced(fm, files):
    put(fm.game, {**LOADER, 'BepInEx/plugins/Outlier.dll': OLD, 'BepInEx/plugins/Outlier/Outlier.dll': OLD, 'BepInEx/plugins/x/Outlier.dll': b'not ours'})
    I.install(fm.skins, fm.game)
    assert not os.path.exists(L.at(fm.game, 'BepInEx/plugins/Outlier.dll'))
    assert L.read(L.at(fm.game, 'BepInEx/plugins/Outlier/Outlier.dll')) == DLL
    assert L.read(L.at(fm.game, 'BepInEx/plugins/x/Outlier.dll')) == b'not ours'


BYHAND = {**{('backup/' + n if '/' in n else n): d for n, d in LOADER.items()},
          'doorstop_config.ini': INI.replace(b'BepInEx\\core', b'backup\\BepInEx\\core'),
          'backup/BepInEx/plugins/Outlier/Outlier.dll': OLD, 'backup/BepInEx/plugins/OutlierProbe/Outlier.Probe.dll': b'probe',
          'backup/BepInEx/config/outlier.cfg': b'mine', 'backup/BepInEx/config/outlier-bookmarks.txt': b'marks',
          'backup/BepInEx/config/BepInEx.cfg': b'theirs'}


def test_a_plugin_put_in_by_hand_is_uninstalled(fm, files):
    put(fm.game, BYHAND)
    I.uninstall(fm.skins, fm.game)                                      # --yes: the loader is kept
    assert not os.path.exists(L.at(fm.game, 'backup/BepInEx/plugins/Outlier'))
    for rel, data in BYHAND.items():
        if not rel.endswith('/Outlier.dll'): assert L.read(L.at(fm.game, rel)) == data


def test_an_old_loader_switched_off_then_a_new_install_keeps_the_settings(fm, files, monkeypatch):
    put(fm.game, BYHAND)
    monkeypatch.setattr(I, 'ask', lambda q, default='y': True)
    I.uninstall(fm.skins, fm.game)
    for n in L.STARTERS:
        assert not os.path.exists(L.at(fm.game, n))
        assert L.read(os.path.join(fm.skins, I.BACKUP_FOLDER, L.BEFORE, n)) == BYHAND[n]
    I.install(fm.skins, fm.game)
    assert L.read(L.at(fm.game, 'doorstop_config.ini')) == INI and L.read(L.at(fm.game, 'BepInEx/plugins/Outlier/Outlier.dll')) == DLL
    assert L.read(L.at(fm.game, 'BepInEx/config/outlier.cfg')) == b'mine' and L.read(L.at(fm.game, 'BepInEx/config/outlier-bookmarks.txt')) == b'marks'
    assert not os.path.exists(L.at(fm.game, 'BepInEx/config/BepInEx.cfg'))
    for rel, data in BYHAND.items():                                    # the old folder is as it was, but for the plugin
        if rel.startswith('backup/') and not rel.endswith('/Outlier.dll'): assert L.read(L.at(fm.game, rel)) == data


def test_a_loader_others_use_is_never_switched_off(fm, files, monkeypatch):
    put(fm.game, {**BYHAND, 'backup/BepInEx/plugins/Other.dll': b'other'})
    monkeypatch.setattr(I, 'ask', lambda q, default='y': pytest.fail('asked'))
    I.uninstall(fm.skins, fm.game)
    assert os.path.exists(L.at(fm.game, 'winhttp.dll'))


def steam_verify(fm):
    """what Steam's file check does: FM's own files as they were, everything added left alone"""
    for n in (A, B): (fm.lay / n).write_bytes(b'original ' + n.encode())
    (fm.lay.parent / 'catalog.bin').write_bytes(fm.cat)


def test_steams_file_check_then_update_and_uninstall(fm, files):
    before = {k: v for k, v in snapshot(fm).items() if k.startswith(fm.game)}
    I.install(fm.skins, fm.game); done = {k: v for k, v in snapshot(fm).items() if 'state.json' not in k}
    steam_verify(fm); I.install(fm.skins, fm.game)
    assert {k: v for k, v in snapshot(fm).items() if 'state.json' not in k} == done
    steam_verify(fm); I.uninstall(fm.skins, fm.game)
    assert {k: v for k, v in snapshot(fm).items() if k.startswith(fm.game)} == before


def test_changed_files_point_to_steams_check(fm, files):
    (fm.lay / A).write_bytes(b'another add-on')
    refused(fm, 'Verify integrity')
    steam_verify(fm); I.install(fm.skins, fm.game)


def test_run_from_inside_the_zip_is_refused(fm, files):
    os.remove(files / 'Outlier.dll')
    refused(fm, 'Extract the whole zip')


def test_a_damaged_or_mixed_download_is_refused(fm, files):
    (files / 'Outlier.dll').write_bytes(b'cut short')
    refused(fm, 'damaged')
    about = json.loads((files / 'release.json').read_text()); about['version'] = '0.1.0'
    (files / 'release.json').write_text(json.dumps(about))
    refused(fm, 'empty folder')


def test_only_the_matching_plugin_is_packed(tmp_path):
    (tmp_path / 'p.dll').write_bytes(b'\x07Outlier\x060.0.1\0'); (tmp_path / 'b.zip').write_bytes(b'zip')
    with pytest.raises(SystemExit) as e:
        pack_release.pack('', str(tmp_path / 'p.dll'), str(tmp_path / 'b.zip'), str(tmp_path), L.sha(b'zip'))
    assert '0.0.1' in str(e.value)
    with pytest.raises(SystemExit): pack_release.pack('', str(tmp_path / 'p.dll'), str(tmp_path / 'b.zip'), str(tmp_path))
