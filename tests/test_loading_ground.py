"""A loading screen has to cover what FM showed before it: FM doesn't wipe the screen first (0.34, the owner 25 Dec 2026: the
last save's page stood round the loading screen). FM writes a see-through background into the template of LoadingScreen, and
what is written there beats every class."""
import copy, os, re, sys, types

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.join(ROOT, 'builder'))
import menus

GROW = 131084


class _Sheet:
    path_id = 9
    def __init__(self, rules): self.tree = {'m_Rules': [{'m_ComplexSelectors': [], 'm_Properties': [{'m_Id': i} for i in r], 'line': -1} for r in rules]}
    def read_typetree(self): return copy.deepcopy(self.tree)
    def save_typetree(self, tree): self.tree = tree


def _screen(rules, *elements):
    sheet = _Sheet(rules)
    t = types.SimpleNamespace(tt={'inlineSheet': {'m_PathID': 9}}, refs={i: {'data': {'m_RuleIndex': r}} for i, r in enumerate(elements)})
    return types.SimpleNamespace(env=types.SimpleNamespace(objects=[sheet])), t, sheet


def _written(t, sheet, rid):
    i = t.refs[rid]['data']['m_RuleIndex']
    return [p['m_Id'] for p in sheet.tree['m_Rules'][i]['m_Properties']] if i >= 0 else []


def test_the_background_written_into_the_template_goes_and_the_rest_stays():
    ctx, t, sheet = _screen([[GROW, menus.FILL]], 0)
    assert menus._own_ground(ctx, t, 0)
    assert _written(t, sheet, 0) == [GROW]


def test_another_element_with_the_same_values_keeps_them():
    ctx, t, sheet = _screen([[GROW, menus.FILL]], 0, 0)
    assert menus._own_ground(ctx, t, 0)
    assert _written(t, sheet, 0) == [GROW] and _written(t, sheet, 1) == [GROW, menus.FILL]


def test_nothing_written_is_nothing_to_do():
    ctx, t, sheet = _screen([[GROW]], 0, -1); before = sheet.read_typetree()
    assert not menus._own_ground(ctx, t, 0) and not menus._own_ground(ctx, t, 1)
    assert sheet.tree == before


def test_every_screen_with_the_soft_light_has_a_plain_ground_under_it():
    """the picture is only the light, see-through: without a colour the screen before it shows"""
    css = re.sub(r'/\*.*?\*/', '', open(os.path.join(ROOT, 'skin/outlier/styles/menus.uss')).read(), flags=re.S)
    lit = [(s.strip(), b) for s, b in re.findall(r'([^{}]+)\{([^{}]*)\}', css) if 'olr-backdrop.png' in b]
    # the warning's stage stands on .olr-warn, which has it
    assert '.olr-warn-stage.olr-warn-stage.olr-warn-stage' in dict(lit) and '.olr-warn.olr-warn.olr-warn' in css
    bare = [s for s, b in lit if 'background-color: var(--olr-deep)' not in b and 'olr-warn-stage' not in s]
    assert len(lit) == 4 and not bare, bare
