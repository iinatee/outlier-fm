"""The argument builders must stay byte-exact with FM's encoding (values checked against ctrl27-ultrawide's builders)."""
import os, sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), 'builder'))
import engine as E
import patches  # noqa: F401  (registers patches; must import cleanly)

FIXTURE = {
    'string_list_arg': (
        '012f0000002653492e56697375616c536372697074696e672e537472696e674c69737456697375616c4172670201016101026262'),
    'path_vf_arg': (
        '4c0000003e53492e56697375616c536372697074696e672e47656e6572696356697375616c41726760315b53492e42696e6461626c652e42696e64696e67506174685d010b7465616d2e4973436c7562'),
    'asset_arg': (
        '500000002a53492e56697375616c536372697074696e672e41737365745265666572656e636556697375616c41726720396134653432653165336134623330346639333161303936393635393064613001000100'),
    'text_args': (
        '02260000002253492e56697375616c536372697074696e672e537472696e6756697375616c4172670101784f0000004453492e56697375616c536372697074696e672e5374727563744c69737456697375616c41726760315b53492e42696e6461626c652e5472616e736c6174696f6e4172675d01010161010131010000'),
    'range_bar_args': (
        '02250000002353492e56697375616c536372697074696e672e426f6f6c65616e56697375616c417267014c0000004153492e56697375616c536372697074696e672e5374727563744c69737456697375616c41726760315b53492e42696e6461626c652e42696e64696e67506174685d03010161010162010163'),
    'compare_args': (
        '04640000005f53492e56697375616c536372697074696e672e456e756d56697375616c41726760315b53492e56697375616c536372697074696e672e47656e6572616c56697375616c46756e6374696f6e2b436f6d70617269736f6e4f70657261746f725d04000000210000001f53492e42696e6461626c652e42696e64696e674b657956697375616c41726700420000003e53492e56697375616c536372697074696e672e47656e6572696356697375616c41726760315b53492e42696e6461626c652e42696e64696e67506174685d010161420000003e53492e56697375616c536372697074696e672e47656e6572696356697375616c41726760315b53492e42696e6461626c652e42696e64696e67506174685d010162'),
    'int_class_args': (
        '07420000003e53492e56697375616c536372697074696e672e47656e6572696356697375616c41726760315b53492e42696e6461626c652e42696e64696e67506174685d010170640000005f53492e56697375616c536372697074696e672e456e756d56697375616c41726760315b53492e56697375616c536372697074696e672e47656e6572616c56697375616c46756e6374696f6e2b436f6d70617269736f6e4f70657261746f725d02000000260000002153492e56697375616c536372697074696e672e496e74333256697375616c41726703000000260000002253492e56697375616c536372697074696e672e537472696e6756697375616c417267010178260000002253492e56697375616c536372697074696e672e537472696e6756697375616c417267010179250000002353492e56697375616c536372697074696e672e426f6f6c65616e56697375616c41726701250000002353492e56697375616c536372697074696e672e426f6f6c65616e56697375616c41726700'),
    'retarget': (
        '04640000005f53492e56697375616c536372697074696e672e456e756d56697375616c41726760315b53492e56697375616c536372697074696e672e47656e6572616c56697375616c46756e6374696f6e2b436f6d70617269736f6e4f70657261746f725d04000000210000001f53492e42696e6461626c652e42696e64696e674b657956697375616c41726700420000003e53492e56697375616c536372697074696e672e47656e6572696356697375616c41726760315b53492e42696e6461626c652e42696e64696e67506174685d010161450000003e53492e56697375616c536372697074696e672e47656e6572696356697375616c41726760315b53492e42696e6461626c652e42696e64696e67506174685d01047a7a2e79'),
}


def test_builders_match_fm_encoding():
    got = {
        'string_list_arg': E.string_list_arg(['a', 'bb']).hex(),
        'path_vf_arg': E.path_vf_arg('team.IsClub').hex(),
        'asset_arg': E.asset_arg('9a4e42e1e3a4b304f931a09696590da0').hex(),
        'text_args': E.text_args('x', ('a',)).hex(),
        'range_bar_args': E.range_bar_args(True, 'a', 'b', 'c').hex(),
        'compare_args': E.compare_args('a', 'b').hex(),
        'int_class_args': E.int_class_args('p', 2, 3, 'x', 'y').hex(),
        'retarget': E.retarget(E.compare_args('a', 'b'), 'zz.y').hex(),
    }
    assert got == FIXTURE


def test_registry_lists_bundles_in_order():
    fake = [(E.GLOBAL, 'x', None), (E.GAMEWORLD, 'y', None), (E.GLOBAL, 'z', None)]
    assert E.bundles(fake) == [E.GLOBAL, E.GAMEWORLD]


def test_run_rejects_unknown_aspect(tmp_path):
    import pytest
    out = tmp_path / 'out'
    with pytest.raises(ValueError):
        E.run(str(tmp_path), str(out), log=lambda m: None, aspect='4:3')
    assert not out.exists()          # refused before anything was written


def test_the_command_line_takes_the_shape_anywhere(monkeypatch):
    import pytest
    got = []
    monkeypatch.setattr(patches, 'run', lambda src, out, aspect: got.append((src, out, aspect)) or [])
    monkeypatch.setattr(patches, 'unsafe', lambda orig, out: [])
    for argv in (['patch', 'a', 'b', '--aspect', '16:9'], ['--aspect', '16:9', 'patch', 'a', 'b'],
                 ['patch', '--aspect', '16:9', 'a', 'b'], ['patch', 'a', 'b', '--aspect=16:9'], ['patch', 'a', 'b']):
        patches.main(argv)
    assert got == [('a', 'b', '16:9')] * 4 + [('a', 'b', '21:9')]
    for argv in (['patch', 'a', 'b', '--aspect'], ['patch', 'a', '--aspect', '16:9']):
        with pytest.raises(SystemExit): patches.main(argv)      # no shape given / no output folder: nothing runs
    assert len(got) == 5


def test_a_build_fm_could_not_run_fails(monkeypatch):
    import pytest
    monkeypatch.setattr(patches, 'run', lambda src, out, aspect: [])
    monkeypatch.setattr(patches, 'unsafe', lambda orig, out: ['a fault'])
    with pytest.raises(SystemExit, match='could not run'): patches.main(['patch', 'a', 'b'])


def test_ctx_carries_aspect():
    class Env:
        objects = []
    assert E.Ctx(Env(), 'src').aspect == '21:9'
    assert E.Ctx(Env(), 'src', aspect='16:9').aspect == '16:9'
    assert E.ASPECTS == ('21:9', '16:9')


def test_a_patch_unused_at_this_shape_is_not_a_skip(tmp_path, monkeypatch):
    """a patch with nothing to do at this screen shape says so in a plain line: the installer's user reads these, and a
    SKIP there reads as something wrong (review, 20 Dec)"""
    import engine
    src = tmp_path / 'src'; src.mkdir()
    b = 'a.bundle'
    (src / b).write_bytes(b'')

    class Env:
        objects = []
    monkeypatch.setattr(engine, 'load', lambda s, n: Env())
    monkeypatch.setattr(engine, 'PATCHES', [(b, 'shape only', lambda ctx: engine.Unused('16:9 only')),
                                            (b, 'nothing', lambda ctx: None)])
    lines = []
    assert engine.run(str(src), str(tmp_path / 'out'), log=lines.append) == []
    assert 'shape only: 16:9 only' in lines
    assert 'SKIP: nothing: nothing changed' in lines
    assert not any(l.startswith('SKIP: shape only') for l in lines)
