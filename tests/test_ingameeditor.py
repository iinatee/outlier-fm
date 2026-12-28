"""The in-game editor (ingameeditor.py). That each patch fits FM's own templates shows in the patch run (a SKIP stays FM's): the patches
need FM's bundles, which are not in the repository. Here: what the patches, the sheet and the page's width have to agree on."""
import os, re, sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.join(ROOT, 'builder'))
import engine
import patches  # noqa: F401
import ingameeditor as E

SRC = open(os.path.join(ROOT, 'builder', 'ingameeditor.py'), encoding='utf-8').read()
USS = open(os.path.join(ROOT, 'skin', 'outlier', 'styles', 'ingameeditor.uss'), encoding='utf-8').read()
MAIN = open(os.path.join(ROOT, 'skin', 'outlier', 'main.uss'), encoding='utf-8').read()
ALL = ''.join(open(os.path.join(at, f), encoding='utf-8').read() for at, _, files in os.walk(os.path.join(ROOT, 'skin', 'outlier')) for f in files if f.endswith('.uss'))
RULES = re.sub(r'/\*.*?\*/', '', USS, flags=re.S)


class Ctx:
    def __init__(self, aspect): self.aspect = aspect


def mine(): return [f for _, n, f in engine.PATCHES if n.startswith('In-game editor:')]


def test_each_template_has_one_patch_and_numbers_of_its_own():
    names = [f.template for f in mine()]; starts = [f.__defaults__[-1] for f in mine()]
    assert len(names) == len(set(names)) == 32 and all(n.startswith('IGE') for n in names)
    assert len(set(starts)) == 32 and max(starts) < 1832000000


def test_switched_off_the_editor_stays_fms():
    was, E.AS_FM = E.AS_FM, True
    try: assert all(isinstance(f(None), engine.Unused) for f in mine())
    finally: E.AS_FM = was
    assert E.AS_FM is False


def test_two_fields_fit_beside_the_sections_and_the_quick_actions():
    for aspect, page in (('21:9', 2034.0), ('16:9', 1623.0)):
        side, acts, field, gap, attribute = E.sizes(Ctx(aspect)); room = page - side - acts - 2 * 16
        assert 2 * (field + gap) <= room and 3 * attribute <= room, aspect
        assert field - E.LONG >= 200, aspect                                             # a field's name beside its box


def test_a_number_and_a_date_have_room_in_their_box():
    """FM's padding left a number 12 of a box 32 high, and a date had 140 units: both were cut (the owner's pictures of 0.48.2)"""
    assert E.BOX >= 32 and E.SHORT >= 96 and E.LONG >= 200 and E.ROW > E.BOX


def test_what_ends_a_contract_stands_apart_and_nothing_is_sent_by_us():
    """these act on the save at once"""
    assert SRC.count("('Contract', ('TerminateContractButton'") == 2 and 'olr-ige-ends' in USS
    for groups in re.findall(r"\[\('Move'.*?\]\s*,\s*\('Contract'", SRC, flags=re.S): assert 'Terminate' not in groups
    assert 'Event' not in SRC and SRC.count("['BindFunction'] =") == 1                  # the colour of an attribute, and no other binding


def test_the_sheet_is_in_the_skin_and_its_classes_are_given():
    assert MAIN.count('styles/ingameeditor.uss') == 1 and ':hover' not in RULES
    for c in set(re.findall(r'\.(olr-ige-[a-z]+)', RULES)): assert f"'{c}'" in SRC, c


def test_every_colour_of_the_sheet_exists():
    for v in set(re.findall(r'var\((--[\w-]+)\)', RULES)): assert re.search(rf'{v}\s*:', ALL), v


def test_every_step_of_the_attribute_colours_reaches_the_edit_box():
    assert re.findall(r'\.olr-attr-(\d+) (?:\.bindableeditbox){3} ', RULES) == ['1', '5', '8', '10', '12', '14', '16', '20']


def test_a_box_takes_off_what_unity_and_fm_draw_inside_it():
    """seen by the runner in 0.49.0: "182" cut at its top (Unity gives the part one types in a line and 10 px), "Short" in a field as narrow as the word"""
    body = SRC[SRC.index('def boxed('):SRC.index('def lined(')]
    assert "['olr-es-row', 'ige-field']" in body and "!= 'ige-dropdown'" in body
