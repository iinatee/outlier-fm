"""The player overview (overview.py): the arguments it writes for FM's functions, on bytes made here (no game files in the repo),
the pop-up's layout with the banner across it, and that each of its classes has a rule. That it fits FM's own templates shows in
the patch run: a template it wasn't written for is a SKIP and stays FM's."""
import copy, os, re, sys

import pytest

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, ROOT)
import engine
import patches
import overview as O


def test_a_functions_arguments_come_back_as_they_went_in():
    args = [(O.INT_T, b'\x04\0\0\0'), (O.STR_T, b'\x01' + O.vs(b'x' * 300)), (O.GP_T, b'')]
    b = O._bytes(args)
    assert O._args(b) == args
    with pytest.raises(O.Unexpected): O._args(b + b'\0')


def test_one_argument_changes_and_the_rest_stay():
    b = O._bytes([(O.INT_T, b'\x01\0\0\0'), (O.GP_T, b'old'), (O.GP_T, b'keep')])
    assert O._args(O._swap_arg(b, O.GP_T, b'new')) == [(O.INT_T, b'\x01\0\0\0'), (O.GP_T, b'new'), (O.GP_T, b'keep')]
    assert O._args(O._swap_arg(b, O.GP_T, b'new', 1))[1:] == [(O.GP_T, b'old'), (O.GP_T, b'new')]
    with pytest.raises(O.Unexpected): O._swap_arg(b, O.STR_T, b'')


def test_values_stand_in_a_text_by_number_and_money_says_it_is_money():
    (_, words), (_, values) = O._args(O._format('[%cash#1-roundsmall] [%number#2]', ('person.LastTransferFee', 'cash'), 'person.Age'))
    assert words == b'\x01' + O.vs(b'[%cash#1-roundsmall] [%number#2]')
    assert values == (b'\x02' + b'\x01' + O.vs(b'person.LastTransferFee') + b'\x01' + O.vs(b'1') + b'\x01' + O.vs(b'cash') + b'\0'
                      + b'\x01' + O.vs(b'person.Age') + b'\x01' + O.vs(b'2') + b'\0\0')


def test_the_stand_in_shows_where_fms_text_is_empty():
    """FM's switch shows its first side when its function says no, and the function asks whether the text is EMPTY"""
    class B(O.Build):
        def __init__(self):
            fn = {'m_kind': 2, 'm_visualFunction': {'m_inputs': {'m_variable': {'m_argumentBytes': list(O._bytes([(O.GP_T, b'fm')]))}}}}
            self.like_switch = None; self.like_filled = fn; self.made = {}
            self.t = type('T', (), {'refs': {1: {}}, 'sd': lambda _, ref: {'data': self.made}})()
        def _one(self, *a): self.made['Binding'] = copy.deepcopy(self.like_filled); return 1
        def _either(self, rid, inner): return 'first side', 'second side'
    b = B()
    assert b.filled(0, 'person.LoanStatusDetails.TransferStatusDescription.Text') == ('second side', 'first side')            # (what stands in, what FM says)


def test_the_pop_up_fills_its_14_columns_with_the_overview_across_the_top():
    cells = [(cx, cy) for _, _, x, y, w, h in patches.TIP_PLAN for cx in range(x, x + w) for cy in range(y, y + h)]
    assert len(cells) == len(set(cells)) == 14 * 8 and max(cells) == (13, 7)
    assert patches.TIP_PLAN[0][0] == 'PlayerReportHeaderTooltip' and patches.TIP_PLAN[0][2:] == (0, 0, 14, 2)


class FakeObject:
    def __init__(self, tt): self.tt, self.saves = tt, 0
    def read_typetree(self): return self.tt
    def save_typetree(self, tt): self.tt = tt; self.saves += 1


def test_fms_banner_gets_the_wide_size_once():
    d = FakeObject({'<Configurations>k__BackingField': [{'Size': {'x': 10, 'y': 2}, 'Template': 7}]})
    ctx = type('Ctx', (), {'objs': {'PlayerReportHeaderTooltipDescription': d}})()
    for _ in range(2): patches._wide_banner(ctx)
    assert d.tt['<Configurations>k__BackingField'] == [{'Size': {'x': 10, 'y': 2}, 'Template': 7}, {'Size': {'x': 14, 'y': 2}, 'Template': 7}]
    assert d.saves == 1


def test_it_runs_once_and_after_the_pop_ups_own_patches():
    order = [(f.__module__, f.__name__) for _, _, f in engine.PATCHES]
    for name in ('profile', 'profile_picture', 'tooltip'): assert order.count(('overview', name)) == 1
    assert order.index(('overview', 'tooltip')) > order.index(('popup', 'banner'))


def test_every_class_it_gives_has_a_rule_and_every_rule_is_used():
    code = open(os.path.join(ROOT, 'overview.py'), encoding='utf-8').read()
    sheet = re.sub(r'/\*.*?\*/', '', open(os.path.join(ROOT, 'skin', 'outlier', 'styles', 'overview.uss'), encoding='utf-8').read(), flags=re.S)
    given = set(re.findall(r"olr-ov-[a-z0-9-]*[a-z0-9]", code)) | {'olr-ov-a', 'olr-ov-b'}                  # _uneven puts the letter on
    assert given - {'olr-ov-line'} == set(re.findall(r'\.(olr-ov-[a-z0-9-]+)', sheet))                      # -line: a column, as FM has them


def test_the_profiles_form_tile_shows_five_cards_and_five_rows_whole():
    """a tile of 8 of the page's 20 columns and 4 rows (312 high); what the dump s41-form measured of FM's own parts"""
    inner = {'21:9': 804 - 24, '16:9': 640 - 24}
    for shape, slot in patches.FORM_CARD.items():
        left = inner[shape] - (5 * slot + 2) - 16                # FM's gap after the cards
        assert left >= (3 * 67 if shape == '21:9' else 0)        # goals, assists and the average, a line of "12 in Last 5" each
        assert slot - 4 - 4 - 8 - 2 >= 20 + 47.5 + 20            # crest, "10 - 2", crest
    from rework import half_row_tables
    rows = next(x[2] for c in half_row_tables.__code__.co_consts if isinstance(c, tuple) for x in c if isinstance(x, tuple) and x[0] == 'PlayerFormTile_8x4')
    room = 312 - 40 - 8 - patches.FORM_CARD_HEIGHT - 8 - 0.7 - 8 # title, foot, cards, the line between
    assert 24.3 + 5 * rows <= room + 0.01
