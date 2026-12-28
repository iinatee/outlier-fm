"""16:9 only: words FM's own pages cut there, as the run of 0.47.1 showed them (28 Dec 2026). At 21:9 these templates and views stay as they are, but for
the Squad Planner's two: its marker and its list of issues are the same size at both shapes, so they cut the same words there.

Each patch is one page of FM's; the plugin's pages have their own rules (RailFold.On)."""
from engine import GAMEWORLD, GLOBAL, TABLE_FACTORIES, Unused, patch
from negotiation import _kind, _parent
from pitch import Inline
from popup import WHOLE, Unexpected, _only, _open, _set


def _slim(bundle, name):
    """a patch for 16:9 alone"""
    def reg(fn):
        def run(ctx): return fn(ctx) if ctx.aspect == '16:9' else Unused('16:9 only (21:9 has the room)')
        run.__name__ = fn.__name__; run.__doc__ = fn.__doc__; patch(bundle, '16:9: ' + name)(run); return fn
    return reg


@_slim(GAMEWORLD, 'the Fixture Schedule names its competitions')
def fixtures(ctx):
    """FM's cell writes a cup with its round ("UEFA Champions League League Phase", about 280 units); the column has 170 here. So the cup alone. A league's own
    words stay. Only the Fixture Schedule draws this cell (ui-calendar)"""
    t = _open(ctx, 'CompWithStageCell'); n = 0
    cup = _only((r for r in t.refs if _kind(t, r) == 'BindableSwitchElement' and t.sd(t.refs[r])['data']['name'] == 'SIVisible_IsPlayOffs'), 'cups')
    for r in t.children(cup):
        for m in t.sd(t.refs[r])['data']['Mappings']:
            if m['from'] == 'primarytext' and m['to']['m_path'] == 'stage': m['to']['m_path'] = 'comp.Name'; n += 1
    if n != 1: raise Unexpected(f'{n} names with a round')
    t.save(); return 'the cup without its round'


@_slim(GAMEWORLD, 'picking a player: the names round the wheel whole')
def suits(ctx):
    """FM gives a name what is left from its slice to the chart's edge: the ones over and under the wheel were half as high as their letters and
    "Technique" broke. The chart reaches further to the sides and leaves room above and below, where they now stand whole (cards.add.uss: .olr-suits)"""
    t = _open(ctx, 'PlayerSuitabilityBlock_4x4'); ink = Inline(ctx, t); chart = _only((r for r in t.refs if _kind(t, r) == 'FMSpiderChart'), 'chart')
    t.add_class(chart, 'olr-suits'); ink.put(chart, margin_left=-12.0, margin_right=-12.0, margin_top=14.0, margin_bottom=14.0); ink.save(); t.save(); return True


@_slim(GAMEWORLD, 'picking a player: "1 suggested change" whole')
def advised(ctx):
    """the words had 124 units between the tile's edges and need about 140 at FM's size: a little smaller, and 8 into the edge at each side. What cut them is the
    scroller they stand in, which is as wide as the tile leaves it"""
    t = _open(ctx, 'PlayerInstructions_2x2'); ink = Inline(ctx, t); words = _only(t.named('SuggestedChangesString'), 'words')
    ink.put(words, font_size=12.0); ink.put(_parent(t, words), margin_left=-8.0, margin_right=-8.0); ink.save(); t.save(); return True


@patch(GLOBAL, 'Squad Planner: "Unknown" whole on a marker')
def marker(ctx):
    """FM lays the stars, or this word where a position has nobody in the plan, out at full size and shows them at four fifths: a fifth of the marker stood
    empty beside a cut word"""
    t = _open(ctx, 'input-squad-planner-data-point-regular'); ink = Inline(ctx, t)
    ink.put(_only((r for r in t.refs if (t.refs[r].get('data') or {}).get('m_TemplateAlias') == 'data_display-cell-ability-small'), 'ability'), margin_left=-9.0, margin_right=-9.0)
    ink.save(); t.save(); return True


@patch(GLOBAL, 'Squad Planner: the position issues end at the edge of their list')
def issues(ctx):
    """a row was 330 wide in a list of 280: its text went on past the edge"""
    t = _open(ctx, 'SquadPlannerPositionIssueLarge'); ink = Inline(ctx, t); words = _parent(t, _only(t.named('IssueText'), 'issue')); row = _parent(t, words)
    ink.put(row, width=None, max_width=330.0, align_self='stretch', margin_right=8.0); ink.put(words, flex_grow=1, flex_shrink=1, flex_basis=0.0, min_width=0.0, padding_left=8.0)
    ink.put(_only(t.named('PositionIcon'), 'picture'), flex_shrink=0); ink.save(); t.save(); return True


@_slim(TABLE_FACTORIES, 'Squad Planner: the first eleven\'s heading "Effectiveness" whole')
def planner(ctx):
    """its table has no view of its own, so the width is the column's own here, 50. FM's views with this column say theirs"""
    o = ctx.objs['PlayerTableFactory']; tt = o.read_typetree(); r = _only((r for r in tt['m_rowData'] if r['m_id'] == 'tactical-effectiveness-gauge'), 'column')
    r['m_defaultWidth'] = r['m_minimumWidth'] = 78.0; o.save_typetree(tt); return True


@_slim(GAMEWORLD, 'Squad Planner: 32 more for the first eleven\'s headings')
def eleven(ctx):
    t = _open(ctx, 'RecruitmentSquadPlannerTableBlock'); ink = Inline(ctx, t)
    ink.put(_only(t.named('CtrlPlannerPlan'), 'table'), margin_right=8.0); ink.put(_only(t.named('CtrlPlannerIssues'), 'issues'), width=264.0); ink.save(); t.save(); return True


@_slim(GAMEWORLD, 'Staff tabs: "Make Board Request" and "Place Advert" whole, under each other where they must')
def requests(ctx):
    """on a team's tab the panel is 313 wide and they need about 350: they were cut, and half as high as they should be, for the list above them didn't give way"""
    t = _open(ctx, 'ClubStaffActionsButtons'); ink = Inline(ctx, t); row = _only(t.named('LargeResBoardActions'), 'buttons'); whole = _parent(t, _parent(t, row))
    ink.put(row, flex_wrap='wrap', flex_shrink=0)
    for r in (whole, _parent(t, row)): ink.put(r, flex_shrink=0)
    for r in t.children(row): ink.put(r, flex_shrink=0, margin_bottom=4.0)
    ink.save(); t.save()
    t = _open(ctx, 'ClubAllStaffBlock'); ink = Inline(ctx, t)
    at = _only((r for r in t.refs if (t.refs[r].get('data') or {}).get('m_TemplateAlias') == 'ClubStaffActionsButtons'), 'the buttons\' place')
    for r in (at, _parent(t, at)): ink.put(r, flex_shrink=0)
    ink.save(); t.save(); return True


@_slim(GLOBAL, 'Messages on Home: "Unread" whole')
def unread(ctx):
    """the one of the four buttons that may give way, beside four pictures that may not"""
    t = _open(ctx, 'PortalMessagesTile'); ink = Inline(ctx, t); tabs = _only(t.named('TabButtons'), 'buttons'); kids = t.children(tabs)
    if len(kids) != 4: raise Unexpected(f'{len(kids)} buttons')
    for k in kids:
        b, = t.children(k); w = _only((r for r in t.children(b) if _kind(t, r) == 'SIText'), 'word')
        ink.put(k, flex_shrink=0); ink.put(b, flex_shrink=0, padding_left=3.0, padding_right=3.0); ink.put(w, font_size=13.0, white_space='nowrap', flex_shrink=0)
    ink.put(tabs, flex_shrink=0)
    for n in ('AdviceButton', 'SearchButton', 'MarkAllReadEnabled'): ink.put(_only(t.named(n), n), margin_left=0.0, margin_right=0.0)
    ink.save(); t.save(); return True


@_slim(GAMEWORLD, 'the rules under a table: "Expand" whole')
def rules(ctx):
    """with both pitches in a match the row is short: the button gave way, not the words beside it ("Rules - Premier League"). They are on one line, a little
    smaller, and the button's edges too (matchtactics.py gives them the rest)"""
    t = _open(ctx, 'MatchRulesComponent'); ink = Inline(ctx, t); n = 0
    for words in t.named('text'):
        row = _parent(t, words); ink.put(row, flex_shrink=1, min_width=0.0)
        ink.put(words, font_size=12.0, white_space='nowrap', flex_shrink=1, min_width=0.0, overflow='visible', margin_right=6.0); t.add_class(words, WHOLE); _set(t, words, SquashToFit=1)
    for name in ('noRulesButton', 'expandButton', 'collapseButton'):
        for r in t.named(name): ink.put(r, flex_shrink=0); n += 1
    ink.save(); t.save(); return f'{n} buttons'
