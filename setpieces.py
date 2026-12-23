"""Data Hub > Set Piece Analysis as Nathan chose it on 23 Dec 2026 at 18:40 (drawing Fm Skin/datahub/set-pieces-0180/
sp-C-what-the-graphs-mean.png): "I need to know what the graphs mean?" The four graphs get six of the page's ten rows, with room under
each for what it shows and what it says about the club (the plugin, SetPieceNotes.cs, writes that); FM's own insights stand at the foot
in two columns, each under one heading. The graphs' width is navigation.set_piece_row's. Styles: ultrawide.uss. 21:9 only: at 16:9 FM's
page scrolls sideways through its graphs. Imported in patches.py."""
import copy

from engine import GAMEWORLD, TILE_LAYOUTS, Unused, patch
from overview import Build, _fn, _format
from popup import Unexpected, _cut, _data, _dress, _only, _open, _set, _shown

GRAPHS, INSIGHTS = 'TeamReportSetPiecesAnalyticsBlock', 'SetPieceDataInsights'
HIGH, LOW = 6, 3                                                                # rows; the insights take what is left, four of ten
TITLE = ['heading-no-wrap', 'heading-left-align', 'tile-title-color', 'thematic-sm']      # FM's own over each graph


@patch(TILE_LAYOUTS, 'Set Piece Analysis: room under the graphs')
def rows(ctx):
    """FM held the graphs at four rows and gave its insights the rest"""
    if ctx.aspect != '21:9': return Unused("FM's rows at 16:9")
    o = ctx.objs.get('DataHubSetPieceAnalysisGridComposition-Large')
    if o is None: raise Unexpected('no layout for Set Piece Analysis')
    tt = o.read_typetree(); by = {g['m_elementID']: g for g in tt['m_gridComponents']}
    if sorted(by) != sorted((GRAPHS, INSIGHTS)) or by[GRAPHS]['m_maxSize']['y'] != 4: raise Unexpected(f'its parts are {sorted(by)}')
    for k, y, h, most in ((GRAPHS, 0, HIGH, HIGH), (INSIGHTS, HIGH, LOW, 100)):
        g = by[k]; g['m_location'].update(y=y, height=h); g['m_minSize']['y'] = h; g['m_maxSize']['y'] = most
    o.save_typetree(tt); return f'{HIGH} rows of graphs'


@patch(GAMEWORLD, 'Set Piece Analysis: the graphs as high as their rows')
def grow(ctx):
    if ctx.aspect != '21:9': return Unused("FM's height at 16:9")
    t = _open(ctx, 'TeamReportSetPiecesAnalyticsBlock_20x4')
    rid = _only(t.with_class('data-hub-observations-containers'), 'the row of graphs'); n = 0
    while (up := t.refs[rid]['data'].get('m_Parent', {}).get('rid')) in t.refs and t.sd(t.refs[up]):      # to FM's outermost element
        n += t.add_class(up, 'flex-grow-class'); rid = up
    if not n: raise Unexpected('nothing round the row of graphs')
    t.save(); return f'{n} elements grow'


@patch(GAMEWORLD, "Set Piece Analysis: FM's insights in two columns, each under its heading")
def insights(ctx):
    """"Data Insights" over "Attacking" stood beside a lone "Defensive": one heading a column, as over the graphs"""
    if ctx.aspect != '21:9': return Unused("FM's headings at 16:9")
    t = _open(ctx, 'SetPieceDataInsightsBlock'); like = _data(*Build(ctx, t).like_words)['TextBinding']
    over, left, right = (_only(_shown(t, w), w) for w in ('Data Insights', 'Attacking', 'Defensive'))
    t.refs[right]['data']['m_RuleIndex'] = t.refs[left]['data']['m_RuleIndex']      # without the room for a heading that isn't over it
    _cut(t, over)
    for rid, words in ((left, 'Attacking set pieces'), (right, 'Defensive set pieces')):
        _dress(t, rid, TITLE); _set(t, rid, TextCase=1, TextBinding=copy.deepcopy(like), DebugDisplay=words)
        _fn(_data(t, rid)['TextBinding'])['m_argumentBytes'] = list(_format(words))
    t.add_class(_only((r for r in t.with_class('border-color-layout-modules-block-border-colour')), 'the block'), 'olr-sp-foot')
    t.save(); return 'two headings'
