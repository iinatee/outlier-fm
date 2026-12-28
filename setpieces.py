"""Data Hub > Set Piece Analysis as the owner chose it on 23 Dec 2026 at 20:11 ("Build it as drawn", Fm Skin/datahub/graphs-0190/
set-pieces.png): corners and free kicks each in a half of their own at the top, under them the four graphs the game only has for both
together, each with what it shows and what it says; and the pop-up of the first contacts (first-contacts-popup.png). The halves are drawn
by the plugin (SetPiecePage.cs) from FM's insights, whose two lists stay in the page out of sight; the words under the graphs are
SetPieceNotes.cs. The graphs' width is navigation.set_piece_row's. Styles: ultrawide.uss. 21:9 only: at 16:9 FM's page scrolls sideways
through its graphs. Imported in patches.py."""
import copy

from engine import GAMEWORLD, GLOBAL, TILE_LAYOUTS, Tree, Unused, patch
from lastmatch import FILL, HOLD, SOFT, _sized
from negotiation import _bare, _box, _kind, _parent
from overview import Build, _fn, _format
from pitch import Inline
from popup import Unexpected, _cut, _data, _dress, _only, _open, _set, _shown

GRAPHS, INSIGHTS = 'TeamReportSetPiecesAnalyticsBlock', 'SetPieceDataInsights'
KINDS, HIGH = 4, 5                                                             # rows: the halves, the graphs under them (which take what is left)
TOGETHER = 34.0                                                                 # the line over the graphs
TITLE = ['heading-no-wrap', 'heading-left-align', 'tile-title-color', 'thematic-sm']      # FM's own over each graph


@patch(TILE_LAYOUTS, 'Set Piece Analysis: the two kinds over the graphs of both')
def rows(ctx):
    """FM had its graphs over its insights, and held them at four rows"""
    if ctx.aspect != '21:9': return Unused("FM's rows at 16:9")
    o = ctx.objs.get('DataHubSetPieceAnalysisGridComposition-Large')
    if o is None: raise Unexpected('no layout for Set Piece Analysis')
    tt = o.read_typetree(); by = {g['m_elementID']: g for g in tt['m_gridComponents']}
    if sorted(by) != sorted((GRAPHS, INSIGHTS)) or by[GRAPHS]['m_maxSize']['y'] != 4: raise Unexpected(f'its parts are {sorted(by)}')
    for k, y, h, most in ((INSIGHTS, 0, KINDS, KINDS), (GRAPHS, KINDS, HIGH, 100)):
        g = by[k]; g['m_location'].update(y=y, height=h); g['m_minSize']['y'] = h; g['m_maxSize']['y'] = most
    o.save_typetree(tt); return f'{KINDS} rows over {HIGH}'


@patch(GAMEWORLD, 'Set Piece Analysis: the graphs as high as their rows')
def grow(ctx):
    if ctx.aspect != '21:9': return Unused("FM's height at 16:9")
    t = _open(ctx, 'TeamReportSetPiecesAnalyticsBlock_20x4')
    rid = _only(t.with_class('data-hub-observations-containers'), 'the row of graphs'); n = 0
    while (up := t.refs[rid]['data'].get('m_Parent', {}).get('rid')) in t.refs and t.sd(t.refs[up]):      # to FM's outermost element
        n += t.add_class(up, 'flex-grow-class'); rid = up
    if not n: raise Unexpected('nothing round the row of graphs')
    lst = _only(t.with_class('data-hub-observations-containers'), 'the row of graphs'); css = Inline(ctx, t); b = Build(ctx, t)
    src = Tree(ctx.other(GAMEWORLD)['SetPieceDataInsightsBlock']); plain = next(r for r in src.refs if _kind(src, r) == 'VisualElement' and src.sd(src.refs[r]))      # this template has no plain one
    row = _bare(t, src, plain, _parent(t, lst), b._id(), ['row-direction-normal', 'align-items-center'], at=t.children(_parent(t, lst)).index(lst))
    _set(t, row, name='olr-sp-mixed'); css.put(row, height=TOGETHER, flex_shrink=0, align_self='stretch', border_top_width=1.0, border_top_color=SOFT, margin_right=0.0)
    head = b.words(row, 'Corners and free kicks together', 'heading-md', 'global-text-primary', 'heading-no-wrap')
    why = b.words(row, "The game counts these four for all set pieces at once, so they can't be split.", 'body-sm', 'global-text-secondary', 'heading-no-wrap')
    css.put(head, flex_shrink=0); css.put(why, margin_left=12.0, flex_shrink=0)
    css.save(); t.save(); return f'{n} elements grow, what they count over them'


@patch(GAMEWORLD, "Set Piece Analysis: FM's insights, there to be read and named for the plugin")
def insights(ctx):
    """The figures of each kind are in these sentences alone. The headings are what stands there when the plugin can't read them"""
    if ctx.aspect != '21:9': return Unused("FM's headings at 16:9")
    t = _open(ctx, 'SetPieceDataInsightsBlock'); like = _data(*Build(ctx, t).like_words)['TextBinding']
    over, left, right = (_only(_shown(t, w), w) for w in ('Data Insights', 'Attacking', 'Defensive'))
    t.refs[right]['data']['m_RuleIndex'] = t.refs[left]['data']['m_RuleIndex']      # without the room for a heading that isn't over it
    _cut(t, over)
    for rid, words in ((left, 'Attacking set pieces'), (right, 'Defensive set pieces')):
        _dress(t, rid, TITLE); _set(t, rid, TextCase=1, TextBinding=copy.deepcopy(like), DebugDisplay=words)
        _fn(_data(t, rid)['TextBinding'])['m_argumentBytes'] = list(_format(words))
    lists = [r for r in t.refs if _kind(t, r) == 'StreamedObjectList']
    if len(lists) != 2: raise Unexpected(f'{len(lists)} lists')
    root = _parent(t, _parent(t, left)); css = Inline(ctx, t)
    if _parent(t, _parent(t, right)) != root: raise Unexpected('the columns stand apart')
    for col, name in ((_parent(t, left), 'olr-sp-att'), (_parent(t, right), 'olr-sp-def')): _set(t, col, name=name)
    for r in lists: t.add_class(r, 'olr-sp-said')
    _set(t, root, name='olr-sp-kinds'); css.put(root, overflow='hidden', border_top_width=0.0, border_bottom_width=0.0, border_left_width=0.0, border_right_width=0.0, padding_top=4.0, padding_bottom=0.0, padding_left=0.0, padding_right=0.0)
    css.save(); t.save(); return 'two lists'


# ---------------------------------------------------------------- the first contacts' pop-up
BARE = dict(width=None, height=None, border_top_width=0.0, border_bottom_width=0.0, border_left_width=0.0, border_right_width=0.0)
POP = (14, 6)                                                                   # of FM's 82: 1,132 x 476; FM's was 12 x 8


@patch(TILE_LAYOUTS, "First contacts pop-up: as wide and as low as what is in it")
def contacts_size(ctx):
    if ctx.aspect != '21:9': return Unused("FM's pop-up at 16:9")
    return _sized(ctx, 'FirstContactZoneMapCardGridComposition', 'FirstContactZoneMapBlockDescription', POP)


@patch(GLOBAL, 'First contacts pop-up: the words and the penalty area, on one surface')
def contacts_card(ctx):
    """FM's box in grey, half empty, with a mark, an arrow and "Tracked by". The plugin draws in olr-sp-pop, over FM's picture and zones"""
    if ctx.aspect != '21:9': return Unused("FM's pop-up at 16:9")
    t = _open(ctx, 'FirstContactZoneMapBlock'); css = Inline(ctx, t); up = lambda r: _parent(t, r)
    lst = _only((r for r in t.refs if _kind(t, r) == 'WrappedObjectList'), 'the zones'); image = up(lst); pop = up(image); inner = up(pop); seen = up(inner); main = up(seen)
    by = _only((r for r in t.refs if _kind(t, r) == 'BindingRemapper'), 'the analyst'); words = _only(t.named('BodyText')[:1], 'the words')
    column = up(words); frame = up(column); left = up(frame)
    if up(left) != main: raise Unexpected('the words stand elsewhere')
    for k in t.children(up(by)):
        if k != by: _cut(t, k)
    line = _only((r for r, x in t.refs.items() if (x.get('data') or {}).get('m_TemplateAlias') == 'layout-divider-solid-horizontal'), 'the line'); _cut(t, line)
    _cut(t, _only(t.named('ui-concepts-fm-logo_large'), 'the mark')); _cut(t, up(_only(t.named('game-concepts-sort-arrow-up_small'), 'the arrow')))
    kind = _only((r for r in t.refs if _said_by(t, r, 'firstcontactzone.GraphType')), 'its name'); bar = up(up(kind))
    when = _only((k for k in t.children(up(kind)) if k != kind), 'its season')
    for r, name in ((main, 'olr-sp-main'), (pop, 'olr-sp-pop'), (kind, 'olr-sp-type'), (when, 'olr-sp-when'), (bar, 'olr-sp-bar'), (by, 'olr-sp-by'), (column, 'olr-sp-words')): _set(t, r, name=name)
    r = main
    while _kind(t, up(r)) != 'UXML': r = up(r); css.put(r, **dict(FILL, **BARE))
    css.put(main, **dict(FILL, **BARE) | dict(padding_top=HOLD, padding_bottom=4.0, padding_left=HOLD, padding_right=HOLD))
    css.put(left, width=270.0, margin_right=18.0, padding_bottom=0.0, flex_shrink=0, overflow='hidden')
    rule = _box(t, main, [], 'olr-sp-rule', 1812100001, t.children(main).index(seen)); css.put(rule, width=1.0, align_self='stretch', flex_shrink=0, background_color=SOFT)
    css.put(seen, **dict(FILL, margin_left=18.0)); css.put(inner, **FILL); css.put(pop, **dict(FILL, width=None, height=None)); css.put(image, height=386.0)
    css.save(); t.save(); return 'two columns'


def _said_by(t, rid, path):
    return _kind(t, rid) == 'SIText' and ((_data(t, rid).get('TextBinding') or {}).get('m_direct') or {}).get('Path', {}).get('m_path') == path
