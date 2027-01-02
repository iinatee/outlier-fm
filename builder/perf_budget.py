"""Outlier's performance budget: checks that keep the skin light on FM's UI.

The owner's rule for Outlier is that it must never make FM cumbersome. Most of what makes a UI Toolkit skin slow is
measurable before FM ever starts, so this script checks it on every push (tests/test_perf_budget.py) and can be run by
hand:

    python builder/perf_budget.py                       # the skin in skin/outlier
    python builder/perf_budget.py --skin path/to/outlier
    python builder/perf_budget.py --bundles ORIG_DIR PATCHED_DIR   # also compare patched bundles against FM's originals

What it measures, and why it costs FM time:
- Style sheet size and selector count. FM matches every selector bucket against every element it restyles, so more
  selectors means slower screen builds. Outlier's sheets sit on top of FM's own (thousands of rules), so ours should stay
  a small fraction of that.
- Universal selectors (`*` as the last part). Unity checks those against every element on every restyle.
- Bare element-type selectors as the last part (`TemplateContainer`, `Button`). Checked against every element of that
  type, and types like TemplateContainer are everywhere. Allowed, but counted.
- Selector depth (how many ancestors a selector names). Deep selectors walk further up the tree for each candidate.
- :hover selectors. Each one makes the elements it can match restyle when the mouse moves over them.
- Transitions. Animated properties repaint every frame while they run; Outlier only ever sets them to 0s.
- Images. Every background image is decoded and uploaded to the GPU; large ones cost load time and memory.
- Patched bundles (optional): file size growth and the number of elements each template gains. Every element added to a
  template is built, styled and laid out each time that screen opens (of a switch's two sides, the one that shows).

A budget is a ceiling, not a target. Raising one is a deliberate change: edit BUDGET below in the same commit as the
change that needs it, and say why in the commit message.
"""
import argparse, os, re, sys

BUDGET = {
    'sheet_bytes_total': 350_200,     # all .uss files together, without their comments, which no element is ever checked against (after
                                      # 0.11.0: 249.7 KB. Up to then the comments counted: 13 Dec 2026: 75 KB; 20 Dec, v1.0's 16:9 fixes: 151.0 KB,
                                      # 31 KB of it the comments that record each rule's measurements; 21 Dec, the scale
                                      # changeable in game: 215.6 KB, 67 KB of it the two scale sheets, read once at start;
                                      # the Data Hub's own scale beside the attributes': 234.7 KB, 19 KB of it its sheet; 0.10.7,
                                      # the classes FM names after a colour and the morale faces: 243.3 KB;
                                      # contract and transfer talks as one sheet: 10.5 KB; 0.10.14, the same pages put
                                      # right after their first look in game (loan rows, promises, notes): 259.1 KB;
                                      # the start menu and its six new-game screens as one sheet: 274.7 KB; 0.10.17, room
                                      # for the screens the owner asked for on 22 Dec, read once at start like the rest: 290 KB; after 0.30, 39 KB of
                                      # colour themes in one sheet, which only the root element is ever checked against; after 0.32: 322 KB,
                                      # the seven colour sets, five accents, pitch and background choices: the root's classes too; after 0.34: 334 KB,
                                      # the positions' colours in each theme, 15 variables more in classes only the root has, one of them at a time)
                                      # 25 Dec, row heights in tables without one of FM's, and the purple behind its windows gone: 0.7 KB more;
                                      # 26 Dec, a highlight colour of your own, 24 hues taken out of the club themes: 0.6 KB more;
                                      # after 0.48.2: 0.1 KB for a contract's length, whole in its field;
                                      # for 0.49: the in-game editor's pages, 1.7 KB in a sheet of their own;
                                      # after 0.50: the mark of the open page as an element that moves, 0.8 KB: how it looks, and FM's lit row and tab without theirs
                                      # after 0.56.0: the in-game editor's lists say how their rows stand, 1.3 KB: FM's own class has them beside each other
                                      # after 0.57.0: the in-game editor with its panel and without, 0.8 KB and 5 selectors
                                      # after 0.60.2: messages in one frame, 4.5 KB and 36 selectors, all but the head's under FM's message grid or in classes of ours
    'sheet_bytes_each': 50_000,       # any one sheet (40 KB until the themes got the positions' colours: themes.uss, 31 classes of the root's own)
    'selectors_total': 1_789,         # selectors across all sheets (13 Dec: 352; 20 Dec, v1.0's 16:9 fixes: 801; 21 Dec, the
                                      # scales: 1270, of which 294 are single classes only the root element can have: Unity
                                      # finds rules by class, so no other element is ever checked against them; 0.10.7,
                                      # FM's colour-named classes and the morale faces: 1349, the 79 new ones by a class too;
                                      # contract and transfer talks: 1456, the new ones by ids those pages alone have;
                                      # 0.10.14, 19 more of that kind: 1487; the start menu and
                                      # its six new-game screens: 1656, 150 of its 194 end in a class or
                                      # id only those screens have, the rest in FM's tile and button classes: 0.05% more
                                      # rule checks over the 60 largest in-game dumps, tools/style-cost; 0.10.17: the
                                      # root-only classes are counted on their own below, which leaves 1360 of these; 0.11.0: 1496, its
                                      # last 100 cost 0.10% more rule checks (tools/style-cost). After it, room for the owner's list of
                                      # 23 Dec 03:22: 100 more, none of FM's own classes last, 0.5% more rule checks at most. After 0.32: 1640,
                                      # condition, sharpness and position marks in the chosen colours, each by a class only those marks have;
                                      # after 0.37: one more, on one element of the settings during a match, which has no shade behind it;
                                      # after 0.43: one more, on the two marks of the arrows beside a name in the top bar;
                                      # after 0.44: one more, on 18 buttons that stay light under the mouse,
                                      # and one on the two marks of those arrows, lit under the mouse now that they have no boxes;
                                      # after 0.47: one more, on the name of a player on loan, by a class only such a row has;
                                      # after 0.48.2: one more, on the length of a contract, by the id of that row;
                                      # after 0.50: eight for the mark of the open page, all of them by classes only the bar and the list have;
                                      # for 0.49: 13 more for the in-game editor, five by classes only its pages have, and eight for an
                                      # attribute's number in its edit box, which has a colour of its own that keeps the row's out;
                                      # and 20 for the page list as a strip of icons (1.6 KB, until then 16:9's alone: MORE_169), all by classes
                                      # and ids that only that list and what holds the pages have,
                                      # and 23 for the in-game editor as cards (1.7 KB: its tabs, and the kits' list, which is FM's one list in another shape), by classes only it has,
                                      # and 18 more after 0.56.0: how the rows of its lists stand, by how many there are, two of them on rows of FM's class inside its own)
    'root_only_selectors': 370,       # the colours' classes that only the game's root element gets (ROOT_ONLY). Unity finds
                                      # rules by class, so no other element is ever checked against them. After 0.30: 294 and
                                      # the 31 colour themes, 24 of them the hues of "Your club"; after 0.32: 341, with
                                      # the accents, the pitch and three more colour sets; after 0.36: 365, the 24 hues as highlight colours
    'universal_rightmost': 0,         # `... > *` / `... *` : never
    'type_rightmost': 20,             # selectors ending in a bare element type (13 Dec: 17)
    'max_depth': 5,                   # compound parts in one selector, e.g. `.a .b > .c` is 3
    'hover_selectors': 74,            # selectors with :hover (13 Dec: 35; 0.11.0: 64; six for bookmark headings and boxed choices; one for the arrows beside a name; three for a message's rows and buttons)
    'image_bytes_each': 256_000,      # any one image file in the skin
    'image_bytes_total': 2_000_000,   # all images in the skin
    'image_px_each': 1024,            # longest side of any one image
    'bundle_growth_pct': 4.0,         # patched bundle file size vs FM's original (3.0 until 0.33: preferences.py, 35 KB in the shared bundle; 3.5 until 0.38: every setting in the match settings window, 16 KB there, read once at the start)
    'match_growth_pct': 4.5,          # the match's own file (531 KB, a twentieth of the others): its menus and bars are all laid out anew (4.0 until 0.39: Shouts and Tweaks in boxes that keep their size, 2.8 KB more in the file for 16:9)
                                      # (after 0.18: 17 KB, most of it styles written on 5 templates; 19 elements more)
    'page_map_growth_bytes': 16_000,  # FM's page map (22.6 KB) is judged by bytes: 0.10.19 adds 19 page lists, 12.7 KB, read
                                      # once at start and no elements on screen
    'template_growth_elements': 40,   # elements one template may gain (13 Dec: most is 13)
    'template_growth_total': 400,     # elements all templates of a bundle may gain together, without those in REPLACES (13 Dec: 58;
                                      # 23 Dec, 0.13: 237 and 236, what was taken away counted against it;
                                      # 0.33: 383, of which 96 are the boxes of FM's Preferences, made only while that window is open)
}

# What the 16:9 skin may have beyond that: the steps in which the top bar makes room for a page's tabs (navigation.add.uss), by classes and ids that only
# the bar has; after 0.48.2 the contract and transfer talks where FM's cards are 312 wide (negotiation.add.uss): 1.4 KB, by ids and classes those pages alone have,
# and the list of roles on a team's Staff tab (cards.add.uss): 0.3 KB, three rules under one class that only that list gets
MORE_169 = {'sheet_bytes_total': 2_100, 'selectors_total': 27}

PAGE_MAP = 'ui-globalnavigation_assets_all.bundle'   # navigation.py
IMAGE_EXT = ('.png', '.jpg', '.jpeg', '.tga')


# Templates that may gain more, since what they gain stands in place of other templates' elements, which this count can't see
# (counted with every template inside them, on the test save's players, 22 Dec): the profile's header is 262 elements for a
# player of one's own where FM's is 253, 241 for one not scouted (232); the pop-up's top 181 where FM's banner and Coach
# Report panel are 118 and a tile's frame.
# After 0.47: 7 more in each for a player on loan (the mark in the card, the club the player came from). For everyone else four of them are made,
# two switches and a box in each.
# tactics.py: FM's phone templates, which a PC never shows, hold the modules of the instructions screens: the
# player's card has the instructions FM kept in six templates and a pop-up each. From 0.13 the two
# sides of Team Instructions have their instructions written where they stand, not in small templates: counted with everything
# inside, the page is 698 elements where 0.12.0's was 710, and the player's card 459 where it was 448.
# playerviews.py: five table cells no table or page of FM's uses, so nothing of FM's gains anything: a cell is 6 to 13 elements where
# FM's own cell with the position over the role is 12, and is only made in a view with its column.
# matchdata.py: the paused match on one page, over a file of FM's that nothing shows, in place of the grid with its ten tiles (a frame,
# head and menu each) that OverviewPrototype had: made when a match is paused or over, not while it is played. The page Outlier
# draws instead (_now) and those tiles are the two sides of a switch: only the one that is shown is made. matchmenus.py and
# matchtactics.py: a tweak's row stands once in its group instead of once with a pop-up of its own, and the table on Tactics is FM's page
# with its foot written out, in place of that page.
REPLACES = {'report-player-banner-max': 145, 'report-player-banner-tooltip': 73, 'PlayerInstructionsCard': 75,
            'TacticsInPossessionTile_Phone_4x4': 325, 'TacticsOutOfPossessionTile_Phone_4x4': 130,
            'PlayerAbilityCellWithBorder': 5, 'StandardLabelCellColouredTextNegativePositive': 6, 'StandardDataDisplayCellValueRange': 5,
            'WageCashCell': 10, 'StandardLabelCellCashShort_reg14px-bold': 7,
            'PassMaps_BlockPhone': 460, 'TacticalTweakDropdownRow': 36, 'StaffAllMembersPhoneTableBlock': 22,
            'PassMaps_ComparisonBlockPhone': 127,          # the 28 instructions the match pages read (matchset.py), four made in a frame, and momentum and passing a second time for Full Match
            'PlayerSelectionCard': 86,        # picking a player as one page, its right side in three frames where nothing moves (owner 25 Dec 2026 20:13): the list, the player and the facts written out here, in place of FM's grid and its seven tiles, each a template with its own frame
            'TacticalPlannerCreateNewTactic': 120,        # its three steps written out in one template (and the key to the styles' arrows), in place of FM's cards and tabs in others; a step is made when it is first shown
            'AllPreferencesBlock': 67,        # every section of FM's Preferences one under the other (owner 26 Dec 2026: "All preferences should come back, but cleaner"): eight headings and two columns under each, made only when that page is opened
            'NonPlayerReportPreviewTooltip': 135,        # the staff pop-up as one card (staffpopup.py), in place of a grid with its tile and FM's banner; two of each list of attributes, of which FM makes one (by their job or the one pressed); made while the mouse is on the icon
            'TacticsPositionCombined': 45}          # a marker: feet, face and where to press for instructions (37), in a match his rating and condition (8)

# One class and nothing else, put on the root element by ScaleUi.cs: a look (.olr-scale-..., .olr-data-...), or one step in
# one swatch (.olr-a14-c03, .olr-b2-c03). tools/scale_uss.py writes them.
# .olr-theme-..., .olr-accent-...: a colour theme and a highlight colour (Theme.cs, ThemeUi.cs), written by the plugin's ThemeTests;
# .olr-pitch-...: the pitch's colour (theme.uss).
ROOT_ONLY = re.compile(r'\.olr-(?:a\d+-c\d\d|b\d-c\d\d|scale-[a-z]+|data-[a-z]+|(?:theme|accent|pitch)-[a-z]+(?:-\d\d)?)')


def _strip_comments(css):
    return re.sub(r'/\*.*?\*/', '', css, flags=re.S)


def selectors(css):
    """every selector in a sheet, skipping :root and @-rules"""
    out = []
    for sel, _ in re.findall(r'([^{}]+)\{([^}]*)\}', _strip_comments(css)):
        for s in sel.split(','):
            s = s.strip()
            if s and not s.startswith(':root') and not s.startswith('@'):
                out.append(s)
    return out


def declarations(css):
    return [d for _, body in re.findall(r'([^{}]+)\{([^}]*)\}', _strip_comments(css)) for d in body.split(';')]


def compounds(sel):
    """`.a .b > .c:hover` -> ['.a', '.b', '.c:hover']"""
    return [p for p in re.split(r'\s*>\s*|\s+', sel.strip()) if p]


def is_universal_rightmost(sel):
    last = compounds(sel)[-1]
    return last.startswith('*')


def is_type_rightmost(sel):
    last = compounds(sel)[-1]
    return bool(re.match(r'[A-Za-z]', last)) and '.' not in last and '#' not in last


def png_size(path):
    with open(path, 'rb') as f:
        head = f.read(24)
    if head[:8] == b'\x89PNG\r\n\x1a\n':
        return int.from_bytes(head[16:20], 'big'), int.from_bytes(head[20:24], 'big')
    return None


def measure_skin(skin):
    m = {'sheets': {}, 'selectors': 0, 'root_only': 0, 'universal': [], 'type': [], 'deep': [], 'hover': 0, 'transitions': [],
         'images': {}}
    for root, _, files in os.walk(skin):
        for fn in sorted(files):
            p = os.path.join(root, fn)
            rel = os.path.relpath(p, skin).replace(os.sep, '/')
            if fn.endswith('.uss'):
                css = open(p, encoding='utf-8').read()
                m['sheets'][rel] = len(_strip_comments(css).encode('utf-8'))
                for s in selectors(css):
                    if ROOT_ONLY.fullmatch(s):
                        m['root_only'] += 1
                        continue
                    m['selectors'] += 1
                    if is_universal_rightmost(s): m['universal'].append(f'{rel}: {s}')
                    elif is_type_rightmost(s): m['type'].append(f'{rel}: {s}')
                    if len(compounds(s)) > BUDGET['max_depth']: m['deep'].append(f'{rel}: {s}')
                    if ':hover' in s: m['hover'] += 1
                for d in declarations(css):
                    k, _, v = d.partition(':')
                    k, v = k.strip(), v.strip()
                    if k.startswith('transition') and k != 'transition-duration' or \
                            k == 'transition-duration' and not re.fullmatch(r'0m?s?', v):
                        m['transitions'].append(f'{rel}: {d.strip()}')
            elif fn.lower().endswith(IMAGE_EXT):
                m['images'][rel] = (os.path.getsize(p), png_size(p) if fn.lower().endswith('.png') else None)
    return m


def check_skin(skin, more=None):
    b, m, fails = {k: v + (more or {}).get(k, 0) for k, v in BUDGET.items()}, measure_skin(skin), []
    total = sum(m['sheets'].values())
    if total > b['sheet_bytes_total']: fails.append(f'style sheets total {total} bytes, budget {b["sheet_bytes_total"]}')
    for k, v in m['sheets'].items():
        if v > b['sheet_bytes_each']: fails.append(f'{k} is {v} bytes, budget {b["sheet_bytes_each"]} per sheet')
    if m['selectors'] > b['selectors_total']: fails.append(f'{m["selectors"]} selectors, budget {b["selectors_total"]}')
    if m['root_only'] > b['root_only_selectors']: fails.append(f'{m["root_only"]} root-only selectors, budget {b["root_only_selectors"]}')
    if len(m['universal']) > b['universal_rightmost']:
        fails.append('selectors ending in * (checked against every element):\n    ' + '\n    '.join(m['universal']))
    if len(m['type']) > b['type_rightmost']:
        fails.append(f'{len(m["type"])} selectors end in a bare element type, budget {b["type_rightmost"]}:\n    '
                     + '\n    '.join(m['type']))
    if m['deep']: fails.append(f'selectors deeper than {b["max_depth"]} parts:\n    ' + '\n    '.join(m['deep']))
    if m['hover'] > b['hover_selectors']: fails.append(f'{m["hover"]} :hover selectors, budget {b["hover_selectors"]}')
    if m['transitions']: fails.append('animated transitions (Outlier only sets them to 0s):\n    ' + '\n    '.join(m['transitions']))
    img_total = sum(s for s, _ in m['images'].values())
    if img_total > b['image_bytes_total']: fails.append(f'images total {img_total} bytes, budget {b["image_bytes_total"]}')
    for k, (size, dims) in m['images'].items():
        if size > b['image_bytes_each']: fails.append(f'{k} is {size} bytes, budget {b["image_bytes_each"]}')
        if dims and max(dims) > b['image_px_each']: fails.append(f'{k} is {dims[0]}x{dims[1]}, budget {b["image_px_each"]} px')
    summary = (f'{len(m["sheets"])} sheets, {total} bytes, {m["selectors"]} selectors and {m["root_only"]} root-only, {len(m["type"])} type-ending, '
               f'{len(m["universal"])} universal, {m["hover"]} :hover, {len(m["images"])} images ({img_total} bytes)')
    return summary, fails


def made(records):
    """how many of a template's elements FM makes: a BindableSwitchElement makes a side only when it is first shown, so of its
    two sides only the larger counts (the player overview's facts each have a stand-in, for players without them)"""
    by = {r['rid']: r['data'] for r in records if 'm_Children' in (r.get('data') or {})}

    def count(rid):
        kids = [count(k['rid']) for k in by[rid]['m_Children'] if k['rid'] in by]
        one_side = (by[rid].get('m_FullTypeName') or '').endswith('.BindableSwitchElement') and len(kids) == 2
        return 1 + (max(kids) if one_side else sum(kids))
    held = {k['rid'] for d in by.values() for k in d['m_Children']}
    return sum(count(r) for r in by if r not in held)


def switches(records):
    """{element id: children} of every BindableSwitchElement: FM asks for its children by number"""
    return {d['m_Id']: len(d['m_Children']) for d in ((r.get('data') or {}) for r in records)
            if 'm_Children' in d and (d.get('m_FullTypeName') or '').endswith('.BindableSwitchElement')}


def short(ours, fms):
    """the switches of FM's that a patch left with fewer children than FM asks for (0.38.0: "Out of bounds index" in every match)"""
    return [i for i, n in ours.items() if n < fms.get(i, 0)]


def template_elements(path, sides=None):
    """{template name: element count} for every VisualTreeAsset in a bundle (needs UnityPy); sides: takes {template name: its switches}"""
    import UnityPy
    out = {}
    for o in UnityPy.load(path).objects:
        if o.type.name != 'MonoBehaviour': continue
        try: tt = o.read_typetree()
        except Exception: continue
        if 'references' not in tt or 'm_Usings' not in tt: continue
        name = tt.get('m_Name') or str(o.path_id); out[name] = made(tt['references']['RefIds'])
        if sides is not None: sides[name] = switches(tt['references']['RefIds'])
    return out


def check_bundles(orig_dir, patched_dir):
    b, fails, lines = BUDGET, [], []
    for fn in sorted(os.listdir(patched_dir)):
        if not fn.endswith('.bundle'): continue
        o, p = os.path.join(orig_dir, fn), os.path.join(patched_dir, fn)
        if not os.path.exists(o): continue
        so, sp = os.path.getsize(o), os.path.getsize(p)
        pct = 100.0 * (sp - so) / so
        lines.append(f'{fn}: {so} -> {sp} bytes ({pct:+.2f}%)')
        if fn == PAGE_MAP:
            if sp - so > b['page_map_growth_bytes']: fails.append(f'{fn} grew {sp - so} bytes, budget {b["page_map_growth_bytes"]}')
        elif pct > (most := b['match_growth_pct' if '_matchvisualtree' in fn else 'bundle_growth_pct']): fails.append(f'{fn} grew {pct:.2f}%, budget {most}%')
        if 'visualtreeassets' in fn:
            fms, ours = {}, {}; a, c = template_elements(o, fms), template_elements(p, ours)
            fails += [f'{fn}: a switch in {k} has fewer children than FM asks for' for k in ours if short(ours[k], fms.get(k, {}))]
            grown = {k: c.get(k, 0) - a.get(k, 0) for k in set(a) | set(c) if c.get(k, 0) != a.get(k, 0)}
            tot = sum(grown.values()); own = sum(v for k, v in grown.items() if k not in REPLACES)
            lines.append(f'  templates changed {len(grown)}, elements {tot:+d}: '
                         + ', '.join(f'{k} {v:+d}' for k, v in sorted(grown.items(), key=lambda x: -x[1])[:8]))
            if own > b['template_growth_total']: fails.append(f'{fn}: templates gained {own} elements, budget {b["template_growth_total"]}')
            for k, v in grown.items():
                most = REPLACES.get(k, b['template_growth_elements'])
                if v > most: fails.append(f'{fn}: {k} gained {v} elements, budget {most}')
    return lines, fails


def main(argv=None):
    ap = argparse.ArgumentParser(description="Check Outlier against its performance budget.")
    ap.add_argument('--skin', default=os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), 'skin', 'outlier'))
    ap.add_argument('--bundles', nargs=2, metavar=('ORIGINALS', 'PATCHED'))
    a = ap.parse_args(argv)
    summary, fails = check_skin(a.skin)
    print('skin:', summary)
    if a.bundles:
        lines, bf = check_bundles(*a.bundles)
        for l in lines: print(l)
        fails += bf
    for f in fails: print('OVER BUDGET:', f)
    print('within budget' if not fails else f'{len(fails)} over budget')
    return 1 if fails else 0


if __name__ == '__main__':
    sys.exit(main())
