"""The skin folder for each screen shape Outlier is built for (docs/release-16x9.md).

21:9 is skin/outlier exactly. 16:9 is skin/outlier with two kinds of declared change:
- files in skin/variants/16x9/ replace (or add to) the files at the same path, e.g. the backdrop pictures drawn for a
  16:9 screen; one named <sheet>.add.uss goes at the end of <sheet>.uss instead: rules of its own that come after all of them;
- USS_EDITS change single rules: each names a sheet, the rule's selector exactly as written there (whitespace and
  comments aside) and the properties to set (None removes one); None instead of the properties drops the rule.
An edit whose selector isn't in its sheet exactly once raises ValueError, so a renamed rule can't ship unedited.

Used by the installer (and its selftest) and by the tests. Needs only the standard library.
"""
import os, re

ASPECTS = ('21:9', '16:9')                 # the same as engine.ASPECTS (engine needs UnityPy; this must not)
# the shapes whose installer is attached to a published release (release.yml): 16:9 joins once it has been checked in
# game at 16:9 (plan task 7); until then it is built and tested, not shipped
RELEASED = ('21:9',)
ADD = '.add.uss'
OVERLAY_DIRS = {'16:9': '16x9'}            # folder under skin/variants/ whose files replace the skin folder's

# (sheet, selector, {property: value or None} or None), applied in order.
USS_EDITS = {'21:9': [], '16:9': [
    # Player overview: the profile chart shares its column with the traits here, with no room to give the names over and under
    # the wheel their full height (playerpage.state)
    ('styles/profile.uss', '.olr-pf-radar .spider-chart-label-name.spider-chart-label-name.spider-chart-label-name', None),
    # Around The World: 21:9's four columns need 1,988 units at their least (feature 670, More Stories 240, transfers
    # 342, competition hub 700, gaps 36) and the 16:9 page is 577.5 units narrower. The hub keeps the width of FM's
    # four-column league table (330) and shares what is left with More Stories (least 200): 1,578 at their least.
    # Exact widths are checked in game at 16:9 (plan task 7).
    ('styles/rework.uss', '.olr-atw-stories.olr-atw-stories.olr-atw-stories', {'min-width': '200px'}),
    ('styles/rework.uss', '.olr-atw-hub.olr-atw-hub.olr-atw-hub',
     {'width': None, 'min-width': '330px', 'flex-grow': '1', 'flex-shrink': '1'}),
    # 16:9 checks 1-2 (20 Dec, S7): Squad Planner > Full Squad View. 21:9's (then 330-unit) position cards overlapped at 16:9
    # (GK / D (C) / DM) and cut the ST card at the pitch's edge; FM's own cards (about 208) cut names at 108.5 units
    # ("Aleksandar Spaso...") with 55 units between card columns. The pitch's six lines are 262-263 units apart at 16:9
    # (dump c2spl: 1,573-unit pitch, slot 261.6, D (C) at 263.4), so 240-unit cards leave about 23 between columns (26
    # between rows) and give a name 140 units (240 less the numbers' 20.1 and the stars' 79.6): the test save's longest
    # player names measure 136.4 and 132.9 at the cards' 12 px.
    ('styles/ultrawide.uss', '.olr-fullsquad-pitch .playerindicator_container.playerindicator_container.playerindicator_container',
     {'max-width': '240px', 'width': '240px'}),
    # 16:9 check (20 Dec, S4): FM's own count of bookmarks stays at 16:9 (patches.all_bookmarks), so its "(+N)", the number
    # of bookmarks the bar leaves to the menu beside it, shows again (21:9 lists them all and hides it).
    ('styles/chrome.uss', '#BookmarksText', None),
    # 16:9 check 2 (20 Dec, S4, dump c2bkm): FM fits that count to its own fixed width for the layout, not to the bar
    # (GameWorldTabsAndBookmarksModule.UpdateMaxBookmarks measures each label against the breakpoint's width), so 21:9's
    # list, which takes the bar's free width, left 188 units on Squad Planner (list 599.4, its four bookmarks 411.2) and
    # about 500 on the Portal empty between the last bookmark and its "(+9)". At 16:9 the bar is laid out as FM's own:
    # the section tabs take the free width (FM's .flex-grow-class on them) and the bookmarks' slot hugs the bookmarks,
    # the "(+N)" and the menu button at the bar's right end. The tabs still never shrink.
    ('styles/chrome.uss', '#SecondaryNavigationBarTabs', {'flex-grow': '1'}),
    ('styles/chrome.uss', '.olr-bookmarks-slot.olr-bookmarks-slot', None),
    # 16:9 check 2 (20 Dec, S6, dump c2pps): Portal > Overview Player Stats. 21:9's one line per stat (label 340 units,
    # then the player, then the value) needs about 380 units; at 16:9 the list is 335 wide, so the labels ran 32 units
    # out on the left and the players had no width at all. FM's own two lines (label over the player, value beside
    # them), the label in Outlier's colour; the list scrolls through the ten as FM's does.
    ('styles/screens.uss', '.olr-portal-stats #LeftFrame', None),
    ('styles/screens.uss', '.olr-portal-stats #Subtitle',
     {'width': None, 'flex-shrink': None, 'margin-left': None, 'margin-right': None}),
    ('styles/screens.uss', '.olr-portal-stats #PlayerFrame', None),
    # The new-game pages at 16:9 (1,680 units wide): margins of 20, so FM's 20 grid columns (1,625) fit; two columns of
    # clubs in place of three (startmenus.PICK_COLUMNS), on lower rows so that nine still show; narrower side panels.
    ('styles/startmenus.uss', '.olr-journey', {'width': '1640px'}),
    ('styles/startmenus.uss', '.olr-setup-page', {'margin': '36px 20px 0 20px'}),
    ('styles/startmenus.uss', '.olr-setup-foot', {'margin': '18px 20px 24px 20px'}),
    ('styles/startmenus.uss', '.olr-setup-grid', {'margin': '36px 20px 0 20px'}),
    ('styles/startmenus.uss', '.olr-setup-top', {'margin': '36px 20px 18px 20px'}),
    ('styles/startmenus.uss', '.olr-team-side', {'width': '340px'}),
    ('styles/startmenus.uss', '.olr-league-name', {'font-size': '14px'}),
    ('styles/startmenus.uss', '.olr-club-facts', {'width': '400px'}),
    ('styles/startmenus.uss', '.olr-pick-in', {'height': '62px'}),
    ('styles/startmenus.uss', '.olr-league-nation', {'width': '170px'}),
    ('styles/startmenus.uss', '.olr-league-set', {'width': '80px'}),
    ('styles/startmenus.uss', '.olr-step', {'width': '130px'}),
    ('styles/startmenus.uss', '.olr-badge-head', {'width': '330px'}),
    ('styles/startmenus.uss', '.manager-creation-main-interaction-panel.manager-creation-main-interaction-panel.manager-creation-main-interaction-panel',
     {'padding': '36px 20px 24px 20px'}),
    # The page list is a strip of icons at 16:9 that opens over the page (Nathan, 27 Dec: "Build all as drawn"; RailFold.cs; what it has of its
    # own: styles/navigation.add.uss). FM's 20 columns of tiles need a page of 1,648.6 units (20 x 82.03 + 8), with 12 of it free at each side.
    # The page is 1,649: it begins 7 under the strip of 44 and ends 6 past the screen, so its tiles stand 5 from the strip and 6 from the edge.
    # A wider strip costs a column. Rows: 8 + 20 + 3 x 35 + 19 x 26 = 627 of 889; the bookmarks scroll in the rest. The icon stands in the
    # middle of the strip, the name begins just past its edge.
    ('styles/navigation.uss', '.olr-railed .main-card-report-body.main-card-report-body, .olr-railed .main-menu-layer-body.main-menu-layer-body',
     {'left': '37px', 'right': '-6px'}),
    ('styles/navigation.uss', '.olr-rail .olr-nav-main', {'height': '26px', 'padding': '0 16px 0 10px'}),
    ('styles/navigation.uss', '.olr-rail .olr-ico', {'margin-right': '15px'}),
]}


def _check(aspect):
    if aspect not in ASPECTS: raise ValueError(f'unknown screen shape {aspect!r}: one of {", ".join(ASPECTS)}')


def _walk(root):
    out = {}
    for d, _, names in os.walk(root):
        for n in names:
            p = os.path.join(d, n)
            with open(p, 'rb') as f: out[os.path.relpath(p, root).replace(os.sep, '/')] = f.read()
    return out


_COMMENT = re.compile(r'/\*.*?\*/', re.S)


def _norm(sel):
    return ' '.join(_COMMENT.sub(' ', sel).split())


def _masked(css):
    """css with every comment blanked to spaces, so rule positions match the original"""
    return _COMMENT.sub(lambda m: re.sub(r'[^\n]', ' ', m.group(0)), css)


def _set(body, prop, value):
    """body with prop set to value, removed (value None) or appended"""
    decl = re.compile(r'(?<![\w-])' + re.escape(prop) + r'\s*:[^;}]*;?')
    if value is None:
        return re.sub(r'(\n[ \t]*|[ \t]*)(?<![\w-])' + re.escape(prop) + r'\s*:[^;}]*;?', '', body, count=1)
    if decl.search(body):
        return decl.sub(lambda m: f'{prop}: {value};', body, count=1)
    trail = re.search(r'\s*$', body).group(0); core = body[:len(body) - len(trail)]
    if '\n' in body:
        indents = re.findall(r'\n([ \t]*)\S', body)
        return core + f'\n{indents[-1] if indents else "    "}{prop}: {value};' + trail
    return core + f' {prop}: {value};' + trail


def edit(css, selector, props):
    """css with the one rule whose selector is selector changed as props says (None drops the rule)"""
    hits = [m for m in re.finditer(r'([^{}]+)\{([^{}]*)\}', _masked(css)) if _norm(m.group(1)) == _norm(selector)]
    if len(hits) != 1: raise ValueError(f'{selector!r}: {len(hits)} rules (need exactly 1)')
    m = hits[0]
    if props is None:                       # from the selector's first character to the brace, and its line end
        start = m.start(1) + len(m.group(1)) - len(m.group(1).lstrip())
        end = m.end() + (1 if css[m.end():m.end() + 1] == '\n' else 0)
        return css[:start] + css[end:]
    body = css[m.start(2):m.end(2)]
    if '/*' in body: raise ValueError(f'{selector!r}: a comment inside the rule; edit it by hand')
    for prop in props:      # the later of two declarations wins, so editing only one could change nothing
        if len(re.findall(r'(?<![\w-])' + re.escape(prop) + r'\s*:', body)) > 1:
            raise ValueError(f'{selector!r}: {prop} is declared more than once in the rule')
    for prop, value in props.items(): body = _set(body, prop, value)
    return css[:m.start(2)] + body + css[m.end(2):]


def skin(base, aspect, overlays=None):
    """{relative path: bytes} of the skin folder for aspect. base is the 21:9 folder (skin/outlier); overlays is the
    folder holding the per-shape folders (default: skin/variants beside base)."""
    _check(aspect)
    files = _walk(base)
    sub = OVERLAY_DIRS.get(aspect); add = {}
    if sub:
        over = os.path.join(overlays or os.path.join(os.path.dirname(os.path.abspath(base)), 'variants'), sub)
        # a package without its shape's files would install the other shape's pictures: refused, not silent
        if not os.path.isdir(over): raise ValueError(f'{over}: the {aspect} files are missing')
        for name, data in _walk(over).items():
            if not name.endswith(ADD): files[name] = data; continue
            sheet = name[:-len(ADD)] + '.uss'
            if sheet not in files: raise ValueError(f'{sheet}: not in the skin, {name} belongs at its end')
            add[sheet] = data
    for sheet, selector, props in USS_EDITS.get(aspect, []):
        if sheet not in files: raise ValueError(f'{sheet}: not in the skin')
        files[sheet] = edit(files[sheet].decode('utf-8'), selector, props).encode('utf-8')
    for sheet, data in add.items(): files[sheet] += data          # after the edits: they look for a rule that stands once
    return files
