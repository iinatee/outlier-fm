"""The skin folder per screen shape (variants.py): 21:9 is the skin folder exactly; 16:9 is it plus declared changes."""
import os, sys

import pytest

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
import variants as V

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SKIN = os.path.join(ROOT, 'skin', 'outlier')


def _files(root):
    out = {}
    for d, _, names in os.walk(root):
        for n in names:
            p = os.path.join(d, n)
            out[os.path.relpath(p, root).replace(os.sep, '/')] = open(p, 'rb').read()
    return out


def _skin(tmp_path, sheet):
    base = tmp_path / 'skin' / 'outlier'; (base / 'styles').mkdir(parents=True)
    (base / 'skin.json').write_text('{"Name": "Outlier"}')
    (base / 'styles' / 'a.uss').write_text(sheet)
    return base


def test_21x9_skin_is_the_base_byte_for_byte():
    assert V.skin(SKIN, '21:9') == _files(SKIN)


def test_aspects_match_the_engine():
    import engine
    assert V.ASPECTS == engine.ASPECTS


def test_unknown_aspect_raises():
    with pytest.raises(ValueError):
        V.skin(SKIN, '4:3')


def test_16x9_overlay_replaces_files(tmp_path, monkeypatch):
    base = _skin(tmp_path, '.x { width: 1px; }\n')
    over = tmp_path / 'skin' / 'variants' / '16x9'; (over / 'assets').mkdir(parents=True)
    (over / 'skin.json').write_text('{"Name": "Outlier", "x": 1}')
    (over / 'assets' / 'new.png').write_bytes(b'png')
    monkeypatch.setattr(V, 'USS_EDITS', {'16:9': []})
    got = V.skin(str(base), '16:9')
    assert got['skin.json'] == b'{"Name": "Outlier", "x": 1}'
    assert got['assets/new.png'] == b'png'
    assert got['styles/a.uss'] == b'.x { width: 1px; }\n'


def test_edit_replaces_adds_and_removes_properties(tmp_path, monkeypatch):
    sheet = ('/* note */\n.a.a.a {\n    width: 760px;\n    min-width: 760px;\n    flex-grow: 0;\n}\n\n'
             '.b { color: red; }\n')
    base = _skin(tmp_path, sheet)
    monkeypatch.setattr(V, 'USS_EDITS', {'16:9': [
        ('styles/a.uss', '.a.a.a', {'width': None, 'min-width': '380px', 'flex-grow': '1', 'flex-shrink': '1'})]})
    got = V.skin(str(base), '16:9')['styles/a.uss'].decode()
    assert got == ('/* note */\n.a.a.a {\n    min-width: 380px;\n    flex-grow: 1;\n    flex-shrink: 1;\n}\n\n'
                   '.b { color: red; }\n')


def test_edit_can_drop_a_whole_rule(tmp_path, monkeypatch):
    base = _skin(tmp_path, '.a { color: red; }\n\n.b, .c { color: blue; }\n')
    monkeypatch.setattr(V, 'USS_EDITS', {'16:9': [('styles/a.uss', '.b, .c', None)]})
    assert V.skin(str(base), '16:9')['styles/a.uss'].decode() == '.a { color: red; }\n\n'


@pytest.mark.parametrize('sheet', ['.b { color: red; }\n', '.a { color: red; }\n.a { width: 2px; }\n'])
def test_edit_must_match_exactly_one_rule(tmp_path, monkeypatch, sheet):
    base = _skin(tmp_path, sheet)
    monkeypatch.setattr(V, 'USS_EDITS', {'16:9': [('styles/a.uss', '.a', {'width': '1px'})]})
    with pytest.raises(ValueError):
        V.skin(str(base), '16:9')


def test_declared_16x9_edits_apply_to_the_real_skin():
    V.skin(SKIN, '16:9')          # raises if a declared selector is gone or doubled
