"""The in-game editor (ingameeditor.py). That each patch fits FM's own templates shows in the patch run (a SKIP stays FM's): the patches
need FM's bundles, which are not in the repository. Here: what the patches, the sheet and the page's width have to agree on."""
import os, re, sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.join(ROOT, 'builder'))
import engine, variants
import patches  # noqa: F401
import ingameeditor as E

SRC = open(os.path.join(ROOT, 'builder', 'ingameeditor.py'), encoding='utf-8').read()
USS = open(os.path.join(ROOT, 'skin', 'outlier', 'styles', 'ingameeditor.uss'), encoding='utf-8').read()
MAIN = open(os.path.join(ROOT, 'skin', 'outlier', 'main.uss'), encoding='utf-8').read()
ALL = ''.join(open(os.path.join(at, f), encoding='utf-8').read() for at, _, files in os.walk(os.path.join(ROOT, 'skin', 'outlier')) for f in files if f.endswith('.uss'))
PAGE = open(os.path.join(ROOT, 'plugin', 'Outlier', 'EditorPage.cs'), encoding='utf-8').read()
RULES = re.sub(r'/\*.*?\*/', '', USS, flags=re.S)


class Ctx:
    def __init__(self, aspect): self.aspect = aspect


OURS = (E.CARD, E.PART)


def mine(): return [f for _, n, f in engine.PATCHES if n.startswith('In-game editor:')]


def test_each_template_has_one_patch_and_numbers_of_its_own():
    names = [f.template for f in mine()]; starts = [f.__defaults__[-1] for f in mine()]
    assert len(names) == len(set(names)) == 38 and all(n.startswith('IGE') or n in OURS for n in names)
    assert len(set(starts)) == 38 and max(starts) < 1832000000


def test_switched_off_the_editor_stays_fms():
    was, E.AS_FM = E.AS_FM, True
    try: assert all(isinstance(f(None), engine.Unused) for f in mine())
    finally: E.AS_FM = was
    assert E.AS_FM is False


def test_cards_fill_a_line_and_no_more():
    """three cards of one field, or one of three, or the three of attributes; the quick actions and FM's bar for scrolling beside them"""
    for aspect, page in (('21:9', 2034.0), ('16:9', 1623.0)):
        z = E.sizes(Ctx(aspect)); edge = 2 * (z.pad + E.EDGE); near = lambda a, b: abs(a - b) < 0.01
        assert z.line + E.BAR + z.acts < page == z.page, aspect
        assert 0 <= z.line - (3 * (z.field + edge) + 2 * E.GAP) < 3 and near(3 * z.field + 2 * z.gap + edge, z.line), aspect
        assert 2 <= z.line - ((z.many + 2) * z.column + (z.many - 1) * z.between + 3 * edge + 2 * E.GAP) <= 12, aspect      # one that fits to the last unit goes on in a second line in FM
        assert z.field - z.box >= 200 and z.column >= 215, aspect                        # a field's name beside its box, an attribute's beside its number
        assert 54 <= z.gap <= 55 and 'margin-right: -54px' in RULES and f'.olr-ige-wide .olr-ige-field {{ margin-right: {54 - E.SPARE:.0f}px; }}' in RULES, aspect      # the sheet has one number for both shapes
        sheet = variants.skin(os.path.join(ROOT, 'skin', 'outlier'), aspect)['styles/ingameeditor.uss'].decode()
        assert re.search(r'\.olr-ige-long \.olr-ige-fields\.olr-ige-fields \{[^}]*width: (\d+)px', sheet)[1] == f'{z.column:.0f}', aspect


def test_a_number_and_a_date_have_room_in_their_box():
    """FM's padding left a number 12 of a box 32 high, and a date had 140 units: both were cut (the owner's pictures of 0.48.2)"""
    assert E.BOX >= 30 and E.SHORT >= 84 and E.LONG >= 200 and E.ROW > E.BOX and all(E.sizes(Ctx(a)).box >= 176 for a in ('21:9', '16:9'))


def test_the_new_templates_are_ours_and_come_before_what_they_copy_is_changed():
    """a card is made from FM's record, before that one becomes what is in it"""
    order = [f.template for f in mine()]
    for ours, fm in ((E.CARD, 'IGERecordField'), (E.PART, 'IGERecordField')): assert order.index(ours) < order.index(fm) and f"over='{fm}'" in SRC
    at = os.path.join(ROOT, 'builder')
    for name in OURS:
        assert not [f for f in os.listdir(at) if f.endswith('.py') and f != 'ingameeditor.py' and f"'{name}'" in open(os.path.join(at, f), encoding='utf-8').read()], name


def test_what_the_sheet_says_is_not_written_into_the_templates_too():
    """a value written into a template beats every rule: the kits' list had no width of its own, and the fields no space between them"""
    for words in ("'margin-right', 'min-height'); t.add_class(root, 'olr-ige-field')", "leave(p, r, 'width'); t.add_class(r, own)", "leave(p, left, 'width')", "'width', 'margin-left')"): assert words in SRC, words


def test_what_ends_a_contract_stands_apart_and_nothing_is_sent_by_us():
    """these act on the save at once"""
    assert SRC.count("('Contract', ('TerminateContractButton'") == 2 and 'olr-ige-ends' in USS
    for groups in re.findall(r"\[\('Move'.*?\]\s*,\s*\('Contract'", SRC, flags=re.S): assert 'Terminate' not in groups
    assert 'Event' not in SRC and SRC.count("['BindFunction'] =") == 1                  # the colour of an attribute, and no other binding


def test_the_sheet_is_in_the_skin_and_its_classes_are_given():
    assert MAIN.count('styles/ingameeditor.uss') == 1 and ':hover' not in RULES
    for c in set(re.findall(r'\.(olr-ige-[a-z]+)', RULES)): assert f"'{c}'" in SRC or f'"{c}"' in PAGE, c


def test_every_colour_of_the_sheet_exists():
    for v in set(re.findall(r'var\((--[\w-]+)\)', RULES)): assert re.search(rf'{v}\s*:', ALL), v


def test_every_step_of_the_attribute_colours_reaches_the_edit_box():
    assert re.findall(r'\.olr-attr-(\d+) (?:\.bindableeditbox){3} ', RULES) == ['1', '5', '8', '10', '12', '14', '16', '20']


def test_a_box_takes_off_what_unity_and_fm_draw_inside_it():
    """seen by the runner in 0.49.0: "182" cut at its top (Unity gives the part one types in a line and 10 px), "Short" in a field as narrow as the word"""
    body = SRC[SRC.index('def boxed('):SRC.index('def lined(')]
    assert "['olr-es-row', 'ige-field']" in body and "!= 'ige-dropdown'" in body


def test_no_list_is_left_to_fms_own_direction():
    """FM's class for these lists puts the rows beside each other, each as wide as what is in it: in 0.56.0 the names of a page of attributes lay over
    each other, letter under letter (the owner: "This is worse and not like the drawing.")"""
    assert E.DOWN == dict(flex_direction='column', flex_wrap='nowrap', align_items='stretch') and "**DOWN, **style}" in SRC
    for call in re.findall(r"dress\(p, _list\(.*", SRC) + re.findall(r"return leave\(p, dress\(p, r, \['olr-ige-cards.*", SRC): assert 'flex_direction=' in call and 'flex_wrap=' in call, call
    for name in ('fields', 'columns'): assert re.search(rf'(?m)^\.olr-ige-{name}\.olr-ige-{name} \{{\s*flex-direction: column;\s*flex-wrap: nowrap;', RULES), name      # these two say it in the sheet


def test_the_panel_finds_its_places_and_fms_tabs_stay_without_it():
    """EditorPage looks for these by name. Until it has drawn the panel (and with it switched off) the box takes no room and FM's tabs are there"""
    for name in ('OlrEditorPanel', 'OlrEditorTabs', 'OlrKitStyle'): assert f"'{name}'" in SRC and f'"{name}"' in PAGE, name
    for n in range(1, E.BESIDE + 1): assert 'olrbeside' in SRC and '"olrbeside"' in PAGE
    plan = open(os.path.join(ROOT, 'plugin', 'Outlier', 'EditorPlan.cs'), encoding='utf-8').read(); assert f'Together = {E.BESIDE + 1};' in plan
    hidden = [r for r in re.findall(r'([^{}]+)\{([^}]*)\}', RULES) if re.search(r'olr-ige-row\b', r[0])]; assert hidden and all('.olr-ige-led' in sel for sel, body in hidden if 'display: none' in body)
