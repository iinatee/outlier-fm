"""The player overview (overview.py): the arguments it writes for FM's functions, on bytes made here (no game files in the repo),
the pop-up's layout with the banner across it, and that each of its classes has a rule. That it fits FM's own templates shows in
the patch run: a template it wasn't written for is a SKIP and stays FM's."""
import copy, os, re, struct, sys

import pytest

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.join(ROOT, 'builder'))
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
    for _ in range(2): patches._sized(ctx, 'PlayerReportHeaderTooltipDescription', (10, 2), (14, 2))
    assert d.tt['<Configurations>k__BackingField'] == [{'Size': {'x': 10, 'y': 2}, 'Template': 7}, {'Size': {'x': 14, 'y': 2}, 'Template': 7}]
    assert d.saves == 1


def test_it_runs_once_and_after_the_pop_ups_own_patches():
    order = [(f.__module__, f.__name__) for _, _, f in engine.PATCHES]
    for name in ('profile', 'profile_picture', 'tooltip'): assert order.count(('overview', name)) == 1
    assert order.index(('overview', 'tooltip')) > order.index(('popup', 'banner'))


def test_every_class_it_gives_has_a_rule_and_every_rule_is_used():
    code = ''.join(open(os.path.join(ROOT, 'builder', f), encoding='utf-8').read() for f in ('overview.py', 'playerpage.py'))      # the header, the page under it
    sheet = re.sub(r'/\*.*?\*/', '', open(os.path.join(ROOT, 'skin', 'outlier', 'styles', 'overview.uss'), encoding='utf-8').read(), flags=re.S)
    given = set(re.findall(r"olr-ov-[a-z0-9-]*[a-z0-9]", code)) | {'olr-ov-a', 'olr-ov-b'}                  # _uneven puts the letter on
    assert given - {'olr-ov-line'} == set(re.findall(r'\.(olr-ov-[a-z0-9-]+)', sheet))                      # -line: a column, as FM has them


def test_a_clubs_colour_fills_evenly_and_its_strength_is_ours():
    """FM's function takes the colour's path, how strong it begins and how strong it ends: both the same, so there is no fade"""
    single = O.SINGLE_T; like = O._bytes([(O.GP_T, b'\x01' + O.vs(b'club.TitlebarBackgroundColour')), (single, struct.pack('<f', 0.6)), (single, struct.pack('<f', 0.6))])
    fn = lambda b: {'m_inputs': {'m_variable': {'m_argumentBytes': list(b)}}}
    def tree(*records):
        return type('T', (), {'refs': {i: {'data': {'m_FullTypeName': 'SI.SIGradient'}} for i in range(len(records))}, 'sd': lambda _, ref: ref, 'at': records})()
    src, t = tree(fn(like)), tree(fn(b''))
    for x in (src, t): x.refs[0]['data']['BindGradientFunc'] = x.at[0]
    b = O.Build.__new__(O.Build); b.t, b.club_ground = t, src; b.tone(0, 'team.teamcontainer.TitlebarBackgroundColour', 0.25)
    path, start, end = (v for _, v in O._args(bytes(O._fn(O._data(t, 0)['BindGradientFunc'])['m_argumentBytes'])))
    assert path == b'\x01' + O.vs(b'team.teamcontainer.TitlebarBackgroundColour') and start == end == struct.pack('<f', 0.25)
    assert bytes(O._fn(O._data(src, 0)['BindGradientFunc'])['m_argumentBytes']) == like                                      # FM's own stays as it is


def test_the_club_of_a_player_out_on_loan_is_the_loans_and_the_choice_isnt_turned_round():
    """28 Dec 2026: "Club" and "Parent club" were the same. FM's function: first if so, second if not, the name it fills, a flag, the question, a flag
    that turns the choice round. FM's own choice in the pop-up has that one on"""
    import types, engine as E
    path = lambda p: (O.GP_T, b'\x01' + O.vs(p.encode())); flag = lambda v: (E.BOOL_T, bytes([v]))
    for flags in ((0, 0), (1, 1)):
        fn = {'m_inputs': {'m_variable': {'m_argumentBytes': list(O._bytes([path('localteam'), path('person.team'), path('Shown'), flag(flags[0]), path('localteam.IsNation'), flag(flags[1])]))}}}
        data = {'ReferenceVariables': [{'m_name': 'Shown', 'm_initToNull': 0, 'm_type': {'id': 1}}], 'BindFunction': [fn]}
        assert O._plays_for(types.SimpleNamespace(refs={1: {'data': data}, 2: {'data': {}}}), 'Shown') == O.PLAYS_FOR
        assert O._args(bytes(O._fn(data['BindFunction'][1])['m_argumentBytes'])) == [path('person.LoanContract.MainTeam'), path('Shown'), path(O.PLAYS_FOR), flag(1), path('person.LoanContract.IsValid'), flag(0)]
        assert O._args(bytes(fn['m_inputs']['m_variable']['m_argumentBytes']))[0] == path('localteam') and data['ReferenceVariables'][1]['m_type'] == {'id': 1}      # FM's own stays
        # the shirt: the same choice again, over the team FM has its kit from
        assert O._plays_for(types.SimpleNamespace(refs={1: {'data': data}}), 'Shown', 'localteam', O.KIT_OF) == O.KIT_OF and len(data['BindFunction']) == 3
        assert O._args(bytes(O._fn(data['BindFunction'][2])['m_argumentBytes']))[:3] == [path('person.LoanContract.MainTeam'), path('localteam'), path(O.KIT_OF)] and [v['m_name'] for v in data['ReferenceVariables']] == ['Shown', O.PLAYS_FOR, O.KIT_OF]


def test_the_mark_of_a_loan_points_to_the_club_and_back_from_it():
    """FM's switch has the side for "no" first: a loan that isn't to the manager's club is out, to the loan's club"""
    said = []
    class Fake:
        def when(self, parent, path, *classes, inner=()): said.append(path); return 'out', 'back'
        def words(self, parent, text, *classes): said.append((parent, text)); return parent
        def names(self, parent, *classes, team, binding): assert team == binding; said.append((parent, team)); return parent
        def place(self, parent, template): assert template == O.CREST
    class Ink:
        def put(self, *a, **k): pass
    O.loan_mark(Fake(), Ink(), 'row', 'binding.Player')
    assert said == ['binding.Player.IsLoanIn', ('out', '\u2192'), ('out', 'binding.Player.LoanContract.MainTeam'), ('back', '\u2190'), ('back', 'binding.Player.FullContract.MainTeam')]


def test_a_switch_that_is_only_a_mark_takes_no_free_height():
    """28 Dec 2026: a player's name stood at the upper edge of the banner in their hover card. The loan's mark is a switch, and one without classes
    of its own takes half of what is free"""
    src = open(os.path.join(ROOT, 'builder', 'overview.py')).read()
    assert "_on_loan(b, ink, about, 5.0, 'flex-no-shrink-class')" in src
