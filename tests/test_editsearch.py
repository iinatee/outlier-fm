"""Edit Search on one page (editsearch.py). That each patch fits FM's own templates shows in the patch run (a SKIP stays FM's): the
patches need FM's bundles, which are not in the repository. Here: what the page, the plugin and the styles have to agree on."""
import os, re, sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.join(ROOT, 'builder'))
import engine
import patches  # noqa: F401
import editsearch as E

SRC = open(os.path.join(ROOT, 'builder', 'editsearch.py'), encoding='utf-8').read()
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
    whole page scroll away under the panel (owner: "This can cause to scroll off the screen"). Both lists lie over the page now"""
    assert not re.search(r'(left|right|top|bottom) = -\d', CS + PANEL) and 'ScrollView' not in CS + PANEL.split('internal static class', 1)[1]
    assert '_root.Add(_panel)' in PANEL and '_root.Add(_found)' in PANEL and '_page.hierarchy.Add' not in CS + PANEL


def test_the_search_box_stands_beside_add_condition_and_has_the_keys():
    assert SRC.index("p.to(heads['conditions'], add)") < SRC.index("p.new(heads['conditions'], 'OlrFind'") and '"OlrFind"' in PANEL
    assert PANEL.count('EditSearchKeys.Hold()') == 1 and 'EditSearchPanel.Drop()' in CS        # how they come back: the last test here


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


def test_the_longest_row_of_what_is_set_fits_its_half():
    """a value between two others, with the arrows and the bin: else one row's columns stand elsewhere than the others'"""
    for aspect, page in (('21:9', 2034.0), ('16:9', 1456.0)):
        (words, name, how, value, between), gap = E.columns(Ctx(aspect)); a, b = E.shares(Ctx(aspect)); room = page - 2 - 2 * 16
        row = 8 + 20 + gap + 2 + name + gap + how + gap - 2 + 2 * value + between + 2
        assert row + words + gap + 2 * 28 + 4 + 30 <= room * a / (a + b), aspect
        assert row + 30 <= room * b / (a + b), aspect


def test_every_box_of_a_row_is_as_high_as_the_others():
    """FM's own are 32 to 44 high in a row of 40: the higher ones were cut off (the owner's picture of 0.17)"""
    body = SRC[SRC.index('def condition(ctx)'):SRC.index('def tick(ctx)')]
    assert "row = p['Frame-condition']" in body and 'height=32.0' in body[body.index('def fit('):body.index('def boxed(')]
    for field in ('.si-dropdown__selection-field', '.si-combobox__selection-field', '.si-combobox__input-field', '.bindableeditbox', '#calendar-button'):
        assert re.search(rf'\.olr-es-row [^{{}}]*{re.escape(field)}[^{{}}]*\{{[^}}]*height: 30px', USS), field


def test_the_first_letter_stands_in_one_place_in_every_box():
    """a drop-down that shows the chosen line of its list has the line's 8 before the words too (measured in the owner's picture of 0.17:
    "Is At Least" 17 from its box's edge, "Unhappy" 9): taken away, and the other kinds begin where FM's own does, at 8"""
    assert re.search(r'\.olr-es-row \.si-dropdown__selection-field (\.padding-left-global-padding-regular){3},[^{}]*\{\s*padding-left: 0;', USS)
    for field in ('.si-combobox__selection-field', '#calendar-button'):
        assert re.search(rf'\.olr-es-row [^{{}}]*{re.escape(field)}[^{{}}]*\{{[^}}]*padding: 0 4px 0 8px', USS), field


def test_the_plugin_knows_how_much_room_an_amount_has():
    """"£20,000 p/w" had its end cut in 0.59.1: the room for the words was measured before the box had been laid out. It follows from the
    template and the sheet now (EditSearchRule): the box less its outline, FM's two buttons, the room round the words and the arrow"""
    rule = open(os.path.join(ROOT, 'plugin', 'Outlier', 'EditSearchRule.cs'), encoding='utf-8').read()
    has = {k: float(v) for k, v in re.findall(r'\b((?:Amount|Name)(?:Wide|Room|Arrow)(?:Slim)?) = ([\d.]+)f', rule)}
    def px(slim, part, key):
        found = re.findall(rf'\.olr-es-{"slim" if slim else "row"} (?:\.si-combobox__{part}){{3,4}}(?:,[^{{}}]*)?\s*\{{[^}}]*?\b{key}: ([^;]+);', USS)
        assert len(found) == 1, (part, key, found)
        v = [float(x.replace('px', '')) for x in found[0].split()]
        return v[0] if key == 'width' else (v[1] + v[3] if len(v) == 4 else 2 * v[0])
    for shape, slim in (('21:9', False), ('16:9', True)):
        (_, name, _, value, _), _ = E.columns(type('Ctx', (), dict(aspect=shape))); end = 'Slim' if slim else ''
        assert (has['AmountWide' + end], has['NameWide' + end]) == (value, name)
        room = value - 2 - 2 * px(slim, 'button', 'width') - px(slim, 'selection-field', 'padding') - px(slim, 'preview-element', 'padding')
        assert has['AmountRoom' + end] == room - 1, shape
    assert has['AmountArrow'] == px(False, 'preview-element', 'padding')
    assert re.search(r'\.olr-es-slim (\.si-combobox__preview-element-chevron){3} \{\s*display: none', USS)


def test_the_plugins_switch_is_listed():
    s = open(os.path.join(ROOT, 'plugin', 'Outlier', 'Settings.cs'), encoding='utf-8').read()
    assert 'new("EditSearch"' in s and 'Settings.On("EditSearch")' in CS


def test_fms_keys_are_held_off_in_one_place_and_always_come_back():
    """FM closes Edit Search's window on Escape: its keys are off while a menu of Outlier's is open over it. Left off, space and Escape would be dead in
    the whole game: one file takes and gives them, and it looks in every frame, in a beat and between two, before it is asked whether the page is there"""
    src = os.path.join(ROOT, 'plugin', 'Outlier')
    keys = open(os.path.join(src, 'EditSearchKeys.cs'), encoding='utf-8').read()
    for f in os.listdir(src):
        if f.startswith('EditSearch') and f != 'EditSearchKeys.cs':
            assert 'OnExclusiveInput' not in open(os.path.join(src, f), encoding='utf-8').read(), f
    assert keys.count('OnExclusiveInputBegin()') == keys.count('OnExclusiveInputEnd()') == 1
    probe = open(os.path.join(src, 'Probe.cs'), encoding='utf-8').read()
    assert 'EditSearchKeys.Hears();' in probe[probe.index('public static void Between()'):]
    tick = CS[CS.index('public static void Tick(float now)'):]
    assert tick.index('EditSearchKeys.Hears();') < tick.index('if (_page == null) return;')


def _cs(name): return open(os.path.join(ROOT, 'plugin', 'Outlier', name + '.cs'), encoding='utf-8').read()


def test_any_stands_in_each_field_fm_leaves_empty():
    """Transfer Status and Loan Status, and Reputation in the search of staff (the owner's picture of 0.60.0)"""
    assert "fame = p['world-reputation-role']" in SRC and re.search(r"for r in \(transfer, loan, fame\):\n\s+a = p\.says\(r, 'Any'.*\n\s+_set\(t, a, name='OlrAny'", SRC)


def test_the_groups_are_there_for_players_and_for_staff():
    """FM makes only one of the two, by whom the search is for. Until 0.60.0 the staff's had no groups"""
    assert '{ "player-attributes", "non-player-attributes" }' in _cs('EditSearchGroups')


def test_the_list_behind_the_search_is_shortened_to_those_who_fit():
    """until 0.60.0 it never was: its table was looked for among FM's switches, and it isn't one. Every table comes by Calm's hook when it
    is given its rows, and when it is seen for the first time; FM doesn't answer for a player's attribute without a name for who asks"""
    sg = _cs('SearchGroups'); assert 'SearchGroups.Bound(__instance)' in _cs('Calm') and 'SearchGroups.Found(e)' in _cs('Census') and 'SearchGroups' not in _cs('Fade')
    assert 'ClubAsk.PlaceOf(' in sg and '"nonplayertable"' in sg
