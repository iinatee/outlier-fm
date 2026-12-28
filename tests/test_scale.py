"""The red-to-green scale: the skin's sheets are what tools/scale_uss.py writes from the plugin's Scale.cs, and no judgement
colour of the old scale is left in the skin."""
import os, re, sys

HERE = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.join(HERE, 'tools'))
import scale_uss

STYLES = scale_uss.STYLES


def css(name):
    return open(os.path.join(STYLES, name), encoding='utf-8').read()


def test_sheets_are_up_to_date():
    for name, want in scale_uss.sheets().items():
        assert css(name) == want, f'{name}: run python tools/scale_uss.py'


def test_every_choice_has_its_class():
    froms, presets, swatches, (attr, pct) = scale_uss.read()
    s, w, d = css('scale-sets.uss'), css('scale-swatches.uss'), css('scale-bands.uss')
    assert attr == pct      # a set is for both (after 0.32)
    for key, *_ in presets:
        assert (f'.olr-scale-{key} {{' in s) == (key != attr) and (f'.olr-data-{key} {{' in d) == (key != pct)
    for b in range(4):
        for i in range(len(swatches)): assert d.count(f'.olr-b{b}-c{i:02d} {{') == 1
    for f in froms:
        for i in range(len(swatches)): assert w.count(f'.olr-a{f}-c{i:02d} {{') == 1


def test_every_variable_used_is_defined():
    defined = set()
    used = {}
    for n in os.listdir(STYLES):
        if not n.endswith('.uss'): continue
        t = re.sub(r'/\*.*?\*/', '', css(n), flags=re.S)
        defined |= set(re.findall(r'(--olr-[\w-]+)\s*:', t))
        for v in re.findall(r'var\((--olr-(?:attr|band)-[\w-]+)', t): used.setdefault(v, n)
    assert not {v: n for v, n in used.items() if v not in defined}


def test_scale_is_imported_just_before_character():
    order = re.findall(r'@import url\("styles/([\w-]+)\.uss"\)', open(os.path.join(HERE, 'skin', 'outlier', 'main.uss'), encoding='utf-8').read())
    assert order[-5:] == ['scale', 'scale-sets', 'scale-swatches', 'scale-bands', 'character']


def test_only_scale_sets_the_scale():
    for n in os.listdir(STYLES):
        if n.endswith('.uss') and not n.startswith('scale'):
            assert not re.search(r'--olr-attr-\d+\s*:|--olr-band-(top|good|middle|low)\s*:', css(n)), n
