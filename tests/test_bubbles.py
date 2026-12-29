"""Rating and injury risk bubbles in one size (bubbles.py, sweep.uss): that the size holds the widest words, that every table
column of Outlier's has the room, and that the patches pick the right elements, on a small stand-in with the shape of FM's
templates (no game files in the repo). That FM's own templates are the ones listed shows in the patch run: another one is a SKIP."""
import os
import re
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.join(ROOT, 'builder'))
import engine
import patches as P                                  # first: the order patches are imported in is the order they run in
import bubbles as B
from test_planner_table import _View, _cols
from test_popup import V, X, FakeObject

# widths at the Larger text size, from FM's font (tools/fm-textwidth) and FM's layout engine
WIDEST_RATING, WIDEST_RISK = 36.7, 59.5            # "10.00" in bold as measured on his screen, "Increased"
BUBBLE_PADDING, CELL_LEFT = 16, 12                  # FM's own: 8 either side of the word; 4 + 8 before the bubble in a cell


def _rule(cls):
    css = open(os.path.join(ROOT, 'skin', 'outlier', 'styles', 'sweep.uss'), encoding='utf-8').read()
    body = re.search(r'\.%s\.%s \{([^}]*)\}' % (cls, cls), css)[1]      # the class twice: FM's own sheets win against it once
    return {a: [float(n) for n in re.findall(r'[\d.]+', v)] for a, v in re.findall(r'([\w-]+): ([^;]+);', body)}


def test_the_sizes_hold_the_widest_words():
    r = _rule(B.RATING)
    assert r['width'][0] - 2 - 2 * r['padding'][1] >= WIDEST_RATING      # 2: its outline
    assert 42 <= r['width'][0] <= 50                                     # between FM's own limits, which stay in force
    assert _rule(B.RISK)['min-width'][0] >= WIDEST_RISK


def _tactics():
    """Outlier's team selection views and the medical centre's risk table, {view: {column: (width, minimum)}}"""
    names = ['TacticTeamSelectionTableView' + n for n in ('OverviewSelectionInfo', 'PossessionSelectionInfo', 'BothSelectionInfo',
                                                          'OverviewFitness')]
    live = [n + 'InMatch' for n in names[:3]]

    class Ctx: aspect = '21:9'
    ctx = Ctx()
    ctx.objs = {n: _View(n, []) for n in names}
    ctx.objs.update({n: _View(n, [('name', 180, 100), ('body-language', 90, 80), ('performance', 0, 0), ('form-with-value', 94, 94)])
                     for n in live})
    med = 'SquadInjuryRiskLevelSeverityTable'
    ctx.objs[med] = _View(med, _cols('portrait-name', 'injury-risk-reason', 'injury-risklevel'))
    from test_planner_table import FM_VIEWS
    for n, cols in FM_VIEWS.items(): ctx.objs.setdefault(n, _View(n, cols))
    P.table_fixes(ctx); P.table_views_rebuilt(ctx)
    return {n: {c['m_columnID']: (c['m_columnMetadata']['m_widthOverride'], c['m_columnMetadata']['m_minWidthOverride'])
                for c in o.read_typetree()['m_tableView']['m_tableConfig']} for n, o in ctx.objs.items() if n in names + live + [med]}


def test_every_column_has_room_for_its_bubble():
    risk = CELL_LEFT + _rule(B.RISK)['min-width'][0] + BUBBLE_PADDING
    form = 4 + 48 + 4 + _rule(B.RATING)['width'][0]                      # margin, the five bars, the gap, the bubble
    seen = 0
    views = {**_tactics(), **{v: {c: (w, mn) for c, w, mn in spec} for v, spec in P.SQUAD_VIEWS.items()}, **P.FM_SQUAD_WIDTHS}
    for v, cols in views.items():
        for c in ('overall-injury-risk', 'injury-risklevel'):
            if c in cols: assert cols[c][1] >= risk, (v, c, cols[c]); seen += 1
        if 'form-with-value' in cols: assert cols['form-with-value'][1] >= form, (v, cols['form-with-value']); seen += 1
        if 'average-rating' in cols: assert cols['average-rating'][1] >= _rule(B.RATING)['width'][0], v
    assert seen == 14


# ---------------------------------------------------------------- the patches, on a stand-in
B_RATINGS = tuple(B.RATINGS[engine.GAMEWORLD])
SETTER, SHOWN = 'SI.Bindable.SIStyleSetter', 'SI.Bindable.SIVisible'


class _Object(FakeObject):
    """a template as UnityPy hands it over"""
    class type: name = 'MonoBehaviour'
    def __init__(self, name, tt): super().__init__(tt); self.name = name
    def peek_name(self): return self.name


class _Ctx:
    def __init__(self, *objs):
        self.objs = {o.name: o for o in objs}                            # as engine.Ctx: the last one of a name
        class env: objects = objs
        self.env = env
    def tree(self, name): return engine.Tree(self.objs[name]) if name in self.objs else None


def _asks(table, child=False):
    a = b'\x05' + table + b'%\x00\x00\x00\x23' + engine.BOOL_T + (b'\x01' if child else b'\x00')
    return {'BindFunction': {'m_inputs': {'m_variable': {'m_argumentBytes': list(a)}}}}


def _template(name, *tops):
    """tops: (kind, name, classes, data, children) nested"""
    refs, n = [], [0]

    def el(kind, nm, classes, data, kids):
        rids = [el(*k) for k in kids]
        n[0] += 2; rid, sid = n[0], n[0] + 1
        refs.append({'rid': rid, 'data': {'m_Id': rid, 'm_FullTypeName': kind, 'm_Classes': list(classes), 'm_Children': [{'rid': k} for k in rids],
                                          'm_SerializedData': {'rid': sid}}})
        refs.append({'rid': sid, 'data': {'name': nm, **data}})
        return rid
    for top in tops: el(*top)
    return _Object(name, {'references': {'RefIds': refs}})


def _tagged(o, cls):
    t = engine.Tree(o); return [t.sd(t.refs[r])['data']['name'] for r in t.with_class(cls)]


def test_a_rating_bubble_is_what_takes_fms_rating_class():
    o = _template('T', (SETTER, 'Background', [], _asks(B.AVERAGE), [(X, 'text', [B.TEXT_MARGIN], {}, [])]),
                  (V, 'none', [B.FM_RATING + 'null'], {}, []),
                  (SETTER, 'training', [], _asks(B.TRAINING, child=True), [(V, 'inner', [], {}, [(X, 'digits', [], {}, [])])]),
                  (SETTER, 'other', [], _asks(b'0' * 32), [(X, 'words', [B.TEXT_MARGIN], {}, [])]))
    t = engine.Tree(o)
    assert [t.sd(t.refs[r])['data']['name'] for r in B.rating_bubbles(t)] == ['Background', 'none', 'inner']


def test_only_a_template_with_the_bubbles_it_should_have_is_changed(monkeypatch, capsys):
    good = _template('Good', (SETTER, 'Background', [], _asks(B.AVERAGE), [(X, 'text', [B.TEXT_MARGIN, 'body-sm-strong'], {}, [])]))
    odd = _template('Odd', (SETTER, 'Background', [], _asks(B.AVERAGE), []))
    monkeypatch.setitem(B.RATINGS, engine.GLOBAL, {'Good': 1, 'Odd': 2, 'Gone': 1})
    assert B.ratings_shared(_Ctx(good, odd)) == '1 bubbles'
    assert _tagged(good, B.RATING) == ['Background'] and good.saved and not odd.saved
    assert _tagged(good, B.TEXT_MARGIN) == []                            # the digits need that room
    assert capsys.readouterr().out.count('SKIP') == 2


def test_a_training_rating_says_so_on_the_element_fm_colours_it_with(monkeypatch):
    def cell(name, child): return _template(name, (SETTER, 'setter', [], _asks(B.TRAINING if child else B.AVERAGE, child), [(X, 'text', [], {}, [])]))
    a, b, other = cell('PlayerTrainingRatingCell', True), cell('TrainingOverviewTile_2x2', False), cell('SquadOverviewPlayerBlock', False)
    monkeypatch.setitem(B.RATINGS, engine.GAMEWORLD, {o.name: 1 for o in (a, b, other)}); assert B.ratings_copies(_Ctx(a, b, other)) == '3 bubbles'
    assert [_tagged(o, B.TRAINED) for o in (a, b, other)] == [['setter'], ['setter'], []]
    assert set(B.TRAININGS) == {n for n in B_RATINGS if 'Training' in n}


def test_both_risk_cells_of_one_name_are_done_and_the_class_stands_on_the_word():
    def cell(name, table=B.INJURY):
        return _template(name, (SETTER, '', [], _asks(table), [(V, 'bubble', [B.FM_WORD], {}, [(X, 'word', [], {}, [])])]))
    objs = [cell('PlayerInjuryRiskCell'), cell('PlayerInjuryRiskCell'), cell('PlayerInjuryRiskReasonCell'), cell('PlayerInjuryRiskReasonCellSmall'),
            cell('PlayerRecommendedIntensityCell')]
    assert B.risks(_Ctx(*objs)) == '4 bubbles'
    assert [_tagged(o, B.RISK) for o in objs] == [['word']] * 4 + [[]]


def test_the_form_bubble_stands_clear_of_the_bars():
    o = _template('PlayerLastFiveMatchesChartFormWithValueSmallCell', (SHOWN, 'RatingValue', ['justify-content-center'], {}, []))
    assert B.form_gap(_Ctx(o)) and _tagged(o, 'margin-left-4') == ['RatingValue']


def test_the_bubbles_come_after_the_patch_that_copies_one():
    """the player profile's average rating is a copy of FM's shared bubble, made by an earlier patch of the same bundle"""
    names = [n for b, n, _ in engine.PATCHES if b == engine.GAMEWORLD]
    assert names.index("Player profile: main panel laid out like the owner's old profile") < names.index("Rating bubbles: one size in FM's hand-drawn copies")
