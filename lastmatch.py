"""Data Hub > Last Match as Nathan chose it on 23 Dec 2026 at 22:55 ("Build it as drawn", Fm Skin/datahub/last-match-0200/last-match-v2.png):
the page's head in one line, two wide graphs over four large ones (where we played, where they played, how we passed, where we shot
from), down to the page's foot, each graph as large as its tile with one sentence under it. FM's
elements, figures and tooltips stay; the drawing on them is the plugin's (LastMatch.cs), which knows them by the names given here:
  olr-lm-<graph>     the graph itself (xg, mom, pass, heat, zones, shot)
  olr-lm-lines       one line right under a pitch: the shares by thirds, the key of the passes, of the shots
  olr-lm-foot        the room for the sentence, with FM's own text in it where it has one
  olr-lm-home, -away FM's texts with the two clubs' names, out of sight, for the keys
Everything is written into the templates (pitch.Inline), which costs the sheets nothing. 21:9 only: at 16:9 the page scrolls through
FM's own arrangement. Imported in patches.py."""
import copy

from engine import GAMEWORLD, TABLE_FACTORIES, TILE_LAYOUTS, Tree, Unused, patch
from negotiation import _box, _copy, _kind, _move, _parent
from pitch import PROPS, Inline
from popup import Unexpected, _cut, _data, _dress, _only, _open, _set, _shown

UID = 1812000001
LAYOUT = 'DataHubLastMatchKeyFindingsGridComposition-Large'
WIDE, SMALL = 10, 5                                                             # of 20 columns
TOP, LOW = 4, 5                                                                 # the most rows each half may grow to: 4 + 5 in the page's nine
PLACES = {'xgGraph': (0, 0, WIDE), 'MatchMomentum': (WIDE, 0, WIDE), 'HeatMaps': (0, 4, SMALL), 'ActionZonesMap': (5, 4, SMALL),
          'PassMaps': (10, 4, SMALL), 'ShotMap': (15, 4, SMALL)}
OUT = 'AveragePositionsMapTile'                                                 # the pass map has the players where they stood on average already
FOOT, LINES = 9.0, 41.0                                                         # over the sentence; two lines of it
KEY = 20.0                                                                      # the line right under a pitch
CLEAR = (0.0, 0.0, 0.0, 0.0)
FLAT = dict(margin_top=0.0, margin_bottom=0.0, margin_left=0.0, margin_right=0.0, padding_top=0.0, padding_bottom=0.0, padding_left=0.0,
            padding_right=0.0, background_color=CLEAR)
FILL = dict(FLAT, flex_grow=1, flex_shrink=1, align_self='stretch')
PROPS.setdefault('flex-wrap', 131086)


@patch(TILE_LAYOUTS, 'Last Match: two wide graphs over four large ones')
def places(ctx):
    if ctx.aspect != '21:9': return Unused("FM's arrangement at 16:9")
    o = ctx.objs.get(LAYOUT)
    if o is None: raise Unexpected('no layout for Last Match')
    tt = o.read_typetree(); by = {g['m_elementID']: g for g in tt['m_gridComponents']}
    if sorted(by) != sorted([*PLACES, OUT]): raise Unexpected(f'its parts are {sorted(by)}')
    tt['m_gridComponents'] = [g for g in tt['m_gridComponents'] if g['m_elementID'] != OUT]
    for k, (x, y, w) in PLACES.items():
        g = by[k]; g['m_location'].update(x=x, y=y, width=w, height=4)
        g['m_minSize'].update(x=w, y=4); g['m_maxSize'].update(y=LOW if y else TOP)   # FM shares out spare columns and rows between them
    o.save_typetree(tt)
    # the page has 24 columns: six for each of the four, where FM takes another of its pass maps, with its list of players
    d = ctx.objs.get('PassMaps_TilesGridElementDescription')
    if d is None: raise Unexpected('no pass map tiles')
    dt = d.read_typetree(); all_ = dt['<Configurations>k__BackingField']
    small, wide = (_only([c for c in all_ if (c['Size']['x'], c['Size']['y']) == at], 'a pass map') for at in ((4, 4), (6, 4)))
    for k in ('Asset', 'AssetRef', 'Type'): wide[k] = copy.deepcopy(small[k])
    d.save_typetree(dt); return f'{len(PLACES)} graphs'


# ---------------------------------------------------------------- one tile
class Tile:
    def __init__(self, ctx, name):
        self.ctx, self.t = ctx, _open(ctx, name); self.css = Inline(ctx, self.t); self.uid = UID; self.other = ctx.other(GAMEWORLD)

    def _id(self): self.uid += 1; return self.uid

    def like(self, name): return Tree(self.other[name])

    def one(self, kind): return _only((r for r in self.t.refs if _kind(self.t, r) == kind), kind)

    def alias(self, start): return _only((r for r, x in self.t.refs.items() if ((x.get('data') or {}).get('m_TemplateAlias') or '').startswith(start)), start)

    def fill(self, rid, top):
        """rid and all round it up to (not with) top as large as they can be, without edges, grounds or rooms of their own"""
        while rid != top: self.css.put(rid, **FILL); rid = _parent(self.t, rid)

    def name(self, rid, name): _set(self.t, rid, name=name)

    def foot(self, parent, text=None):
        """the room for the sentence at the foot of parent; text: FM's own, moved or copied into it"""
        f = _box(self.t, parent, [], 'olr-lm-foot', self._id())
        self.css.put(f, height=LINES, margin_top=FOOT, flex_shrink=0, align_self='stretch', overflow='hidden')
        if text is None: return f
        if isinstance(text, tuple): text = _copy(self.t, *text, f, self._id())
        else: _move(self.t, text, f)
        _dress(self.t, text, ['body-sm', 'global-text-secondary', 'align-self-stretch-class']); self.name(text, 'olr-lm-says')
        self.css.put(text, white_space='normal', text_align='upper-left', margin_top=0.0, margin_bottom=0.0); return f

    def line(self, parent):
        """one line under the pitch, over the sentence"""
        r = _box(self.t, parent, [], 'olr-lm-lines', self._id()); self.css.put(r, height=KEY, margin_top=8.0, flex_shrink=0, align_self='stretch')

    def names(self, parent, home, away):
        """the two clubs' names, there to be read by the plugin and not to be seen"""
        b = _box(self.t, parent, [], 'olr-lm-names', self._id()); self.css.put(b, position='absolute', width=1.0, height=1.0, overflow='hidden', opacity=0)
        _set(self.t, b, pickingMode=1)
        for text, name in ((home, 'olr-lm-home'), (away, 'olr-lm-away')):
            if isinstance(text, tuple):
                src, rid, path = text; text = _copy(self.t, src, rid, b, self._id()); _data(self.t, text)['TextBinding']['m_direct']['Path']['m_path'] = path
            else: _move(self.t, text, b)
            self.name(text, name)

    def save(self): self.css.save(); self.t.save()


def _said(t, path): return _only((r for r in t.refs if _kind(t, r) == 'SIText' and t.sd(t.refs[r]) and
                                  ((_data(t, r).get('TextBinding') or {}).get('m_direct') or {}).get('Path', {}).get('m_path') == path), path)


@patch(GAMEWORLD, 'Last Match: the pass map lies down, its sentence under it')
def pass_map(ctx):
    if ctx.aspect != '21:9': return Unused("FM's tile at 16:9")
    b = Tile(ctx, 'PassMaps_4x4'); t = b.t; m = b.one('FMPassMapPanel'); _cut(t, b.alias('PassMapsFixture')); frame = _parent(t, _parent(t, m))
    b.fill(m, _parent(t, frame)); b.name(m, 'olr-lm-pass'); _set(t, m, Orientation=1, HideRareConnections=1)
    src = b.like('PassMaps_4x6'); b.line(frame); b.foot(frame, (src, _said(src, 'PassMap.TeamMatchVisualisationData.PerformanceSummary')))
    b.save(); return 'lies down'


@patch(GAMEWORLD, 'Last Match: the heat map lies down')
def heat(ctx):
    if ctx.aspect != '21:9': return Unused("FM's tile at 16:9")
    b = Tile(ctx, 'HeatMaps_4x4'); t = b.t; m = b.one('FMHeatMap'); _cut(t, b.alias('DataHubHeatMapsFixture')); frame = _parent(t, _parent(t, m))
    b.fill(m, _parent(t, frame)); b.name(m, 'olr-lm-heat'); _set(t, m, Orientation=1); b.line(frame); b.foot(frame); b.save(); return 'lies down'


@patch(GAMEWORLD, "Last Match: action zones without FM's key and arrows")
def zones(ctx):
    if ctx.aspect != '21:9': return Unused("FM's tile at 16:9")
    b = Tile(ctx, 'ActionZonesMapTile_4x4'); t = b.t; m = b.one('FMActionZonesPanel'); hold = _parent(t, _parent(t, m))
    for k in t.children(hold):
        if k != _parent(t, m): _cut(t, k)
    b.fill(m, _only(t.named('Data'), 'the graph')); b.name(m, 'olr-lm-zones'); _set(t, m, Orientation=1); b.css.put(_only(t.named('Data'), 'the graph'), **FILL)
    x = b.like('xgGraphTile_8x4'); like = _said(x, 'xgstory.HomeTeam.Name')
    b.names(hold, (x, like, 'fixture.HomeTeam.Name'), (x, like, 'fixture.AwayTeam.Name')); b.line(_parent(t, hold)); b.foot(_parent(t, hold)); b.save(); return 'the graph alone'


@patch(GAMEWORLD, 'Last Match: the shot map in the last of the four tiles')
def shots(ctx):
    if ctx.aspect != '21:9': return Unused("FM's tile at 16:9")
    b = Tile(ctx, 'ShotMapTile_4x4'); t = b.t; m = _only(t.named('ShotMap4x4'), 'the shot map'); frame = _parent(t, _parent(t, m))
    for k in t.children(frame):
        if k != _parent(t, m): _cut(t, k)
    b.fill(frame, _parent(t, _parent(t, frame))); room = _box(t, frame, [], 'olr-lm-shot', b._id(), 0); b.css.put(room, **FILL); _move(t, _parent(t, m), room)
    src = b.like('ShotMapTile_8x4'); b.line(frame); b.foot(frame, (src, _said(src, 'shotmapreference.PerformanceSummaryExtended'))); b.save(); return 'fits four in a row'


def _wide(b, chart, side, text, home, away, cut=()):
    """a wide tile: FM's graph took its left half and its text the right"""
    t = b.t; row = _parent(t, side)
    for k in cut: _cut(t, k)
    b.foot(side, text)
    for k in t.children(row):
        if k != side: _cut(t, k)
    hold = _parent(t, chart); b.fill(chart, row)
    b.names(side, home, away)
    for k in t.children(side):                                                  # what held FM's fixture, key and halves
        if k != hold and _data(t, k).get('name') not in ('olr-lm-foot', 'olr-lm-names') and k != _parent(t, hold): _cut(t, k)
    b.css.put(row, flex_direction='column', align_items='stretch', padding_top=0.0, padding_bottom=0.0, padding_left=0.0, padding_right=0.0)
    b.css.put(side, width=None, height=None); b.css.put(hold, height=None, width=None, align_items='stretch')


@patch(GAMEWORLD, 'Last Match: the xG story across its tile')
def story(ctx):
    if ctx.aspect != '21:9': return Unused("FM's tile at 16:9")
    b = Tile(ctx, 'xgGraphTile_8x4'); t = b.t; c = b.one('FMXGMatchStoryChart'); over = _parent(t, _parent(t, c)); side = _parent(t, over)
    home, away = _said(t, 'xgstory.HomeTeam.Name'), _said(t, 'xgstory.AwayTeam.Name'); key = _parent(t, _parent(t, home))
    b.name(c, 'olr-lm-xg'); _set(t, c, DisableAxisLabels=1)
    _wide(b, c, side, _said(t, 'xgstory.PerformanceSummary'), home, away); _cut(t, key); b.css.put(over, align_items='stretch')
    b.css.put(c, padding_left=8.0, padding_right=178.0, padding_top=8.0, padding_bottom=20.0); b.save(); return 'across'


@patch(GAMEWORLD, 'Last Match: the momentum graph across its tile')
def momentum(ctx):
    if ctx.aspect != '21:9': return Unused("FM's tile at 16:9")
    b = Tile(ctx, 'MatchMomentumDHTile_8x4'); t = b.t; c = b.one('FMMatchMomentumChart'); side = _parent(t, _parent(t, c)); b.name(c, 'olr-lm-mom')
    _wide(b, c, side, _said(t, 'MatchMomentumObservationReference.PerformanceSummaryExtended'), *(_said(t, f'MatchMomentumObservationReference.{x}Team.Name') for x in ('Home', 'Away')))
    b.save(); return 'across'


# ---------------------------------------------------------------- the page's head
UP, SIDE = 34.0, 520.0                       # the result stands beside the tabs: what it is moved up by, and what is kept free for them and the matches

@patch(GAMEWORLD, "Last Match: the result beside the tabs, FM's sentence under it")
def head(ctx):
    """FM gave the tabs, the badges with the result, the word Summary and one sentence a row each: 188 units before the first graph"""
    if ctx.aspect != '21:9': return Unused("FM's head at 16:9")
    t = _open(ctx, 'LastMatchBlock'); css = Inline(ctx, t); fix = _only(t.named('Fixture'), 'the head'); summary = _only(t.named('Summary'), 'the summary')
    says = _said(t, 'matchanalysis.PerformanceSummary'); result = _said(t, 'selectedfixture.ResultLinkableNoSpaces'); row = _parent(t, result)
    for k in t.children(summary):
        if k != says: _cut(t, k)
    crests = [r for r, x in t.refs.items() if ((x.get('data') or {}).get('m_TemplateAlias') or '') == 'ClubIcon' and row in _above(t, r)]
    if len(crests) != 2: raise Unexpected(f'{len(crests)} badges')
    for r in crests: _cut(t, _parent(t, r))
    _set(t, result, name='olr-lm-result')
    css.put(fix, padding_top=4.0, padding_bottom=2.0)
    css.put(row, margin_top=-UP, margin_bottom=4.0, margin_left=SIDE, margin_right=SIDE, height=UP)
    for r in t.children(row):
        if r != result: css.put(r, margin_left=14.0, margin_right=14.0, width=None, flex_basis=0.0, flex_grow=1, flex_shrink=1)      # equal sides: the result in the middle
    css.put(_parent(t, row), align_self='stretch')
    # the names on the buttons: their boxes are lower than their letters and cut the foot of the y and the g
    tabs = [r for g in t.named('TabButtons') for r in t.children(g) if _kind(t, r) == 'SIButton']      # the two, and the six over the players' table
    if len(tabs) < 2: raise Unexpected(f'{len(tabs)} buttons')
    for r in tabs:
        for k in t.children(r): css.put(k, overflow='visible', flex_shrink=0)
    css.put(says, text_align='upper-center', white_space='normal', align_self='stretch')
    grids = t.with_class('margin-top-global-gap-large')
    for g in grids: css.put(g, margin_top=6.0)
    css.save(); t.save(); return f'in one line, {len(grids)} grids nearer'


CONDITION = 72.0                                                                # FM's 45 has room for "Condit...", the whole word takes about 45 and the edges


@patch(TABLE_FACTORIES, "Last Match: the players' table has room for the word Condition")
def condition(ctx):
    """the column keeps its width whatever room there is; the others share what is left. Only Last Match's tables have it from this factory"""
    o = ctx.objs.get('PlayerStatsExtendedFactory')
    if o is None: raise Unexpected('no factory for the players')
    tt = o.read_typetree(); r = _only((r for r in tt['m_rowData'] if r['m_id'] == 'condition'), 'the condition')
    if r['m_defaultWidth'] != 45.0 or r['m_allowWidthAutoResizing']: raise Unexpected(f"it is {r['m_defaultWidth']} wide")
    r.update(m_defaultWidth=CONDITION, m_minimumWidth=CONDITION); o.save_typetree(tt); return f'{CONDITION:.0f} wide'


def _above(t, rid):
    out = []
    while (rid := ((t.refs[rid].get('data') or {}).get('m_Parent') or {}).get('rid')) in t.refs and rid not in out: out.append(rid)
    return out


# ---------------------------------------------------------------- the Pass Map pop-up
POP = (16, 6)                                                                   # columns and rows of FM's 82: 1,296 x 476; FM's was 12 x 8
HOLD, GAP, TEXT, LIST = 12.0, 18.0, 276.0, 273.0                                # the edge, beside a line, the words' and the list's columns
SOFT = (0.184, 0.231, 0.29, 1.0)


def _sized(ctx, layout, part, size):
    """a pop-up of one part: FM gives it the size of its grid, and takes the template whose size its part has"""
    if ctx.aspect != '21:9': return Unused("FM's pop-up at 16:9")
    o, d = ctx.objs.get(layout), ctx.objs.get(part)
    if o is None or d is None: raise Unexpected(f'no {layout}')
    tt, dt = o.read_typetree(), d.read_typetree(); g = _only(tt['m_gridComponents'], 'its part'); w, h = size
    own, all_ = _only(g['m_gridElementConfigs'], 'its template'), dt['<Configurations>k__BackingField']
    if own['Size'] != {'x': 12, 'y': 8}: raise Unexpected(f"its part is {own['Size']}")
    for c in [own] + [c for c in all_ if c['Size'] == {'x': 12, 'y': 8}]: c['Size'] = {'x': w, 'y': h}
    g['m_location'].update(x=0, y=0, width=w, height=h); g['m_minSize'].update(x=w, y=h)
    o.save_typetree(tt); d.save_typetree(dt); return f'{w} x {h}'


@patch(TILE_LAYOUTS, 'Pass Map pop-up: as wide and as low as what is in it')
def pass_size(ctx): return _sized(ctx, 'PassMaps_CardGridComposition', 'PassMaps_CardGridElementDescription', POP)


def _line(b, parent, at):
    r = _box(b.t, parent, [], 'olr-lm-rule', b._id(), at); b.css.put(r, width=1.0, align_self='stretch', flex_shrink=0, background_color=SOFT); return r


@patch(GAMEWORLD, 'Pass Map pop-up: the words, the pitch lying down, the players, on one surface')
def pass_card(ctx):
    if ctx.aspect != '21:9': return Unused("FM's pop-up at 16:9")
    b = Tile(ctx, 'PassMaps_Block'); t, css = b.t, b.css
    def named(name): return _only(t.named(name), name)
    main, words, seen = named('pass-maps-main-frame'), named('pass-maps-text-frame'), named('pass-maps-visuals-frame'); page = _parent(t, main)
    pick, side, m = named('player-selection'), named('pitch-visual-frame'), b.one('FMPassMapPanel'); both = _parent(t, pick)
    title = named('fixture-details-frame'); remap = named('AnalystRemapper'); by = _parent(t, remap)
    # out: "Tracked by", FM's line and mark, the arrow, the key of four colours
    for k in t.children(by):
        if k != remap: _cut(t, k)
    for name in ('divider-horizontal', 'ui-concepts-fm-logo_large', 'direction-of-play-frame', 'pass-maps-visuals-keys-frame', 'layout-divider-solid-horizontal-2'): _cut(t, named(name))
    css.put(page, **dict(FILL, padding_top=HOLD, padding_bottom=4.0, padding_left=HOLD, padding_right=HOLD, border_top_width=0.0, border_bottom_width=0.0,
                         border_left_width=0.0, border_right_width=0.0))
    css.put(main, **FILL); css.put(words, width=TEXT, margin_right=GAP, padding_bottom=0.0, flex_shrink=0, overflow='hidden')
    _line(b, main, 1); css.put(seen, **dict(FILL, margin_left=GAP))
    b.fill(both, seen)
    said = _said(t, 'PassMap.PlayersIncludedString'); old = _parent(t, said); f = b.foot(side, said); _cut(t, old); css.put(f, height=20.0, margin_top=8.0)
    b.fill(m, both); b.name(m, 'olr-lm-passpop'); _set(t, m, Orientation=1, HideRareConnections=0)
    _move(t, side, both, 0); css.put(side, width=None); css.put(pick, width=LIST, flex_basis=None, flex_grow=0, flex_shrink=0, margin_right=0.0, margin_left=20.0)
    b.name(pick, 'olr-lm-list'); b.name(title, 'olr-lm-bar')
    clear, every = [r for r in t.refs if ((t.refs[r].get('data') or {}).get('m_TemplateAlias') or '') == 'button-secondary']
    css.put(_parent(t, _only(_shown(t, 'Summary'), 'its heading')), margin_top=18.0, margin_bottom=8.0)
    row = _parent(t, clear)
    if _parent(t, every) != row: raise Unexpected('buttons apart')
    _move(t, every, row, 0); b.name(row, 'olr-lm-both'); css.put(row, height=22.0, margin_top=6.0, flex_shrink=0, align_items='center')
    b.save(); return 'three columns'
