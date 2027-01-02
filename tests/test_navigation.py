"""The main page list (navigation.py): its page plan and the width it takes, without FM's files."""
import os, re, sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.join(ROOT, 'builder'))
import navigation as N                                                         # noqa: E402

CSS = open(os.path.join(ROOT, 'skin/outlier/styles/navigation.uss'), encoding='utf-8').read()


def _pages():
    for key, _, *pages in N.MAIN:
        for p in pages:
            yield from ((key, k) for k in (p[2] if p[0] == 'menu' else p[1] if p[0] == 'hidden' else [p[1:] if p[0] in ('flat', 'alone') else p]))


def test_eighteen_main_pages_in_four_groups():
    assert [n for n, _ in N.SECTIONS] == ['Season', 'Team', 'Recruitment', 'Club and career']
    keys = [m[0] for m in N.MAIN]
    assert len(keys) == len(set(keys)) == 18


def test_no_page_has_two_homes_and_none_left_out_is_used():
    pages = [p for _, p in _pages()]
    assert len(pages) == len(set(pages))
    assert not set(pages) & N.LEFT_OUT


def test_the_list_costs_two_columns_of_tiles_and_no_more():
    rail = re.search(r'\.olr-rail \{[^}]*?width: (\d+)px', CSS).group(1)
    assert f'left: {rail}px' in CSS
    columns = lambda w: int((w - 24 + 16) // 82)                                # FM's grid: 66 wide, 16 apart, 12 each side
    assert columns(2257.5) == 27 and columns(2257.5 - int(rail)) == 25


def test_pages_start_right_of_the_list_only_while_it_is_up():
    for sel in ('main-card-report-body', 'main-menu-layer-body'):
        assert re.search(r'\.olr-railed \.' + sel, CSS)


def test_the_list_holds_every_page_and_thirteen_bookmarks():
    """at 21:9 the list is 889 high; the bookmarks' rows are placed by FM's list (MARK_H), the rest by the sheet"""
    def px(sel, prop): return int(re.search(re.escape(sel) + r' \{[^}]*?\b' + prop + r': (\d+)px', CSS).group(1))
    title = px('.olr-rail-title', 'height') + px('.olr-rail-title', 'margin')
    pages = px('.olr-rail-first .olr-rail-title', 'height') + 3 * title + 18 * px('.olr-rail #buttons-button-navigation-default', 'height')
    marks = px('.olr-rail-marks', 'margin-top') + px('.olr-rail-marks-head', 'height') + 13 * N.MARK_H
    assert px('.olr-rail', 'padding') + pages + marks <= 889
    assert px('#BookmarksList .bookmarks-button.bookmarks-button.bookmarks-button', 'height') == N.MARK_H


def test_the_recruitment_section_opens_on_outliers_pages():
    """Scouting (Find Players and Compare, Scout Reports: one row in place of Targets and Scouting since 1 Jan 2027), Player Database, Squad
    Planner, Transfers. Each opens on the page Outlier draws on (RecruitPages.cs), and what Outlier's buttons press by name (the plugin's Rail.Press) is there"""
    pages = {m[0]: m for m in N.RECRUITMENT}
    assert list(pages) == ['Scouting', 'Players', 'Planner', 'Transfers']
    assert [pages[k][2][-1] for k in pages] == ['Overview (Club)', 'Player Database', 'Squad Planner', 'Transfer Activity']
    assert pages['Transfers'][1] == N.RENAME['Transfers', 'Transfer Activity'] == 39978          # "Rename deals to transfers" (owner, 24 Dec 18:46): the row and its first tab
    assert pages['Transfers'][3][-1] == 'Transfer History'                        # the second tab: Rail.PressTab("Transfer History", 1)
    assert pages['Scouting'][3][-1] == 'Scout Reports'                            # the second tab ("should be it's own screen", 1 Jan 2027 23:49): Rail.PressTab("Scout Reports", 1)
    assert 'Scouting' not in N.KNOWN_BY
    assert N.RENAME['Scouting', 'Overview (Club)'] == pages['Scouting'][1] == 39960       # the row and its first tab say the same
    cs = open(os.path.join(ROOT, 'plugin/Outlier/RecruitPages.cs'), encoding='utf-8').read() + open(os.path.join(ROOT, 'plugin/Outlier/RecruitReports.cs'), encoding='utf-8').read()
    made = {N.KEEPS.get(m[0]) or f'Olr{m[0]}Button' for m in N.MAIN}
    assert set(re.findall(r'Rail\.Press\("(\w+)"\)', cs)) <= made


def test_every_page_in_the_list_has_its_own_icon():
    """The owner, 23 Dec 00:28: "With icons". The picture hangs on the button's name; one that is missing leaves a gap, not an error"""
    icons = dict(re.findall(r'#(\w+) \.olr-ico(?=[ ,])[^{]*\{ background-image: url\("(assets/olr-nav-[a-z]+\.png)"\); \}', CSS))
    made = [N.KEEPS.get(m[0]) or f'Olr{m[0]}Button' for m in N.MAIN]
    assert [b for b in made if b not in icons] == []
    assert len({icons[b] for b in made}) == 18
    for f in icons.values():
        with open(os.path.join(ROOT, 'skin/outlier', f), 'rb') as h: head = h.read(24)
        assert head[:4] == b'\x89PNG' and head[16:24] == (48).to_bytes(4, 'big') * 2       # three times its 16 units: sharp at 4K


def test_feedback_is_found_under_club_only():
    """The owner, 23 Dec 00:49 and 00:51 ("Move both"): FM's Performance Feedback page has one home, FM's Club Vision menu, which is
    kept whole; from the other rows the list jumped to Club"""
    assert not [p for _, p in _pages() if 'Feedback' in str(p[-1])]
    assert {(N.T, 'Tactics Feedback'), (N.S, 'Dynamics', 'Squad Feedback'), (N.R, 'Transfers', 'Recruitment Feedback')} <= N.LEFT_OUT
    assert (N.C, 'Club Vision') in next(m for m in N.MAIN if m[0] == 'Club')
    assert not [x for x in N.LEFT_OUT if x[:2] == (N.C, 'Club Vision')]


def test_competitions_is_one_page_and_each_card_opens_its_competition():
    """The owner, 23 Dec 12:49, on that page's tabs: "I'd always just click into the competition I want". With one page left the bar shows
    no tabs (Rail.cs, LoneTab), so the way in is the card's top, which has to look and act like a button"""
    comps = next(m for m in N.MAIN if m[0] == 'Competitions')
    assert comps[2:] == ((N.P, 'Competitions', 'Overview'),)
    assert {(N.P, 'Competitions', f'Comp {n}') for n in range(1, 9)} <= N.LEFT_OUT
    css = open(os.path.join(ROOT, 'skin/outlier/styles/rework.uss'), encoding='utf-8').read()
    assert '.olr-cmp-open.olr-cmp-open.olr-cmp-open:hover {' in css and '.olr-cmp-go {' in css
    patch = open(os.path.join(ROOT, 'builder', 'rework.py'), encoding='utf-8').read()
    assert "'olr-cmp-open'" in patch and "'olr-cmp-go'" in patch and 'EnableEmbeddedLinks=0' in patch       # one press, one page


def _px(rule, prop): return int(re.search(r'(?:^|[\s;])' + prop + r':[^;]*?(-?\d+)px', rule).group(1))


def test_the_open_tab_stands_on_the_clubs_strip():
    """The owner, 23 Dec 18:27: "the underline is a little tight and all headers could look less floaty", 18:32 "A: tabs stand on the
    club line". A tab is as high as the bar, and its line as wide as the tab, over the club's strip (3 high: chrome.uss)"""
    box = re.search(r'#MainNavigationBar \.olr-nav-sub\.olr-nav-sub \{([^}]*)\}', CSS).group(1)
    line = re.search(r'\.olr-tab-line\.olr-tab-line \{([^}]*)\}', CSS).group(1)
    bar = re.search(r'\.main-nav-secondary-bar\.main-nav-secondary-bar \{([^}]*)\}', CSS).group(1)
    side = int(re.search(r'padding: 0 (\d+)px;', box).group(1))
    assert 'border-width: 0;' in box and _px(box, 'height') == _px(box, 'min-height') == _px(box, 'max-height') == _px(bar, 'height')
    assert 'position: absolute' in line and _px(line, 'left') == _px(line, 'right') == -side and _px(line, 'height') == 3
    code = open(os.path.join(ROOT, 'plugin', 'Outlier', 'BarTabs.cs'), encoding='utf-8').read()
    rule = open(os.path.join(ROOT, 'plugin', 'Outlier', 'BarTabsRule.cs'), encoding='utf-8').read()
    assert f"s.height = {_px(bar, 'height')};" in code and f'Side = {side}f' in rule            # the Data Hub's tabs, made in the plugin
    # FM's own heights are in the template, where no sheet reaches them
    src = open(os.path.join(ROOT, 'builder', 'navigation.py'), encoding='utf-8').read()
    assert "for r in tabs + strips: t.refs[r]['data']['m_RuleIndex'] = -1" in src


def test_the_badge_is_clear_of_the_clubs_strip():
    """The owner, 23 Dec 18:27: "Club badge shouldn't be touching the colour strip." FM's is 48 high in a bar of 51 above the strip"""
    rule = re.search(r'\.main-header-club-badge-small\.main-header-club-badge-small \{([^}]*)\}', CSS).group(1)
    assert _px(rule, 'height') == _px(rule, 'width') == 40


def _main(key): return next(m for m in N.MAIN if m[0] == key)[2:]


def _hidden(key): return {k for p in _main(key) if p[0] == 'hidden' for k in p[1]}


def test_tabs_that_only_repeat_the_page_are_hidden_not_dropped():
    """The owner, 23 Dec 13:14: "Take off all of them", for the tabs whose page opens from a tile of the main page. FM looks an open
    page up in this map to light its row in the list, so the pages stay in it: a page left out would light nothing"""
    assert _hidden('News') == {(N.P, 'News', n) for n in ('For You', 'Around The World', 'Competitions Hub', 'Transfer Hub')}
    assert _hidden('Training') == {(N.P, 'Calendar', 'Training (Tab)'), (N.G, 'Tactical Effectiveness')}
    assert _hidden('Finances') == {(N.C, 'Finances', f'{n} Budgets') for n in ('Transfer', 'Wage', 'Scouting')}
    assert _hidden('Youth') == {(N.S, 'Youth Setup', 'Youth Candidates')}
    assert _hidden('Squad') == {(N.G, 'Medical Centre', n) for n in ('Risk Assessment', 'Recently Returned', 'PlayerSummary', 'Season Summary')}
    assert ('alone', N.G, 'Medical Centre') in _main('Squad')                          # its own tab stays, without FM's menu under it


def test_development_is_a_tab_of_training():
    """The owner, 28 Dec 2026 14:56: "a proper development section would be nice if not already available". FM has the page (what a
    message about the squad's development opens) and no tab for it: ours is FM's entry for Mentoring with that page in it"""
    pages = _main('Training'); at = next(i for i, p in enumerate(pages) if p[0] == 'made')
    assert pages[at - 1] == (N.G, 'Individual') and pages[at + 1] == (N.G, 'Mentoring') and pages[at][1:4] == (N.G, 'Mentoring', 'Development')
    like = {'name': 'Mentoring', 'debug_name': 'Mentoring', 'ChildList': [], 'PropertyValue': {'m_displayValue': {'GameID': 35690}, 'm_panelUID': 624636928,
            'm_isPossiblePrimaryOverride': 1, 'm_panelIDRef': {'m_AssetGUID': 'old'}, 'm_openEvent': {'m_panelReference': {'asset': {'m_AssetGUID': 'old'}}, 'm_argumentBindings': ['team']}}}
    e = N.made_of(like, *pages[at][3:]); v = e['PropertyValue']
    assert v['m_panelIDRef']['m_AssetGUID'] == v['m_openEvent']['m_panelReference']['asset']['m_AssetGUID'] == N.DEVELOPMENT[1] and v['m_panelUID'] == N.DEVELOPMENT[2]
    assert v['m_openEvent']['m_argumentBindings'] == ['team'] and like['name'] == 'Mentoring' and like['PropertyValue']['m_panelIDRef']['m_AssetGUID'] == 'old'
    src = open(os.path.join(ROOT, 'plugin/Outlier/TrainingPages.cs'), encoding='utf-8').read()
    assert '"TrainingDevelopmentReport"' in src


def test_the_holiday_window_belongs_to_no_page():
    """0.46.1: opened from Career, it turned the bar and the list to Fixtures, because the map had it there. It lies over any page"""
    asked = {k for _, _, *pages in N.MAIN for p in pages for k in (p[1] if p[0] == 'hidden' else [p])}
    holiday = (N.P, 'Calendar', 'Go On Holiday')
    assert holiday not in asked and holiday in N.LEFT_OUT
    cs = open(os.path.join(ROOT, 'plugin/Outlier/TabRule.cs'), encoding='utf-8').read()
    tabs = cs[cs.index('HashSet<string> Tabs'):].split('};')[0]
    assert '"ScoutingRangeCard"' in tabs and 'GoOnHoliday' not in tabs                 # and FM is told to leave the bar alone, as for every window that is no tab


def test_a_hidden_tab_is_one_whose_condition_never_holds():
    """FM shows a tab when all its conditions hold (PanelSubtabInfo.get_Condition) but looks pages up without asking them; the
    conditions FM had are taken off, or one that FM never answers would hold up the whole bar (AreAllSubtabsReady)"""
    e = {'name': 'x', 'ChildList': [1], 'PropertyValue': {'m_conditionGates': [{'old': 1}], 'm_conditionArgs': [{'old': 1}], 'm_isPossiblePrimaryOverride': 1}}
    h = N.never(e, 'Squad')
    assert h['PropertyValue']['m_conditionGates'] == [{'m_binding': {'m_path': 'const.Eighteen'}, 'm_mode': 1, 'm_invert': 0, 'm_operator': 2, 'm_value': -1}]
    assert h['PropertyValue']['m_conditionArgs'] == [] and h['ChildList'] == [] and h['PropertyValue']['m_isPossiblePrimaryOverride'] == 0
    assert e['PropertyValue']['m_conditionGates'] == [{'old': 1}]                      # FM's own entry is left as it was


def test_no_two_pages_wait_for_the_same_condition():
    """in 0.21 Squad had no tabs and Finances kept those of Tactics: every hidden page asked for const.False, and a list that FM
    fills again takes such an ask away from all the others (navigation.py NEVER)"""
    assert set(N.SPARE) == {key for key, *_ in N.MAIN if _hidden(key)} and len(set(N.SPARE.values())) == len(N.SPARE)
    assert not set(N.SPARE.values()) & {'True', 'False', 'NullRef', 'EmptyString', 'Zero', 'One'}
    def page(key, *paths): return key, 1, key, [({'PropertyValue': {'m_conditionGates': [{'m_binding': {'m_path': p}} for p in paths]}}, [])]
    assert N.shared([page('Squad', 'const.False'), page('News', 'const.false')]) == ['const.false']
    assert N.shared([page('Squad', 'a', 'a'), page('News', 'b')]) == []


def test_every_page_in_the_list_has_a_tooltip():
    """RailCards.cs finds a page by its button: a page added to the list, or a button renamed, needs its card there"""
    src = open(os.path.join(ROOT, 'plugin/Outlier/RailCards.cs'), encoding='utf-8').read()
    block = re.search(r'Pages =\s*\{(.*?)\};', src, re.S).group(1)
    cards = re.findall(r'\("(\w+)", "(\w+)"\)', block)
    assert [k for _, k in cards] == [m[0] for m in N.MAIN]
    assert all(button == N.KEEPS.get(key, f'Olr{key}Button') for button, key in cards)


def test_the_open_pages_name_is_the_one_heading():
    """page_heading and news_home (navigation.py): the plugin and the sheet know nothing of them but the lower header"""
    assert re.search(r'\.olr-news-home (\.site-header-container){3} \{\s*height: 132px', CSS)
    src = open(os.path.join(ROOT, 'builder', 'navigation.py'), encoding='utf-8').read()
    assert "head.add_class(row[0], 'olr-hide')" in src and "page.add_class(root[0], 'olr-news-home')" in src


class _Bar:
    """FM's rows for the name in the top bar (SecondaryNavigationBar), as one_name_panel reads them: a row, its picture, name and arrows"""
    KINDS = ('Player', 'Comp', 'Club', 'Nation', 'continent', 'nationalteam')

    def __init__(self, flick='QuickFlick'):
        self.refs, self.kids, self.names, self.saved = {}, {}, {}, False
        def el(name, up=None, classes=()):
            r = len(self.refs) + 1; self.refs[r] = {'data': {'m_Classes': list(classes)}}; self.kids[r] = []; self.names[r] = name
            if up: self.kids[up].append(r)
            return r
        self.switch = el('ViewedEntityTypeSwitch'); base = el('BaseLayer', self.switch); el('MainTabText', base, ['thematic-xl'])
        for k in self.KINDS:
            row = el(k, self.switch); el('', row); el(k + 'Name', row, ['thematic-xs']); el(k + flick, el('', row))
        el('', el('Fixture', self.switch), ['thematic-xs'])

    def named(self, name): return [r for r, n in self.names.items() if n == name]
    def children(self, r): return self.kids[r]
    def sd(self, ref): return {'data': {'name': next(self.names[r] for r in self.refs if self.refs[r] is ref)}}
    def add_class(self, r, c): self.refs[r]['data']['m_Classes'].append(c)
    def having(self, c): return [self.names[r] for r in self.refs if c in self.refs[r]['data']['m_Classes']]
    def save(self): self.saved = True


def test_the_name_panel_has_one_width_whatever_the_name():
    """The owner, 25 Dec 15:59, of a player's name in the top bar: "Can this not have the arrows move each time. The panel should be the
    same size irrespective of length." The row has the width, the name takes what the arrows leave"""
    class Ctx: aspect = '21:9'
    ctx = Ctx(); bar = _Bar(); ctx.tree = lambda name: bar
    assert N.one_name_panel(ctx) and bar.saved
    assert bar.having('olr-nav-who') == list(_Bar.KINDS)                          # not Squad, Tactics ...: their names never change
    assert bar.having('base-template-grow') == [k + 'Name' for k in _Bar.KINDS]
    wide = int(re.search(r'\.olr-nav-who \{\s*width: (\d+)px', CSS).group(1))
    assert wide - 20 - 18 >= 140                                                 # a picture, the arrows; "Wolverhampton Wanderers" is 138
    for other in (_Bar('Arrows'), None):                                         # not what FM ships: left alone
        ctx.tree = lambda name: other
        assert N.one_name_panel(ctx) is None and not (other and other.saved)


class _Doc:
    """a template as large_arrows reads it: elements with their classes, the template they are an instance of and their parent"""
    def __init__(self): self.refs, self.kids, self.names, self.saved = {}, {}, {}, False
    def el(self, name='', up=None, classes=(), alias=''):
        r = len(self.refs) + 1; self.kids[r] = []; self.names[r] = name
        self.refs[r] = {'data': {'m_Classes': list(classes), 'm_TemplateAlias': alias, 'm_Parent': {'rid': up or -2}}}
        if up: self.kids[up].append(r)
        return r
    def named(self, name): return [r for r, n in self.names.items() if n == name]
    def children(self, r): return self.kids[r]
    def add_class(self, r, c): self.refs[r]['data']['m_Classes'].append(c)
    def save(self): self.saved = True


def test_the_arrows_beside_a_name_fill_the_end_of_its_panel(monkeypatch):
    """The owner, 27 Dec 14:32, on 0.43: "Arrows could be larger/easier to select." Neither the panel nor the tabs after it move for that"""
    import pitch
    put = {}
    class Ink:
        def __init__(self, ctx, t): self.t = t
        def put(self, r, **p): put.setdefault((id(self.t), r), {}).update(p)
        def save(self): put[id(self.t)] = True
    monkeypatch.setattr(pitch, 'Inline', Ink)
    def docs(places=8):
        bar, flick = _Doc(), _Doc()
        here = [bar.el(up=bar.el(), alias='OverviewQuickFlick') for _ in range(places)]
        end = bar.el(classes=['align-self-stretch-class', N.PANEL_END], alias='layout-divider-solid-vertical'); bar.el(alias='layout-divider-solid-vertical')
        up, down = flick.el('QuickFlickUp'), flick.el('QuickFlickDown'); return bar, flick, here, end, (up, down), (flick.el(up=up), flick.el(up=down))
    class Ctx: aspect = '21:9'
    bar, flick, here, end, buttons, marks = docs(); ctx = Ctx(); ctx.tree = lambda name: {N.SB: bar, 'OverviewQuickFlick': flick}[name]
    assert N.large_arrows(ctx) and bar.saved and flick.saved and put[id(bar)] and put[id(flick)]
    wide, high, over = N.ARROW; at = lambda t, r: put[(id(t), r)]
    assert wide * high >= 4 * 14 * 11                                                                     # FM's: 14 x 11
    assert all((at(flick, b)['width'], at(flick, b)['height'], at(flick, b)['opacity']) == (wide, high, 1.0) for b in buttons)
    # 15:55, on 0.44: "Tidier please." No boxes at any time; the mark under the mouse is lit
    assert all(at(flick, b)['background_color'][3] == 0 and flick.refs[b]['data']['m_Classes'] == ['olr-flick-key'] for b in buttons)
    lit = re.search(r'\.olr-flick-key:hover \.olr-flick \{([^}]*)\}', CSS).group(1)
    assert 'background-color: var(--olr-fill-20)' in lit and 'opacity: 1;' in lit                         # twice as far from the panel as --olr-hover-soft, in every theme
    chrome = open(os.path.join(ROOT, 'skin/outlier/styles/chrome.uss'), encoding='utf-8').read()
    assert all('--olr-fill-20:' in re.search(r'\.olr-bar-club \.nav-on-%s\S* \{([^}]*)\}' % x, chrome).group(1) for x in ('light', 'dark'))
    assert all(flick.refs[m]['data']['m_Classes'] == ['olr-flick'] and (at(flick, m)['width'], at(flick, m)['height']) == (16.0, 16.0) for m in marks)
    middle = lambda i, top: top + high / 2 + at(flick, marks[i])['top']
    first, second = middle(0, 0), middle(1, high + at(flick, buttons[0])['margin_bottom'])
    assert 14 <= second - first <= 16 and abs((first + second) / 2 - (2 * high + 1) / 2) < 0.6               # a pair, in the panel's middle
    assert re.search(r'\.olr-flick \{\s*-unity-background-image-tint-color: var\(--olr-text\)', CSS)        # dark on a light club colour, as the bar's words are
    field = float(re.search(r'secondary-entity-default \{[^}]*?height: (\d+)px', CSS).group(1))
    assert 2 * high + at(flick, buttons[0])['margin_bottom'] <= field == N.PANEL_HIGH                      # both in the panel, none on the club's strip
    pad = float(re.search(r'#ViewedEntityTypeSwitch \{\s*padding-right: (\d+)px', CSS).group(1))
    put_here = at(bar, here[0]); assert over == pad and -put_here['margin_right'] <= pad - 2                # they end before the panel's line
    assert put_here['margin_left'] + wide + put_here['margin_right'] == 18                                # what they take of the row is what FM's took: 4 + 14
    for r in here: assert at(bar, r) == put_here and put_here['flex_shrink'] == 0 and at(bar, bar.refs[r]['data']['m_Parent']['rid'])['height'] == field
    assert N.PANEL_END not in bar.refs[end]['data']['m_Classes']                                          # nothing of FM's lies over them
    for places in (7, 9):                                                                                 # not what FM ships: left alone
        put.clear(); bar, flick, *_ = docs(places)
        assert N.large_arrows(ctx) is None and not put and not bar.saved and not flick.saved
    Ctx.aspect = '16:9'; put.clear(); bar, flick, *_ = docs(8); assert N.large_arrows(ctx) and put        # the same bar at 16:9


class _Switch:
    """FM's switch between a plain tab and one with a menu (SecondaryTabButton), as lone_choice reads it"""
    def __init__(self, count):
        import struct
        from engine import ENUM_T, INT_T, arg, path_vf_arg
        self.var = {'m_argumentBytes': list(b'\x03' + arg(ENUM_T, struct.pack('<i', 4)) + arg(INT_T, struct.pack('<i', count)) + path_vf_arg('row.ChildListCount'))}
        self.refs = {7: {}}; self.saved = False

    def named(self, name): return [7] if name == 'ButtonOrDropdownSwitch' else []
    def sd(self, ref): return {'data': {'Binding': {'m_visualFunction': {'m_inputs': {'m_variable': self.var}}}}}
    def save(self): self.saved = True


def test_a_menu_of_one_is_no_menu():
    """The owner, 23 Dec 17:12: "Remove drop downs where there is only one option": FM's "more than 0 pages" becomes "more than 1\""""
    class Ctx: aspect = '21:9'
    fm, want = _Switch(0), _Switch(1)
    ctx = Ctx(); ctx.tree = lambda name: fm if name == 'SecondaryTabButton' else None
    assert N.lone_choice(ctx) and fm.saved and fm.var == want.var
    assert N.lone_choice(ctx) is None        # not what FM ships: left alone


def test_back_and_forward_come_before_the_badge():
    """The owner, 23 Dec 17:12: "Switch club and navigation icons". FM's own order; the list used to put the badge first"""
    src = open(os.path.join(ROOT, 'builder', 'navigation.py'), encoding='utf-8').read()
    assert "row.index(b['crest']) != row.index(b['back']) + 1" in src and "ch.insert(ch.index({'rid': b['back']})" not in src


def test_the_plugin_knows_the_page_each_row_opens():
    """MarkBook.Listed: a page the list opens is no bookmark (owner, 23 Dec 22:34)"""
    src = open(os.path.join(ROOT, 'plugin/Outlier/MarkBook.cs'), encoding='utf-8').read()
    listed = {int(n) for line in src.split('Listed_ = new()')[1].split('};')[0].splitlines() for n in re.findall(r'\d+', line.split('//')[0])}
    uid = {p[1]: int(p[0]) for p in (line.split() for line in open(os.path.join(ROOT, 'plugin/Outlier/data/pages.txt'), encoding='utf-8')) if len(p) > 1}
    rows = {uid[g] for g in N.PANELS}
    # Squad opens First Team, not the overview FM knows it by; the shortlist is a tab of Scouting
    assert listed == rows - {1355920640, 811968000} | {1381513472}
    assert len(listed) == len(N.MAIN)


def test_a_cups_status_is_read_with_all_its_words():
    """0.46.1: "FA Cup: Arsenal" in the side list. FM's status of a cup not begun is a sentence with the club as a link, and Text reads a link's name alone"""
    src = open(os.path.join(ROOT, 'plugin/Outlier/RailRead.cs'), encoding='utf-8').read()
    assert 'o.Words(comp, Status,' in src and 'o.Text(comp, Status,' not in src
