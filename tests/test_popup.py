"""The player pop-up's patches (popup.py): the tools they share, on a small stand-in with the shape of FM's templates (no game
files in the repo), and the room the form rows have. That a patch fits FM's own templates shows in the patch run: a template it
wasn't written for is a SKIP and stays FM's."""
import os, sys

import pytest

sys.path.insert(0, os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), 'builder'))
import engine
import patches
import popup as P

V, X, G = 'UnityEngine.UIElements.VisualElement', 'SI.Bindable.SIText', 'SI.Bindable.ScalableBindableGridLayoutElement'


class FakeObject:
    def __init__(self, tt): self.tt, self.saved = tt, None
    def read_typetree(self): return self.tt
    def save_typetree(self, tt): self.saved = tt


class Ctx:
    def __init__(self, objs): self.objs = objs
    def tree(self, name): return engine.Tree(self.objs[name]) if name in self.objs else None


def _template(*grids):
    """root > box (written height) > title, text; and the grids beside the box"""
    refs, n = [], [0]

    def el(kind, name, classes, kids=(), rule=-1, **data):
        n[0] += 2; rid, sid = n[0], n[0] + 1
        refs.append({'rid': rid, 'data': {'m_Id': rid, 'm_FullTypeName': kind, 'm_Classes': list(classes), 'm_Parent': {'rid': -1}, 'm_RuleIndex': rule,
                                          'm_Children': [{'rid': k} for k in kids], 'm_SerializedData': {'rid': sid}, 'm_SerializedDataOverride': []}})
        refs.append({'rid': sid, 'data': {'name': name, **data}})
        for r in refs:
            if r['rid'] in kids: r['data']['m_Parent'] = {'rid': rid}
        return rid
    title = el(X, 'title', ['heading-md'], DebugDisplay='Title', TextCase=0, TextCase_UxmlAttributeFlags=0)
    text = el(X, 'text', ['body-md', 'white'], DebugDisplay='4')
    box = el(V, 'box', ['row-direction-normal'], [title, text], rule=3)
    el('UnityEngine.UIElements.UXML', '', [], [box] + [el(G, g, [], IsCustomisable=1, IsCustomisable_UxmlAttributeFlags=0) for g in grids])
    return FakeObject({'references': {'RefIds': refs}})


@pytest.fixture
def t(): return engine.Tree(_template())


def _named(t, name): return P._only(t.named(name), name)


def test_a_heading_looks_like_the_tiles_titles_and_its_capitals_count(t):
    rid = _named(t, 'title'); P._heading(t, rid)
    assert P._classes(t, rid) == P.HEADING
    d = P._data(t, rid)
    assert (d['TextCase'], d['TextCase_UxmlAttributeFlags']) == (1, 1)      # without its flag FM ignores the value
    with pytest.raises(P.Unexpected): P._set(t, rid, NoSuchThing=1)


def test_classes_are_only_swapped_where_they_are(t):
    rid = _named(t, 'text'); P._swap(t, rid, ['body-md'], ['body-sm', 'white'])
    assert P._classes(t, rid) == ['white', 'body-sm']
    with pytest.raises(P.Unexpected): P._swap(t, rid, ['body-md'])


def test_values_written_into_the_template_come_off(t):
    rid = _named(t, 'box'); P._plain(t, rid)
    assert t.refs[rid]['data']['m_RuleIndex'] == -1
    with pytest.raises(P.Unexpected): P._plain(t, rid)


def test_a_cut_element_leaves_nothing_behind(t):
    box, title = _named(t, 'box'), _named(t, 'title'); data = t.refs[title]['data']['m_SerializedData']['rid']
    P._cut(t, title)
    assert [P._data(t, k)['name'] for k in t.children(box)] == ['text']
    assert not {title, data} & ({r['rid'] for r in t.R} | set(t.refs))


def test_tile_menus_go_from_both_grids_or_neither():
    name = 'PlayerReportPreviewTooltipContent'
    two = _template('human', 'virtual'); assert P.fixed_tiles(Ctx({name: two}))
    grids = [r['data'] for r in two.saved['references']['RefIds'] if r['data'].get('name') in ('human', 'virtual')]
    assert [(g['IsCustomisable'], g['IsCustomisable_UxmlAttributeFlags']) for g in grids] == [(0, 1)] * 2
    one = _template('human')
    with pytest.raises(P.Unexpected): P.fixed_tiles(Ctx({name: one}))
    assert one.saved is None
    with pytest.raises(P.Unexpected): P.fixed_tiles(Ctx({}))


def test_five_matches_fit_the_form_tile():
    pitch, gap = 82.03, 16.4                                    # the pop-up's grid, in the interface's units
    _, _, _, _, w, h = next(p for p in patches.TIP_PLAN if p[0] == 'PlayerForm')
    high = h * pitch - gap - 2 - 32 - 10                        # the outline, FM's title frame, the space at the foot
    assert 5 * patches.FORM_ROW_HEIGHT <= high
    wide = w * pitch - gap - 2 - 2 * 12
    names = wide - 42 - 2 * 20 - (48 + 2 * 4) - 2 * 4 - 59      # date, crests, score, the gaps by the names, rating
    assert names / 2 >= 30                                      # "WWW" at 12 px


def _tile(last_in_frame=True):
    """FM's one tile frame: button > title frame > scroller > title"""
    refs, n = [], [0]

    def el(kind, name, classes, kids=(), **data):
        n[0] += 2; rid, sid = n[0], n[0] + 1
        refs.append({'rid': rid, 'data': {'m_Id': rid, 'm_FullTypeName': kind, 'm_Classes': list(classes), 'm_Parent': {'rid': -1}, 'm_RuleIndex': -1,
                                          'm_Children': [{'rid': k} for k in kids], 'm_SerializedData': {'rid': sid}, 'm_SerializedDataOverride': []}})
        refs.append({'rid': sid, 'data': {'name': name, 'name_UxmlAttributeFlags': 1, 'uxmlAssetId': rid, **data}})
        for r in refs:
            if r['rid'] in kids: r['data']['m_Parent'] = {'rid': rid}
        return rid
    scroller = el('SI.Bindable.AutoScroller', 'auto-scroller', [], [el(X, 'title-text', ['thematic-sm'])])
    more = [el(V, 'late', [], pickingMode=1)]
    kids = more + [scroller] if last_in_frame else [scroller] + more
    el('SI.Bindable.SIButton', 'layout-tile-interaction-button', [], [el(V, 'title area frame', ['row-direction-normal', 'tile-title-frame'], kids)])
    return FakeObject({'references': {'RefIds': refs}})


def test_the_arrow_follows_the_title_and_stays_hidden_until_a_sheet_shows_it():
    ctx = Ctx({'tile-figma-base-template': _tile()}); P.open_arrow(ctx)
    t = engine.Tree(ctx.objs['tile-figma-base-template']); frame = t.with_class('tile-title-frame')[0]
    arrow = t.children(frame)[-1]
    assert P._kind(t, t.children(frame)[-2]) == 'AutoScroller' and P._data(t, arrow)['name'] == 'OlrGo'
    assert {'no-icon', 'olr-go'} <= set(P._classes(t, arrow))       # FM's no-icon: out of the layout on every other screen
    with pytest.raises(P.Unexpected): P.open_arrow(Ctx({'tile-figma-base-template': _tile(last_in_frame=False)}))


def _pressing(press):
    return FakeObject({'references': {'RefIds': [{'rid': 1, 'data': {'uxmlAssetId': P.PRESS, 'Events': {'m_bytes': list(press)}, 'Events_UxmlAttributeFlags': 1}}, {'rid': 2, 'data': None}]}})


def test_career_stats_open_the_card_with_a_cross_in_a_match():
    small, wide = b'\1opens ' + P.CAREER, b'\1game.IsViewingMatch ' + P.CAREER_IN_MATCH + b' else ' + P.CAREER
    ctx = Ctx({'CareerStatsTile_2x2': _pressing(small), 'CareerStatsTile_4x2': _pressing(wide)})
    P.career_in_match(ctx)
    assert bytes(ctx.objs['CareerStatsTile_2x2'].saved['references']['RefIds'][0]['data']['Events']['m_bytes']) == wide
    assert ctx.objs['CareerStatsTile_4x2'].saved is None


@pytest.mark.parametrize('small, wide', [(b'something else', b'game.IsViewingMatch ' + P.CAREER_IN_MATCH + P.CAREER), (P.CAREER, P.CAREER),
                                         (P.CAREER, b'game.IsViewingMatch ' + P.CAREER + P.CAREER_IN_MATCH)])
def test_career_stats_stay_fms_where_the_tiles_open_something_else(small, wide):
    ctx = Ctx({'CareerStatsTile_2x2': _pressing(small), 'CareerStatsTile_4x2': _pressing(wide)})
    with pytest.raises(P.Unexpected): P.career_in_match(ctx)
    assert ctx.objs['CareerStatsTile_2x2'].saved is None


def test_a_text_reads_the_short_time_out_and_keeps_its_colour(t):
    rid = _named(t, 'text'); long, short, colour = ('Player.currentinjury.' + n for n in ('InjuryDurationLong', 'InjuryDurationShort', 'InjuryAvailability'))
    v = {'m_argumentBytes': list(b'\x02' + engine.path_vf_arg(long) + engine.path_vf_arg(colour))}
    P._data(t, rid)['TextBinding'] = {'m_visualFunction': {'m_inputs': {'m_variable': v}}}
    P._reads(t, rid, long, short)
    assert bytes(v['m_argumentBytes']) == b'\x02' + engine.path_vf_arg(short) + engine.path_vf_arg(colour)
    with pytest.raises(P.Unexpected): P._reads(t, rid, long, short)          # no longer there: FM's template changed
