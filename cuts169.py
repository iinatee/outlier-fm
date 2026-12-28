"""16:9 only: words FM's own pages cut there, as the run of 0.47.1 showed them (28 Dec 2026). At 21:9 these templates and views stay as they are, but for
the Squad Planner's two: its marker and its list of issues are the same size at both shapes, so they cut the same words there.

Each patch is one page of FM's; the plugin's pages have their own rules (RailFold.On)."""
from engine import GAMEWORLD, GLOBAL, TABLE_VIEWS, Unused, patch
from negotiation import _kind, _parent
from pitch import Inline
from popup import Unexpected, _only, _open


def _slim(bundle, name):
    """a patch for 16:9 alone"""
    def reg(fn):
        def run(ctx): return fn(ctx) if ctx.aspect == '16:9' else Unused('16:9 only (21:9 has the room)')
        run.__name__ = fn.__name__; run.__doc__ = fn.__doc__; patch(bundle, '16:9: ' + name)(run); return fn
    return reg


@_slim(TABLE_VIEWS, 'the Fixture Schedule names its competitions')
def fixtures(ctx):
    """FM has two columns for the competition and asks the page which: the whole one or, where "usesmallview" is set, a short one. At 16:9 it is set, and
    the short one's cell stays empty. The whole one has the room (about 190 units): it stands there whatever the page says"""
    o = ctx.objs.get('CalendarFixtureTableViewSettings')
    if o is None: raise Unexpected('no Fixture Schedule view')
    tt = o.read_typetree(); cols = tt['m_tableView']['m_tableConfig']; by = {c['m_columnID']: c for c in cols}
    for c, no in (('competition', 1), ('competition-short', 0)):
        asks = [(q['m_path']['m_path'], q['m_inverseCheck']) for q in by[c]['m_columnMetadata']['m_optionalConditions']] if c in by else None
        if asks != [('usesmallview', no)]: raise Unexpected(f'{c}: {asks}')
    by['competition']['m_columnMetadata']['m_optionalConditions'] = []
    tt['m_tableView']['m_tableConfig'] = [c for c in cols if c['m_columnID'] != 'competition-short']; o.save_typetree(tt)
    return 'the whole name'


@_slim(GAMEWORLD, 'picking a player: the names round the wheel whole')
def suits(ctx):
    """FM gives a name what is left from its slice to the chart's edge: the ones over and under the wheel were half as high as their letters and
    "Technique" broke. The chart reaches further to the sides and leaves room above and below, where they now stand whole (cards.add.uss: .olr-suits)"""
    t = _open(ctx, 'PlayerSuitabilityBlock_4x4'); ink = Inline(ctx, t); chart = _only((r for r in t.refs if _kind(t, r) == 'FMSpiderChart'), 'chart')
    t.add_class(chart, 'olr-suits'); ink.put(chart, margin_left=-12.0, margin_right=-12.0, margin_top=14.0, margin_bottom=14.0); ink.save(); t.save(); return True


@_slim(GAMEWORLD, 'picking a player: "1 suggested change" whole')
def advised(ctx):
    t = _open(ctx, 'PlayerInstructions_2x2'); ink = Inline(ctx, t); ink.put(_only(t.named('SuggestedChangesString'), 'words'), font_size=13.0); ink.save(); t.save(); return True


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
    """with both pitches in a match the row is short: the button gave way, not the words beside it, which have two lines"""
    t = _open(ctx, 'MatchRulesComponent'); ink = Inline(ctx, t); n = 0
    for name in ('noRulesButton', 'expandButton', 'collapseButton'):
        for r in t.named(name): ink.put(r, flex_shrink=0); n += 1
    ink.save(); t.save(); return f'{n} buttons'
