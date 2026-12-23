"""Edit Search on one page (editsearch.py). That each patch fits FM's own templates shows in the patch run (a SKIP stays FM's): the
patches need FM's bundles, which are not in the repository. Here: what the page, the plugin and the styles have to agree on."""
import os, re, sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, ROOT)
import engine
import patches  # noqa: F401
import editsearch as E

SRC = open(os.path.join(ROOT, 'editsearch.py'), encoding='utf-8').read()
CS = open(os.path.join(ROOT, 'plugin', 'Outlier', 'EditSearch.cs'), encoding='utf-8').read()
PANEL = open(os.path.join(ROOT, 'plugin', 'Outlier', 'EditSearchPanel.cs'), encoding='utf-8').read()
PITCH = open(os.path.join(ROOT, 'plugin', 'Outlier', 'EditSearchPitch.cs'), encoding='utf-8').read()
USS = open(os.path.join(ROOT, 'skin', 'outlier', 'styles', 'editsearch.uss'), encoding='utf-8').read()


class Ctx:
    def __init__(self, aspect): self.aspect = aspect


def mine(): return [(i, b, n, f) for i, (b, n, f) in enumerate(engine.PATCHES) if n.startswith('Edit Search:')]


def test_the_six_patches_come_once_and_after_the_staff_ranges_line():
    assert len(mine()) == 6 and len({n for _, _, n, _ in mine()}) == 6
    ranges = next(i for i, (_, n, _) in enumerate(engine.PATCHES) if 'staff search ranges' in n)      # it adds a line to the attributes, which is moved here
    assert ranges < min(i for i, *_ in mine())


def test_switched_off_the_whole_page_stays_fms():
    was, E.AS_FM = E.AS_FM, True
    try: assert all(isinstance(f(None), engine.Unused) for *_, f in mine())
    finally: E.AS_FM = was
    assert E.AS_FM is False


def test_the_names_the_plugin_looks_for_are_on_the_page():
    for name in ('OlrEditSearch', 'OlrAttributesSwitch', 'OlrAny', 'OlrNone', 'OlrConditions', 'OlrAttributes'):
        assert name in CS and re.search(rf"'{name}'|'Olr' \+", SRC), name


def test_nothing_of_the_plugins_hangs_out_of_the_page():
    """FM's page of tiles is one scroll view and counts whatever hangs out of it: 0.16's layer of 400 units more than the page let the
    whole page scroll away under the panel (Nathan: "This can cause to scroll off the screen"). Both lists lie over the page now"""
    assert not re.search(r'(left|right|top|bottom) = -\d', CS + PANEL) and 'ScrollView' not in CS + PANEL.split('internal static class', 1)[1]
    assert '_root.Add(_panel)' in PANEL and '_root.Add(_found)' in PANEL and '_page.hierarchy.Add' not in CS + PANEL


def test_the_search_box_stands_beside_add_condition_and_gives_fm_its_keys_back():
    assert SRC.index("p.to(heads['conditions'], add)") < SRC.index("p.new(heads['conditions'], 'OlrFind'") and '"OlrFind"' in PANEL
    assert PANEL.count('OnExclusiveInputBegin()') == PANEL.count('OnExclusiveInputEnd()') == 1
    shut = PANEL[PANEL.index('private static void Shut()'):PANEL.index('private static void Pick(')]
    assert 'if (_keys) Give();' in shut and 'EditSearchPanel.Drop()' in CS                     # whatever closes it, the page itself too


def test_the_pitch_has_what_the_plugin_reads_and_fills():
    for name in ('TacticsPanel', 'position-text', 'OlrPicked', 'dropdown-value-visible'): assert f'"{name}"' in PITCH and f"'{name}'" in SRC, name
    assert 'EditSearchPitch.Find(_page)' in CS and 'EditSearchPitch.Look(' in CS and 'EditSearchPitch.Drop()' in CS


def test_the_colours_of_a_position_are_on_what_fm_gives_the_class():
    """FM puts "picked" on the first thing inside the setter: a line and round corners on the setter itself never had a colour (0.15)"""
    body = SRC[SRC.index('def position(ctx)'):SRC.index('def condition(ctx)')]
    assert re.search(r"p\.put\(inner, [^)]*\*\*line_round", body) and "'olr-press'" in body


def test_the_styles_classes_are_given_and_nothing_hovers():
    for c in set(re.findall(r'\.(olr-es-[a-z]+)', USS)): assert c in SRC + PITCH, c
    assert ':hover' not in USS


def test_a_positions_row_of_three_fits_the_pitch_and_the_fields_beside_it():
    for aspect in ('21:9', '16:9'):
        panel, pitch, button = E.sizes(Ctx(aspect))
        assert 3 * button < pitch - 20 and panel - pitch - 34 - 22 >= 2 * 175            # two fields beside each other


def test_the_plugins_switch_is_listed():
    s = open(os.path.join(ROOT, 'plugin', 'Outlier', 'Settings.cs'), encoding='utf-8').read()
    assert 'new("EditSearch"' in s and 'Settings.On("EditSearch")' in CS
