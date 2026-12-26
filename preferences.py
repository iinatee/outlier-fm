"""FM's own Preferences, Quick and Detailed, in Outlier's boxes (Nathan, 25 Dec 2026 15:58: "Preferences in general could use the outlier
treatment throughout"; drawings screens/colour-themes/v3-quick-detailed, "Build both as drawn"). Every setting, list, switch and button is FM's
own and stays bound as it was: they are only moved into groups, one row each. The tab beside them is the plugin's (PrefPage.cs).

Since 0.36 without boxes (Nathan, 25 Dec 2026 22:25: "All preferences should be cleaner"; drawings v4-cleaner, "A: Two columns, no boxes"). A
row: what it is at the left, the control at the right, a thin line between two rows, every control as wide as the others. A group: a heading
with a line under it, and its rows. FM's words about a setting stand at the foot of the window for the one under the mouse (PrefHelp.cs);
without the plugin they are in the rows, as FM has them.
FM uses its rows and blocks in several sections (All Preferences has them all once more), so each is set out once, in its own template."""
import copy

from engine import GAMEWORLD, GLOBAL, TILE_LAYOUTS, Tree, patch
from negotiation import _kind, _move, _parent
from popup import Unexpected, _data, _instances, _only
from staffduties import Both, dress, one, put
from tactics import EVEN, inset, outset
from tacticsetup import FACE, PLAIN

GAP, ACROSS, HEAD, ROW, HELP = 18.0, 36.0, 34.0, 38.0, 34.0     # between groups, one under the other and side by side; a heading; a row, at least; the line at the foot
CONTROL, STEP = 264.0, 30.0                            # a list or a slider; as high as FM's joined buttons
TITLE = 18.0                                            # a group's heading
SWITCH_WIDE = 56.0                                      # FM pushes the knob over by half of what it stands in, so that must have a width of its own; FM keeps 4 free beside it
LIST, ITEM = 206.0, 38.0                               # the sections at the left of Detailed; one of them
LINE, UNDER, NONE = (0.890, 0.910, 0.933, 0.08), (0.890, 0.910, 0.933, 0.35), (0.0, 0.0, 0.0, 0.0)      # between rows, and under a heading, on every theme
NAME, ABOUT = ['heading-xsmall-14px', 'global-text-primary', 'olr-pref-name'], ['body-sm', 'global-text-secondary', 'olr-pref-about']
ON_OFF = 'inputs-switch-toggle-large-default-switch-true--type-default'
SWITCH = ('inputs-switch-toggle-large-default', '68f9bfa114e37474eba68863df4f2126', -735318845)     # FM's switch: its template, guid, and what is bound in it
TITLE_LIST = ('setting_line-type-title-dropdown-chevron', 'e372a51d95cba35438416ede4197e4a9')
TICK, TICK_IN, LABELLED, LABEL_IN, LABEL_WORD = 249269463, 862781842, -2026912493, (350976279, -1246693816), 1872110574    # FM's numbers in its two rows with a switch
WITH_SWITCHES = ('AccessibilityPreferencesBlock-fmc', 'MatchPreferencesBlock-fmc', 'SoundsPreferencesBlock', 'FormatsPreferencesBlock', 'DetailedPreferencesBlock', 'DisplayPlayerInfoPreferencesBlock',
                 'AccessibilityPreferencesBlock', 'AllPreferencesBlock', 'AudioVisualPreferencesBlock', 'PreferencesTabCompactBlock', 'OnlinePreferencesSettingsFrame', 'DisplayPositionAndRolePreferencesBlock',
                 'ProcessingPreferencesBlock', 'In-machPreferencesBlock', 'AnimTransitionSpeedPreferencesBlock', 'ThirdPartyPreferencesBlock')
ELSEWHERE = 'DataLanguagePreferences'
starts = iter(range(1794000000, 1796000000, 20000))


def prefs(template):
    """a patch of one of FM's templates; a different FM (Unexpected) leaves it as it is"""
    start = next(starts)

    def reg(fn):
        def run(ctx): p = Both(ctx, template, start=start); said = fn(p); p.save(); return said or 'set out'
        run.__name__, run.__doc__, run.template = fn.__name__, fn.__doc__, template
        patch(GLOBAL, 'Preferences: ' + (fn.__doc__ or template).split('.')[0])(run); return fn
    return reg


# ---------------------------------------------------------------- what the parts are made of
def only(p, parent, kind=None): return _only([r for r in p.t.children(parent) if kind is None or _kind(p.t, r) == kind], 'the one part')
def by_name(p, *names): return [one(p, n) for n in names]
def texts(p, parent): return [r for r in p.t.children(parent) if _kind(p.t, r) == 'SIText']
def top(p): return p.t.children(p.root)[0]


# what the plugin lights under the mouse (PrefHelp.cs): a row, with room at both sides of its words for that, and a bar at its left
IN, LIT, OUT = 8.0, 2.0, dict(margin_left=-10.0, margin_right=-8.0)
SETTING = 'olr-pref-row'


def line_over(**style): return dict(border_top_width=1.0, border_top_color=LINE, border_left_width=LIT, border_left_color=NONE, background_color=NONE, **style)


def row(p, rid, **style):
    dress(p, rid, [SETTING], **{**line_over(flex_direction='row', align_items='center', justify_content='space-between', min_height=ROW, flex_shrink=0, align_self='stretch', width=None), **outset(**OUT), **inset(3.0, IN), **style})
    return rid


def says(p, box, *words):
    """the left of a row: its name, and a line about it"""
    dress(p, box, [], flex_direction='column', align_items='stretch', justify_content='center', align_self='stretch', **{**outset(margin_right=16.0), **inset(0.0), **EVEN})
    for r in words or texts(p, box): word(p, r)
    return box


def stays(p, *rows):
    """words about a setting that are always in sight"""
    for r in rows: d = p.t.refs[r]['data']; d['m_Classes'] = [c for c in d.get('m_Classes') or [] if c != ABOUT[2]]


def word(p, r):
    name = 'heading-xsmall-14px' in (p.t.refs[r]['data'].get('m_Classes') or [])
    dress(p, r, NAME if name else ABOUT, font_size=14.0 if name else 12.0, white_space='normal', **outset(**({} if name else {})), **inset(0.0))


def control(p, box, width=CONTROL, **style):
    dress(p, box, [], **{**dict(width=width, flex_shrink=0, flex_grow=0, align_items='stretch', justify_content='center', align_self='center'), **outset(), **inset(0.0), **style}); return beside_list(p, box) if width == SWITCH_WIDE else box


def stack(p, rid, **style):
    """a row of which FM has more than one part, or none when a setting is not there: what is in it lays itself out"""
    p.style.put(rid, **{**line_over(flex_shrink=0, align_self='stretch', justify_content='center', min_height=ROW, width=None), **outset(**OUT), **inset(3.0, IN), **style})
    d = p.t.refs[rid]['data']; d['m_Classes'] = [*(d.get('m_Classes') or []), SETTING]; return rid


def joined(p, bar, height=STEP, least=255.0):
    """FM's joined buttons, equally wide. least: FM's own, where nothing round them has a width (a match's Preferences)"""
    t = p.t; dress(p, bar, ['row-direction-normal'], align_self='stretch', align_items='stretch', justify_content='center', flex_grow=1, flex_shrink=1, min_width=least, height=height, **outset(), **inset(0.0))
    for r in t.children(bar):
        todo = [r]; p.style.put(r, width=0.0, flex_grow=1, flex_shrink=1, flex_basis=0.0, flex_direction='row', align_items='stretch')
        while todo:
            k = todo.pop()
            if _kind(t, k) == 'SIButton': p.style.put(k, padding_left=4.0, padding_right=4.0, height=height, min_width=0.0, flex_grow=1, flex_shrink=1, flex_basis=0.0, align_self='stretch', align_items='center', justify_content='center')
            elif k != r and _kind(t, k) == 'SIStyleSetter': p.style.put(k, flex_grow=1, flex_shrink=1, flex_basis=0.0, align_items='stretch')
            todo += t.children(k)


def heading(p, box, head):
    """a box's heading, first in it. head: FM's own words for it, or ours"""
    bar = p.box(box, 'OlrPrefHead', height=HEAD, flex_shrink=0, flex_direction='row', align_items='center', border_bottom_width=2.0, border_bottom_color=UNDER, **inset(0.0)); _move(p.t, bar, box, 0)
    if isinstance(head, str): return put(p, p.words(bar, head, FACE + ['olr-su-word'], font_size=TITLE, **PLAIN), TextCase=1)
    _move(p.t, head, bar); put(p, head, TextCase=1); return dress(p, head, FACE + ['olr-su-word'], font_size=TITLE, **{**outset(), **PLAIN})


def panel(p, rid, head, **style):
    """an element of FM's as a group: its heading, and the rest of it as rows"""
    t = p.t; dress(p, rid, [], **{**dict(flex_direction='column', align_items='stretch', justify_content='flex-start', align_self='stretch', flex_shrink=0), **inset(0.0), **outset(margin_bottom=GAP), **style})
    # what binds the element's own values stays its child
    rest = [r for r in t.children(rid) if not _kind(t, r).endswith('Component') and r != head]
    heading(p, rid, head); rows = p.box(rid, 'OlrPrefRows', align_items='stretch', flex_grow=1, **outset(margin_top=-1.0), **inset(0.0))
    for r in rest: _move(t, r, rows); 
    return rows


def new_panel(p, parent, head, rows, **style):
    """rows of FM's, loose until now, in a group"""
    box = p.box(parent, 'OlrPrefBox'); inside = panel(p, box, head, **style)
    for r in rows: _move(p.t, r, inside)
    return box


def two(p, parent):
    """two columns, equally wide; every box in them has room for a line under it"""
    both = p.box(parent, 'OlrPrefColumns', flex_direction='row', align_items='flex-start', align_self='stretch', flex_shrink=0, padding_left=10.0, padding_right=8.0)      # a lit row reaches that far
    return [p.box(both, 'OlrPrefColumn', align_items='stretch', margin_right=side, **EVEN) for side in (ACROSS, 0.0)]


def fill(p, column, *parts):
    for r in parts: _move(p.t, r, column); p.style.put(r, padding_bottom=0.0, margin_bottom=0.0)


def plain(p, rid):
    """something FM put round a block: no frame, no room of its own"""
    dress(p, rid, [], **outset(), **inset(0.0)); return rid


def only_down(p):
    """no bar for scrolling sideways (Nathan 26 Dec 2026, on 0.36): a section is as wide as the window"""
    for r in [r for r in p.t.refs if _kind(p.t, r) == 'SIScrollView']: _data(p.t, r).update(horizontalScrollerVisibility=2, horizontalScrollerVisibility_UxmlAttributeFlags=1)


def capability(p, power):
    """FM's bar for what the computer can do, as wide as the lists under it: its class kept it at 100"""
    dress(p, power, [], width=CONTROL, height=8.0, flex_shrink=0, align_items='stretch', align_self='center')


def foot(p, parent, over):
    """the line at the foot of the window: which setting is under the mouse, and FM's words about it. The plugin fills it (PrefHelp.cs)"""
    p.style.put(over, margin_bottom=HELP)
    line = p.box(parent, 'OlrPrefHelp', position='absolute', left=0.0, right=0.0, bottom=0.0, height=HELP, flex_direction='row', align_items='center', border_top_width=1.0, border_top_color=LINE)
    p.style.put(p.words(line, ' ', NAME[:2], font_size=13.0, **{**PLAIN, 'margin_right': 10.0}), flex_shrink=0); p.words(line, ' ', ABOUT[:2], font_size=13.0, **PLAIN)


def replaced(p, rid, what):
    """a setting of FM's that the Outlier tab has too: out of sight while the plugin offers its own (PrefPage.Own), there without it"""
    d = p.t.refs[rid]['data']; d['m_Classes'] = [*(d.get('m_Classes') or []), 'olr-fm-' + what]


def taken(p, parent, template, name):
    """an instance another of FM's templates has, with everything it is given, here too"""
    t, s = p.t, p.tree(template); r = _only(s.named(name) or _instances(s, name), name); d = s.refs[r]['data']; use = _only([u for u in s.tt['m_Usings'] if u['alias'] == d['m_TemplateAlias']], 'its template')
    if all(u['alias'] != use['alias'] for u in t.tt['m_Usings']): t.tt['m_Usings'].append(copy.deepcopy(use)); t.tt['m_Usings'].sort(key=lambda u: u['alias'])
    p.uid += 7; new = t.clone(s, r, parent, p.uid); t.refs[parent]['data']['m_Children'].append({'rid': new})
    for o in t.refs[new]['data']['m_SerializedDataOverride']:
        q = copy.deepcopy(s.refs[o['m_SerializedData']['rid']]); q['rid'] = t.rid(); o['m_SerializedData'] = {'rid': q['rid']}; t.R.append(q); t.refs[q['rid']] = q
    return new


def alias(p, rid, template):
    """an instance of FM's as one of another template (its values are given on by remap)"""
    t = p.t; name, guid = template[:2]
    if all(u['alias'] != name for u in t.tt['m_Usings']):
        t.tt['m_Usings'].append({'alias': name, 'path': guid, 'asset': {'m_FileID': 0, 'm_PathID': 0}}); t.tt['m_Usings'].sort(key=lambda u: u['alias'])
    t.refs[rid]['data']['m_TemplateAlias'] = name; _data(t, rid)['templateId'] = name; return rid


def remap(t, old, new, among=None):
    """values an instance gives to an element in it: the ones for the element at the end of `old` go to `new` instead (None: are dropped)"""
    n = 0
    for r in list(t.refs) if among is None else among:
        d = (t.refs.get(r) or {}).get('data') or {}; keep = []
        for o in d.get('m_SerializedDataOverride') or []:
            path = o['m_ElementIdsPath']
            if tuple(path[-len(old):]) != tuple(old): keep.append(o); continue
            n += 1; q = t.refs[o['m_SerializedData']['rid']]
            if new is None: t.R.remove(q); t.refs.pop(q['rid']); continue
            o['m_ElementIdsPath'] = path[:-len(old)] + list(new); o['m_ElementId'] = q['data']['uxmlAssetId'] = new[-1]; keep.append(o)
        if 'm_SerializedDataOverride' in d: d['m_SerializedDataOverride'] = keep
    return n


# ---------------------------------------------------------------- the window
WINDOW, FMS = (16, 8), (12, 6)            # columns and rows of FM's 82: some 1,320 x 663, 778 with FM's header and buttons, of the 945 a screen always has


@patch(TILE_LAYOUTS, 'Preferences: a window as large as what is in it')
def window_size(ctx):
    """FM gives the window the size of its grid. Quick did not fit without scrolling (Nathan 25 Dec 2026, on 0.34), and in Detailed the words
    beside a list broke into four and five lines"""
    size = dict(zip('xy', WINDOW)); todo = []
    for layout, part in (('QuickPreferencesFMMenuCardGridComposition', 'QuickPreferencesBlockDescriptionFM'), ('AllPreferencesOverviewPreferencesFMMenuCardGridComposition', 'DetailedPreferencesBlockDescription')):
        o, d = ctx.objs.get(layout), ctx.objs.get(part)
        if o is None or d is None: raise Unexpected(f'no {layout}')
        tt, dt = o.read_typetree(), d.read_typetree(); g = _only(tt['m_gridComponents'], 'its part'); own = _only(dt['<Configurations>k__BackingField'], 'its template')
        if (g['m_location']['width'], g['m_location']['height']) != FMS or any(c['Size'] != dict(zip('xy', FMS)) for c in [own, *g['m_gridElementConfigs']]): raise Unexpected(f'{layout}: another size')
        for c in [own, *g['m_gridElementConfigs']]: c['Size'] = dict(size)
        g['m_location'].update(width=WINDOW[0], height=WINDOW[1]); g['m_minSize'] = dict(size); g['m_maxSize'] = {k: max(v, size[k]) for k, v in g['m_maxSize'].items()}
        todo += [(o, tt), (d, dt)]
    for o, tt in todo: o.save_typetree(tt)
    return '%d x %d' % WINDOW


# ---------------------------------------------------------------- the rows
@patch(GLOBAL, 'Preferences: one kind of switch in every row')
def switches(ctx):
    """FM has a tick box in some rows, and a switch with On or Off beside it in others. All get FM's larger switch. What a section binds goes to
    the element in the row by its number, so the rows and all their users change together, or none do"""
    done, n = [], 0
    for name, inner in (('setting_line-type-checkbox', TICK), ('setting_line-type-checkbox-no-description', None), ('setting_line-type-toggle', LABELLED)):
        p = Both(ctx, name, start=next(starts)); t = p.t; r = _only([k for k in t.refs if (t.refs[k].get('data') or {}).get('m_TemplateAlias', '').startswith('inputs-switch-')], 'the switch')
        if inner is None: continue                                                   # only on a console
        if t.refs[r]['data']['m_Id'] != inner: raise Unexpected(f'{name}: another switch')
        alias(p, r, SWITCH); dress(p, r, [], flex_shrink=0, flex_grow=0, align_self='center')
        root = top(p); left, right = t.children(root); row(p, root); says(p, left); control(p, right, SWITCH_WIDE); done.append(p)
    for name in WITH_SWITCHES:
        t = Both(ctx, name).t
        n += remap(t, (TICK, TICK_IN), (TICK, SWITCH[2])) + remap(t, (LABELLED, *LABEL_IN), (LABELLED, SWITCH[2])); remap(t, (LABELLED, LABEL_WORD), None); done.append(t)
    if n != 40 + 6 or remap(Tree(ctx.other(GAMEWORLD)[ELSEWHERE]), (TICK, TICK_IN), (TICK, SWITCH[2])) != 1: raise Unexpected(f'{n} switches')
    for x in done: x.save()
    return f'{n} switches'


OPENS = {'setting_line-type-button_open': 1, 'FormatsPreferencesBlock': 1, 'DetailedPreferencesBlock': 2, 'AllPreferencesBlock': 3, 'PreferencesTabCompactBlock': 1, 'OnlinePreferencesSettingsFrame': 2,
         'ProcessingPreferencesBlock': 1, 'ThirdPartyPreferencesBlock': 2}         # how many buttons in each have FM's picture for "opens something"
LARGE, SMALL = b'ui-concepts-open_large', b'ui-concepts-open_small'


def _arguments(v):
    if isinstance(v, dict):
        if isinstance(v.get('m_argumentBytes'), list): yield v
        for x in v.values(): yield from _arguments(x)
    elif isinstance(v, list):
        for x in v: yield from _arguments(x)


@patch(GLOBAL, 'Preferences: the small picture on Open and Reset Tutorials')
def small_pictures(ctx):
    """FM's large one fills a button of our height (Nathan 25 Dec 2026, on 0.35: "All preferences should be cleaner"); the small one is what FM has
    on Community and Support"""
    done = []
    for name, many in OPENS.items():
        t = Both(ctx, name).t; found = [a for r in t.refs.values() for a in _arguments(r.get('data')) if LARGE in bytes(a['m_argumentBytes'])]
        if len(found) != many: raise Unexpected(f'{name}: {len(found)} of these pictures')
        for a in found: a['m_argumentBytes'] = list(bytes(a['m_argumentBytes']).replace(LARGE, SMALL))
        done.append(t)
    for t in done: t.save()
    return f'{sum(OPENS.values())} buttons'


@patch(GAMEWORLD, 'Preferences: the switch in Data Language')
def data_language(ctx):
    """the one window with FM's row of a tick box that is in the other bundle: its value goes where the row's now is"""
    t = ctx.tree(ELSEWHERE); row_ = Tree(ctx.other(GLOBAL)['setting_line-type-checkbox'])
    if TICK not in [(r.get('data') or {}).get('m_Id') for r in row_.refs.values()] or remap(t, (TICK, TICK_IN), (TICK, SWITCH[2])) != 1: raise Unexpected('the switch in Data Language')
    t.save(); return 'one switch'


@prefs('setting_line-type-dropdown-chevron')
def list_row(p):
    """a row with a list"""
    t = p.t; root = top(p); row(p, root); hold = only(p, root); dress(p, hold, [], flex_direction='row', align_items='center', justify_content='space-between', **EVEN)
    left, right = t.children(hold); says(p, left); control(p, right)


@prefs('setting_line-type-title-dropdown-chevron')
def title_row(p):
    """a row with a list, no line about it"""
    root = top(p); left, right = p.t.children(root); row(p, root); says(p, left); control(p, right)


@patch(GLOBAL, 'Preferences: every list starts at the same place')
def list_items(ctx):
    """the chosen value is drawn with the list's own item, and FM's items begin 4, 8 or 16 in: "High" stood further in than "English"."""
    done = []
    for name in ('GraphicsQuality', 'FrameRate', 'MeshDetail', 'ShadowQuality', 'TextureQuality', 'MSAAQuality', 'CrowdQuality', 'RadiantGI', 'ResolutionValuePair'):
        p = Both(ctx, name + 'DropdownRow', start=next(starts)); p.style.put(top(p), padding_left=0.0); hold = only(p, top(p)); p.style.put(hold, padding_left=4.0); words = p.t.children(hold)[0]; p.style.put(words, padding_left=0.0, margin_left=0.0)
        if name == 'ResolutionValuePair': best, text = p.t.children(words); p.style.put(best, margin_left=0.0, margin_right=0.0); p.style.put(only(p, best), margin_right=2.0); p.style.put(text, margin_left=0.0)
        done.append(p)
    for p in done: p.save()
    return f'{len(done)} lists'


PAGE_IN = 14.0                                          # a page's name in FM's menus: how far in, over the margins chrome.uss gives the row (a list's own field takes it back)


@prefs('MainTabDropdownItem')
def page_name(p):
    """a page's name in FM's menus and in Landing Page"""
    p.style.put(one(p, 'EntryKindSwitch'), flex_grow=1, height=26.0, justify_content='center', padding_top=0.0, padding_right=31.0, padding_bottom=0.0, padding_left=PAGE_IN)


def slider(p):
    root = top(p); left, right = p.t.children(root); row(p, root); says(p, left); control(p, right); bar, value = p.t.children(right)
    p.style.put(right, flex_direction='row', align_items='center'); p.style.put(bar, **EVEN); word(p, value); p.style.put(value, width=64.0, flex_shrink=0, text_align='middle-right', align_self='center', margin_top=0.0)


@prefs('setting_line-type-slider_title')
def slider_row(p):
    """a row with a slider"""
    slider(p)


@prefs('setting_line-type-slider_with_text')
def slider_text_row(p):
    """a row with a slider and a line about it"""
    slider(p)


def button_line(p, root):
    left, right = p.t.children(root); row(p, root); says(p, left); seen = [r for r in p.t.children(left) if _kind(p.t, r) == 'SIVisible']
    for r in seen: [word(p, k) for k in texts(p, r)]
    control(p, right, None, align_items='flex-end'); p.style.put(right, width=None)


@prefs('setting_line-type-button_open')
def button_row(p):
    """a row with a button"""
    button_line(p, top(p))


for block in ('PreferencesCheckboxBlock', 'PreferencesDropdownBlock', 'PreferencesButtonBlock'):
    def loose(p, block=block):
        plain(p, top(p)); plain(p, one(p, 'setting_block'))
        for r in p.t.children(one(p, 'setting_block')): dress(p, r, [])
    loose.__doc__ = f'{block}, a row of a box instead of a box each'
    prefs(block)(loose)


@prefs('AdaptiveLayoutPreferences')
def information(p):
    """Information Display"""
    t = p.t; box = one(p, 'Container'); dress(p, box, [], flex_direction='row', align_items='center', **outset(), **inset(0.0)); head, buttons = t.children(box); says(p, head)
    for r in (one(p, 'title'), one(p, 'Description')): word(p, r)
    bar(p, buttons, one(p, 'Mode-Buttons')); words_alone(p)


def words_alone(p):
    """FM's pictures of the sizes left no room for the words beside them (Nathan 26 Dec 2026, on 0.36: "La...", "M...", "S...")"""
    for n in ('LargerIcon', 'LargeIcon', 'MediumIcon', 'SmallIcon', 'SmallerIcon'):
        for r in p.t.named(n): p.style.put(r, width=0.0, min_width=0.0, margin_right=0.0, overflow='hidden')


def bar(p, holder, buttons): control(p, holder, flex_direction='row', align_items='stretch'); joined(p, buttons, STEP, 0.0)


@prefs('GridBreakpointPreference')
def breakpoint_(p):
    """Information Display at a fixed size"""
    t = p.t; box = one(p, 'Container'); dress(p, box, [], flex_direction='row', align_items='center', **outset(), **inset(0.0)); head, buttons = t.children(box); says(p, head)
    for r in (one(p, 'title'), one(p, 'Description')): word(p, r)
    bar(p, buttons, one(p, 'Mode-Buttons')); words_alone(p)


@prefs('TextScalingPreferences')
def text_size(p):
    """Text Scaling"""
    box = top(p); dress(p, box, [], flex_direction='row', align_items='center', **outset(), **inset(0.0)); head, buttons = p.t.children(box); says(p, head); bar(p, buttons, one(p, 'Mode-Buttons'))


def beside(p):
    """a name at the left, two joined buttons at the right"""
    t = p.t; left, right = t.children(p.root); says(p, left); p.style.put(left, margin_right=16.0)
    control(p, right, flex_direction='row', align_items='stretch'); joined(p, only(p, right, 'VisualElement'), STEP, 0.0)


@prefs('DisplayModePreferencesBlock')
def window(p):
    """Mode"""
    beside(p)


@prefs('LowResolutionModePreferencesBlock')
def density(p):
    """Pixel Density"""
    beside(p)


# ---------------------------------------------------------------- the boxes FM uses in several sections
@prefs('UIScalingPreferencesBlock')
def scaling(p):
    """Scaling, rows of the group it is in"""
    rows = one(p, 'setting_block'); plain(p, one(p, 'Container')); plain(p, rows); p.empty(rows, [one(p, 'blocktitle')])
    for r in p.t.children(rows):
        if _kind(p.t, r) == 'SIVisible': p.empty(r, _instances_in(p, r, 'layout-divider-solid-horizontal'))
        stack(p, r)


def _instances_in(p, parent, name): return [r for r in p.t.children(parent) if p.t.refs[r]['data'].get('m_TemplateAlias') == name]


@prefs('WindowModeResolutionPreferencesBlock')
def screen(p):
    """Screen Resolution and Mode, rows of the group they are in"""
    t = p.t; root = top(p); plain(p, root); plain(p, only(p, root)); rows = plain(p, one(p, 'setting_block')); size, mode, sharp = t.children(rows)
    line = one(p, 'Dropdown'); left, right = t.children(line); row(p, line); says(p, left); control(p, right)
    for r in (mode, sharp): row(p, r); dress(p, only(p, r), [], flex_direction='row', align_items='center', **EVEN)


@prefs('AnimTransitionSpeedPreferencesBlock')
def animation(p):
    """Animation Transition, a row of the group it is in"""
    rows = one(p, 'setting_block'); plain(p, top(p)); plain(p, rows); p.empty(rows, [one(p, 'blocktitle')]); ticks(p, rows)


def bare(p, r):
    """a row's place, without room of its own. FM's class for a row with no line about it stays: it hides that line"""
    dress(p, r, [c for c in p.t.refs[r]['data'].get('m_Classes') or [] if c == 'setting_line_no_description'], **inset(0.0), **outset())


def ticks(p, rows):
    for r in p.t.children(rows): bare(p, r)


@prefs('AttributeColoursPreferencesBlock')
def colours(p):
    """Custom Colours for attributes"""
    t = p.t; root = top(p); plain(p, root); plain(p, only(p, root)); block = one(p, 'setting_block'); rows = panel(p, block, 'Attribute colours')
    pick, shown = t.children(only(p, rows)); left, right = t.children(pick); row(p, pick); says(p, left); control(p, right); dress(p, only(p, right), [], align_self='stretch')
    row(p, shown); left, right = t.children(shown); dress(p, left, [], flex_shrink=1, flex_grow=1); word(p, one(p, 'PreviewText')); p.style.put(one(p, 'PreviewText'), margin_bottom=4.0)
    dress(p, one(p, 'PreviewContainer'), [], flex_direction='row', flex_shrink=0); dress(p, right, [], flex_shrink=0, margin_left=12.0)


@prefs('3DPreferencesBlock')
def three_d(p):
    """3D"""
    t = p.t; plain(p, top(p)); block = one(p, 'setting_block'); names = only(p, block); device, *_ = t.children(names); left, right = t.children(device); head = only(p, left)
    panel(p, block, head); p.empty(device, [left]); row(p, device); dress(p, right, [], width=None, flex_direction='row', align_items='center', align_self='center', **EVEN)
    inner = only(p, right); dress(p, inner, [], flex_direction='row', align_items='center', justify_content='space-between', **EVEN); words, power = t.children(inner)
    dress(p, words, NAME, font_size=14.0, white_space='normal', **outset(margin_right=16.0), **inset(0.0), **EVEN); dress(p, power, [], width=CONTROL, flex_shrink=0, align_items='stretch', justify_content='center'); capability(p, only(p, power))
    replaced(p, one(p, 'FPS'), 'rate')






@prefs('SoundsPreferencesBlock')
def sounds(p):
    """the switches for sound"""
    t = p.t; block = one(p, 'setting_block'); ticks(p, block)
    for r in t.children(block):
        for k in t.children(r): plain(p, k)
    line = one(p, 'setting_line-type-toggle'); left, right = t.children(line); row(p, line); says(p, left); control(p, right, SWITCH_WIDE); p.style.put(right, height=None)
    own = only(p, right); alias(p, own, SWITCH); n = remap(t, LABEL_IN, (SWITCH[2],), [own]); remap(t, (LABEL_WORD,), None, [own])
    if n != 1: raise Unexpected('the switch for ambience')


@prefs('DisplayPlayerInfoPreferencesBlock')
def players(p):
    """how players are shown"""
    plain(p, top(p))


def beside_list(p, rid): p.style.put(rid, margin_right=-4.0); return rid          # a switch ends where the lists above it do


def tick(p, rid):
    """FM's tick box, not in a row's template: the same switch"""
    dress(p, rid, [ON_OFF, 'align-items-stretch', 'justify-content-start'], align_self='center', flex_shrink=0)


@prefs('AutoSavePreferencesBlock')
def auto_save(p):
    """Auto save"""
    t = p.t; rows = panel(p, one(p, 'MainContainer'), 'Auto save', flex_grow=0, flex_basis=None); first, lists, last = t.children(rows)
    for r in (first, last):
        left, right, rest = t.children(r); p.empty(r, [rest]); row(p, r); says(p, left); control(p, right, SWITCH_WIDE)
    for r in [k for k in t.refs if _kind(t, k) == 'SICheckBox']: tick(p, r)
    # FM had the two names in one half and their lists in the other, so they did not stand level
    names, fields = t.children(lists); told, given = t.children(only(p, names)), t.children(only(p, fields))
    for words, field in zip(told, given): line = p.box(rows, 'OlrPrefRow'); _move(t, words, line); _move(t, field, line); row(p, line); says(p, words); control(p, field)
    p.empty(rows, [lists]); _move(t, last, rows)


@prefs('SaveLocationPreferencesBlock')
def location(p):
    """Location"""
    t = p.t; block = one(p, 'MainContainer'); left = _only([r for r in t.children(block) if texts(p, r)], 'its words'); name, said = texts(p, left)
    rows = panel(p, block, name, max_height=None, width=None, flex_grow=0, flex_basis=None); word(p, said); stays(p, said); dress(p, left, [], margin_top=11.0, margin_bottom=8.0, flex_shrink=0, flex_grow=0, flex_basis=None)
    dress(p, one(p, 'RightFrame'), [], align_self='stretch', align_items='stretch', padding_bottom=8.0, flex_shrink=0, flex_grow=0, width=None)


@prefs('In-machPreferencesBlock')
def in_match(p):
    """In-match"""
    plain(p, top(p)); ticks(p, panel(p, one(p, 'setting_block'), one(p, 'titletext')))


@prefs('MatchAdaptivePreferencesBlock')
def match_scaling(p):
    """Scaling in a match"""
    rows = panel(p, one(p, 'setting_block'), one(p, 'text')); stack(p, only(p, rows))


@prefs('HighlightsBlock')
def highlights(p):
    """Highlights"""
    t = p.t; block = one(p, 'VisualElement'); rows = panel(p, block, one(p, 'HeaderText'), flex_grow=0); inner = only(p, rows); dress(p, inner, [], align_items='stretch')
    choice, live, past = t.children(inner); p.style.put(one(p, 'HighlightModes'), margin_top=8.0, margin_bottom=8.0)
    smart = _only([r for r in t.children(choice) if _kind(t, r) == 'SIVisible'], 'Dynamic Mode'); frame, said = t.children(smart); line = only(p, frame); name, right = t.children(line); off, switch = t.children(right)
    dress(p, frame, []); row(p, line); left = p.box(line, 'OlrPrefSays'); _move(t, left, line, 0); _move(t, name, left); _move(t, said, left); says(p, left); beside_list(p, dress(p, right, [], flex_shrink=0, width=SWITCH_WIDE)); p.empty(right, [off])
    for part in (live, past):
        when, *speeds = t.children(only(p, part)); dress(p, only(p, part), [], align_items='stretch'); p.style.put(when, margin_top=8.0, margin_bottom=4.0); word(p, only(p, when))
        for s in speeds:
            words, slide = t.children(s); name, value = t.children(words); row(p, s); _move(t, name, s, 0); _move(t, value, s); p.empty(s, [words])
            dress(p, name, NAME, font_size=14.0, white_space='normal', **outset(margin_right=16.0), **inset(0.0), **{**EVEN, 'flex_grow': 2}); p.style.put(slide, width=None, flex_grow=1, flex_shrink=1, flex_basis=0.0, min_width=80.0, align_self='center')
            dress(p, value, ['body-md-strong', 'global-text-primary'], width=44.0, flex_shrink=0, text_align='middle-right', **outset(), **inset(0.0))


@prefs('ReplaysBlock')
def replays(p):
    """Replays"""
    t = p.t; block = _parent(t, _parent(t, one(p, 'replays-title'))); rows = panel(p, block, one(p, 'replays-title'), flex_grow=0); first, rest = t.children(rows)
    dress(p, first, [], align_items='stretch'); line = only(p, one(p, 'NotSpectating')); name, right = t.children(line); row(p, line); left = p.box(line, 'OlrPrefSays'); _move(t, left, line, 0); _move(t, name, left)
    beside_list(p, dress(p, right, [], flex_shrink=0, width=SWITCH_WIDE)); p.empty(right, [one(p, 'show-replays-on-off-text')]); says(p, left)
    dress(p, rest, [], align_items='stretch', flex_grow=0); shown, modes, theirs = t.children(rest); row(p, shown, flex_direction='column', align_items='stretch', justify_content='center')
    for r in texts(p, shown): dress(p, r, ABOUT[:2], font_size=12.0, **outset(), **inset(0.0))
    line = only(p, theirs); name, switch = t.children(line); row(p, line); dress(p, name, NAME, font_size=14.0, **outset(), **inset(0.0)); alias(p, switch, SWITCH); p.style.put(switch, width=SWITCH_WIDE, margin_right=-4.0, flex_shrink=0)
    if remap(t, LABEL_IN, (SWITCH[2],), [switch]) != 1: raise Unexpected('the switch for their replays')
    remap(t, (LABEL_WORD,), None, [switch])


@prefs('HighlightsPreferencesBlock')
def films(p):
    """Highlights alone; Replays, behind a second tab in FM, stand beside it (replays_of)"""
    t = p.t; p.ctx.olr_films = Tree(p.ctx.objs['HighlightsPreferencesBlock']); block = one(p, 'setting_block'); plain(p, block); old = t.children(block); live = one(p, 'LiveVariables')
    _move(t, live, block); dress(p, live, [], flex_shrink=0); dress(p, only(p, live), [], flex_shrink=0); p.empty(block, old)


def replays_of(p, page):
    p.src['films'] = p.ctx.olr_films; r = taken(p, page, 'films', 'ReplaysBlock'); return dress(p, r, [], flex_shrink=0)


@prefs('ColorBlindModePreferencesBlock')
def colour_blind(p):
    """Colour-blind mode"""
    t = p.t; rows = panel(p, one(p, 'MainContainer'), 'Colour-blind mode', flex_grow=0, flex_basis=None); mode, more = t.children(rows); dress(p, mode, []); dress(p, more, [])
    p.empty(more, _instances_in(p, more, 'layout-divider-solid-horizontal')); _, *shown = t.children(more)
    for r in shown: p.style.put(r, margin_top=8.0, margin_bottom=8.0, flex_shrink=0)


# ---------------------------------------------------------------- the settings during a match (the cog)
# Its window has Highlights, Replays and the choices of sizes from above. Camera, Miscellaneous and Interface were still FM's boxes, and the rows of
# sizes had no room in the last (Nathan 26 Dec 2026, on 0.37: "Mid match menus are still broken")
@prefs('WindowModePreferences')
def match_window(p):
    """Mode, in a match"""
    box = top(p); dress(p, box, [], flex_direction='row', align_items='center', **outset(), **inset(0.0)); name, buttons = p.t.children(box); word(p, name); p.style.put(name, margin_right=16.0, **EVEN)
    bar(p, buttons, one(p, 'Mode-Buttons'))


@prefs('AdaptiveLayoutBlock')
def match_interface(p):
    """Interface, in a match"""
    t = p.t; block = one(p, 'interface-frame'); plain(p, one(p, 'block-frame')); p.style.put(one(p, 'block-frame'), align_items='stretch'); rows = panel(p, block, one(p, 'text')); hold = one(p, 'Container')
    window_, letters, sizes = t.children(hold); left, right = two(p, rows); p.style.put(_parent(t, left), padding_left=0.0, padding_right=0.0)
    for column, r in ((left, window_), (left, letters), (right, sizes)): _move(t, r, column); dress(p, r, []); stack(p, r, flex_grow=0, width=None)
    p.empty(rows, [hold])


def slides(p, frame):
    """a name with its value, and the slider under them: one row"""
    t = p.t; words, slide = t.children(frame); name, value = t.children(words); row(p, frame); _move(t, name, frame, 0); _move(t, value, frame); p.empty(frame, [words])
    dress(p, name, NAME, font_size=14.0, white_space='normal', **outset(margin_right=16.0), **inset(0.0), **EVEN); dress(p, slide, [], flex_grow=1, flex_shrink=1, flex_basis=0.0, min_width=80.0, align_self='center')
    dress(p, value, ['body-md-strong', 'global-text-primary'], width=44.0, flex_shrink=0, text_align='middle-right', **outset(), **inset(0.0))


def labelled(p, line, switch):
    """FM's small switch with On or Off beside it: the larger one, as in every row"""
    alias(p, switch, SWITCH); dress(p, switch, [], width=SWITCH_WIDE, flex_shrink=0)
    if remap(p.t, LABEL_IN, (SWITCH[2],), [switch]) != 1: raise Unexpected('a switch in a match')
    remap(p.t, (LABEL_WORD,), None, [switch])


@prefs('CameraBlock')
def match_camera(p):
    """Camera, in a match"""
    t = p.t; scroll = _only([r for r in t.refs if _kind(t, r) == 'SIScrollView'], 'its scroll'); plain(p, _parent(t, scroll)); p.style.put(_parent(t, scroll), align_items='stretch'); only_down(p)
    block = only(p, scroll); rows = panel(p, block, texts(p, block)[0], margin_bottom=0.0, padding_right=12.0); _, on = t.children(rows); modes, more = t.children(on)
    p.style.put(modes, margin_top=8.0, margin_bottom=8.0); dress(p, more, [], align_items='stretch'); high, near, turned = t.children(more); slides(p, only(p, high)); slides(p, only(p, near))
    line = only(p, only(p, turned)); name, switch = t.children(line); row(p, line); dress(p, name, NAME, font_size=14.0, white_space='normal', **outset(margin_right=16.0), **inset(0.0), **EVEN); labelled(p, line, switch); beside_list(p, switch)


@prefs('MiscellaneousBlock')
def match_rest(p):
    """Miscellaneous, in a match"""
    t = p.t; block = only(p, one(p, 'miscellaneous')); title = one(p, 'graphics-quality-frame'); head, = [r for r in t.children(block) if r != title]
    rows = panel(p, block, texts(p, head)[0], flex_grow=1); p.empty(rows, [head]); dress(p, title, [], align_items='stretch'); seen, sounds_ = t.children(title); p.empty(seen, _instances_in(p, seen, 'layout-divider-solid-horizontal'))
    frame = only(p, seen); plain(p, frame); line = only(p, frame); name, field = t.children(line); row(p, line); word(p, name); p.style.put(name, margin_right=16.0, **EVEN); p.style.put(field, width=150.0, flex_shrink=0)
    dress(p, sounds_, [], align_items='stretch', flex_grow=0)
    for r in t.children(sounds_):
        dress(p, r, [], align_items='stretch', margin_bottom=0.0); line, said = t.children(r); left, right = t.children(line); row(p, line); _move(t, said, left); says(p, left); p.style.put(left, **EVEN)
        control(p, right, SWITCH_WIDE, height=None); labelled(p, line, _only([k for k in t.children(right) if t.refs[k]['data'].get('m_TemplateAlias') == 'inputs-switch-toggle-label'], 'its switch'))


# ---------------------------------------------------------------- Quick
@prefs('QuickPreferencesBlockFM')
def quick(p):
    """Quick"""
    t = p.t; page = _parent(t, one(p, 'DisplaySection')); left, scroll = t.children(page); dress(p, page, [], flex_direction='row', align_items='stretch', padding_left=10.0, **EVEN)
    size = one(p, 'Screenresolution'); stacks = [r for r in t.children(one(p, 'VisualElement')) if _kind(t, r) == 'SIVisible']; mode, info, letters = stacks
    side = p.box(page, 'OlrPrefSide', align_items='stretch', margin_right=ACROSS - 10.0, **EVEN); _move(t, side, page, 0)
    # Display
    box = new_panel(p, side, one(p, 'Display'), [size, *stacks]); row(p, size); name, field = t.children(size); words = p.box(size, 'OlrPrefSays'); _move(t, words, size, 0); _move(t, name, words); says(p, words); control(p, field, CONTROL)
    for r in stacks: stack(p, r, flex_grow=0, width=None)
    inner = only(p, mode); dress(p, inner, [], flex_direction='row', align_items='center', **outset(), **inset(0.0)); word(p, one(p, 'mode')); p.style.put(one(p, 'mode'), margin_right=16.0, **EVEN); bar(p, one(p, 'buttons'), one(p, 'Mode-Buttons'))
    for r in (one(p, 'Button1-Name'), one(p, 'Button2-Name')): p.style.put(r, text_align='middle-center')
    # Graphics
    lines = [p.box(side, 'OlrPrefRow'), one(p, 'data_display-graphs-progress_bar-bar-1')]; lines[1] = _parent(t, lines[1]); name, field = one(p, 'GraphicsQuality'), one(p, 'QualityDropdown')
    for r in (name, field): _move(t, r, lines[0])
    row(p, lines[0]); word(p, name); control(p, field); power = t.children(lines[1]); row(p, lines[1]); dress(p, power[0], NAME, font_size=14.0, white_space='normal', **outset(margin_right=16.0), **inset(0.0), **EVEN); capability(p, power[1])
    new_panel(p, side, 'Graphics', lines); p.empty(page, [left])
    # the right side: FM's scroll stays, for a window with less room
    dress(p, scroll, [], width=None, **EVEN); dress(p, one(p, 'Right-side'), [], overflow='visible', flex_grow=1, padding_left=10.0, padding_right=8.0)
    formats, saving, audio = by_name(p, 'Formats', 'Saving-and-loading', 'Audio')
    for r in (formats, saving): p.empty(r, _instances_in(p, r, 'layout-divider-solid-horizontal'))
    inner = only(p, formats); head, *lists = t.children(inner); plain(p, inner); p.style.put(inner, width=None); panel(p, inner, head); plain(p, formats); p.style.put(formats, flex_shrink=0)
    for r in lists:
        alias(p, r, TITLE_LIST); dress(p, r, [])
        for old, new in (((-696353782,), 'Dropdown'), ((-76735401,), 'title'), ((1709468465, 2080152093), 2080152093), ((1709468465, 1629394136), 1629394136)):
            to = title_path(p, new)
            if remap(t, old, to, [r]) != 1: raise Unexpected('what a list is given')
    rows = t.children(panel(p, saving, one(p, 'saving-and-loading-title'))); use, every, kind = rows; row(p, use); says(p, t.children(use)[0]); own = only(p, one(p, 'UseAutoSavesSetting')); alias(p, own, SWITCH)
    dress(p, one(p, 'UseAutoSavesSetting'), [], flex_shrink=0, width=SWITCH_WIDE, margin_right=-4.0)
    if remap(t, (TICK_IN,), (SWITCH[2],), [own]) != 1: raise Unexpected('the switch for auto saves')
    for r in (every, only(p, kind)):
        row(p, r); words, field = t.children(r); says(p, words); control(p, field, max_height=None); menu = only(p, only(p, field)); dress(p, menu, ['buttons-dropdown-base-regular'])
    panel(p, audio, one(p, 'audiotitle'), margin_bottom=0.0)
    for r in _instances(t, 'SoundsPreferencesBlock'): dress(p, r, [])
    # Formats in the shorter column
    _move(t, formats, side); p.style.put(inner, margin_bottom=0.0); only_down(p)
    foot(p, _parent(t, page), page)


def title_path(p, what):
    """where an element is in FM's row with a list and no line about it, by its name there, or by its number in the list"""
    s = p.tree(TITLE_LIST[0]); number = lambda r: s.refs[r]['data']['m_Id']
    if isinstance(what, str): return (number(_only(s.named(what), what)),)
    return (number(_only(_instances(s, 'dropdown-base-regular-trailing-icon-label'), 'the list')), what)


# ---------------------------------------------------------------- Detailed
@prefs('DetailedPreferencesTabButton')
def section(p):
    """a section in the list: its name, without the ring of a choice"""
    t = p.t; button = top(p); inner = only(p, button); name = one(p, 'navigation-tab-title-text'); p.empty(inner, [r for r in t.children(inner) if r != name])
    dress(p, inner, ['sitext-hover-cursor'], flex_direction='row', align_items='center', align_self='stretch', height=ITEM, min_width=200.0, flex_grow=1, flex_shrink=0); dress(p, name, ['body-md', 'olr-pref-word'], font_size=14.5, **{**PLAIN, 'margin_left': 16.0})
    p.style.put(button, border_left_width=3.0, border_right_width=0.0, border_top_width=0.0, border_bottom_width=0.0, justify_content='flex-start')
    p.t.refs[button]['data']['m_Classes'] = ['fmc-preferences-radio-buttons', 'olr-pref-item']


@prefs('DetailedPreferencesBlock')
def detailed(p):
    """Detailed"""
    t = p.t; area = one(p, 'GridSafeArea'); p.style.put(area, **{'border_%s_width' % e: 0.0 for e in ('top', 'right', 'bottom', 'left')}, background_color=(0.0, 0.0, 0.0, 0.0), **inset(0.0))
    group = one(p, 'FMTabGroup'); listed, line, pages = t.children(group); p.empty(group, [line])
    dress(p, listed, ['vertical-radio-group'], width=LIST, flex_shrink=0, align_items='stretch', align_self='stretch', border_right_width=1.0, border_right_color=LINE, **inset(0.0), **outset(margin_right=ACROSS)); p.style.put(pages, **EVEN)
    room = [r for r in t.children(pages) if _data(t, r).get('name') == 'Audio'][0]; scroll = only(p, room); own = only(p, scroll); left, _ = two(p, scroll); new_panel(p, left, 'Sounds', [own]); dress(p, own, [])
    only_down(p)
    foot(p, area, _parent(t, group))


@prefs('AudioVisualPreferencesBlock')
def display(p):
    """Detailed, Display"""
    t = p.t; page = only(p, top(p)); plain(p, page); size, window_, solid, moves, marks, numbers, ids, editor, links, who, where = t.children(page); left, right = two(p, page)
    replaced(p, marks, 'colours')
    new_panel(p, left, 'Screen', [window_, size, moves]); online = taken(p, page, 'AllPreferencesBlock', 'OnlineGamePreferencesBlock')
    new_panel(p, left, 'Interface', [numbers, ids, editor, links, online]); fill(p, right, solid, marks); new_panel(p, right, 'Players', [who]); p.empty(page, [where])      # its other setting, in English, is in Formats


@prefs('FormatsPreferencesBlock')
def formats(p):
    """Detailed, Formats"""
    t = p.t; page = top(p); plain(p, page); general, dates, spoken, numerics, money, order, where = t.children(page); left, right = two(p, page)
    for r in (general, dates, numerics, money): panel(p, r, texts(p, r)[0])
    fill(p, left, general); fill(p, right, dates, numerics, money); new_panel(p, right, 'Data language', [spoken, order, where])
    for r in (general, dates, numerics, money): p.style.put(r, margin_bottom=GAP)
    plain(p, only(p, spoken)); plain(p, one(p, 'setting_block'))


@prefs('SavingLoadingPreferencesBlock')
def saving(p):
    """Detailed, Saving & Loading"""
    page = top(p); plain(p, page); auto, where = p.t.children(page); left, right = two(p, page); fill(p, left, auto); fill(p, right, where)


@prefs('ProcessingTabPreferencesBlock')
def processing_page(p):
    """Detailed, Processing"""
    plain(p, top(p))


@prefs('ProcessingPreferencesBlock')
def processing(p):
    """Continue Options and the rest of Processing"""
    t = p.t; page = one(p, 'ProcessingPreferencesBlock'); plain(p, page); flow, button, timeout, must, lessons, landing = t.children(page); left, right = two(p, page)
    p.empty(flow, _instances_in(p, flow, 'layout-divider-solid-horizontal')); rows = panel(p, flow, texts(p, flow)[0]); ours = t.children(rows); ticks(p, rows); fill(p, left, flow); p.style.put(flow, margin_bottom=GAP)
    news = [r for r in ours if _data(t, r).get('name') in NEWS]
    if len(ours) != 17 or len(news) != len(NEWS): raise Unexpected('the options for Continue')
    new_panel(p, right, 'News and messages', news)
    more = [button, timeout, must, lessons]; new_panel(p, left, 'Continue and tutorials', more)
    for r in (button, must, only(p, timeout)): dress(p, r, [], **outset(), **inset(0.0)); [dress(p, k, [], **inset(0.0)) for k in t.children(r)]
    tutorials = one(p, 'ResetTutorialsPreferencesBlock'); inner = only(p, tutorials); plain(p, inner); inner = only(p, inner); plain(p, inner); button_line(p, only(p, only(p, inner)))
    head, said, lists = t.children(landing); rows = panel(p, landing, head); word(p, said); fill(p, right, landing); p.style.put(landing, margin_bottom=GAP)


NEWS = ('stop_for_news', 'stop_for_news_for_you', 'stop_for_around_the_world', 'stop_for_manager_vacancies_unemployed', 'stop_for_manager_vacancies_employed', 'stop_for_messages', 'stop_for_important_messages')


def landing_row(p):
    """a main section and the page it opens on"""
    dress(p, _only(_instances(p.t, TITLE_LIST[0]), 'its row'), [])


for block, when in (('GlobalNavigationPreferencesBlock', 'in a career'), ('PreGameGlobalNavigationPreferencesBlock', 'before one')):
    def both(p): landing_row(p)
    both.__doc__ = f'a main section and the page it opens on, {when}'
    prefs(block)(both)


@prefs('MatchDayPreferencesBlock')
def match(p):
    """Detailed, Match"""
    t = p.t; page = top(p); plain(p, page); films, during, size, solid, dates, speed, room = t.children(page); left, right = two(p, page); fill(p, left, films, size); fill(p, right, replays_of(p, page), during); p.empty(page, [solid])          # 3D is in Display
    p.style.put(only(p, size), padding_bottom=0.0); new_panel(p, right, 'Match processing', [dates, speed, room]); p.style.put(speed, padding_bottom=0.0)


@prefs('AccessibilityPreferencesBlock')
def access(p):
    """Detailed, Accessibility"""
    t = p.t; page = one(p, 'AccessibilityPreferencesBlock'); plain(p, page); first, blind, menus = t.children(page); left, right = two(p, page)
    ticks(p, panel(p, first, one(p, 'titletext'))); dress(p, blind, []); panel(p, menus, texts(p, menus)[0]); fill(p, left, first, menus); fill(p, right, blind)
    for r in (first, menus): p.style.put(r, margin_bottom=GAP)
    block = one(p, 'Block'); plain(p, block); line = one(p, 'Dropdown'); words, field = t.children(line); row(p, line); says(p, words); control(p, field)


@prefs('ShortcutsPreferencesBlock')
def shortcuts(p):
    """Detailed, Shortcuts"""
    outer = top(p); p.style.put(outer, **{'border_%s_width' % e: 0.0 for e in ('top', 'right', 'bottom', 'left')}, **outset(), **inset(0.0))
    dress(p, one(p, 'main_block'), [])


@prefs('ThirdPartyPreferencesBlock')
def third_party(p):
    """Third Party"""
    t = p.t; plain(p, top(p)); rows = panel(p, one(p, 'setting_block'), one(p, 'blocktitle')); ads, mails, *rest = t.children(rows)
    for r in (ads, mails):
        plain(p, r); line = only(p, r); words, field = t.children(line); row(p, line); says(p, words); control(p, field, None); p.style.put(field, width=None, height=None); stays(p, *texts(p, words))
        # Yes or No stays beside these two, as FM's words above ask for one
        for k in texts(p, only(p, only(p, field))): dress(p, k, NAME[:2], font_size=14.0, **outset(margin_right=10.0), **inset(0.0))
    for r in [k for k in t.refs if _kind(t, k) == 'SICheckBox']: tick(p, r); p.style.put(_parent(t, r), width=SWITCH_WIDE, margin_right=-4.0, flex_shrink=0)
    for r in rest: p.style.put(r, padding_bottom=0.0)
    for r in rest:
        for k in t.children(r): p.style.put(k, padding_bottom=0.0, margin_bottom=0.0)


def chapter(p, page, name, first=False):
    """a section of All Preferences: its name over what is in it, as in the section itself"""
    line = p.box(page, 'OlrPrefChapter', flex_direction='row', align_items='center', align_self='stretch', flex_shrink=0, height=40.0, padding_left=12.0, margin_top=0.0 if first else 12.0, margin_bottom=12.0, border_left_width=4.0)
    p.t.refs[line]['data']['m_Classes'] = ['olr-pref-item', 'buttongroup__button--active']          # as the chosen section in the list, in the theme's colour
    p.words(line, name, ['heading-xsmall-14px', 'olr-pref-word'], font_size=19.0, **PLAIN)


@prefs('AllPreferencesBlock')
def everything(p):
    """Detailed, All Preferences"""
    # Back since 0.37, "but cleaner" (Nathan, 26 Dec 2026): the sections one under the other, by their names and in their order, each set out as on its own page
    t = p.t; page = top(p); parts = {(_data(t, r).get('name') or t.refs[r]['data'].get('m_TemplateAlias')): r for r in t.children(page)}
    def take(*names): return [parts.pop(n + 'PreferencesBlock') for n in names]
    language, data = take('GameLanguage', 'DataLanguage')
    # two of them had a box of their own
    plain(p, language); plain(p, only(p, language)); inner = only(p, data); plain(p, inner); plain(p, only(p, inner)); [bare(p, r) for r in (only(p, only(p, language)), only(p, only(p, inner)))]
    chapter(p, page, 'Display', True); left, right = two(p, page)
    new_panel(p, left, 'Screen', take('WindowModeResolution')); new_panel(p, left, 'Interface', take('ShowScreenIDs', 'GameEditorMenuBar', 'Hyperlinks', 'OnlineGame', 'Shortcuts'))
    new_panel(p, left, 'Players', take('DisplayPlayerInfo')); fill(p, right, *take('3D'))
    chapter(p, page, 'Audio'); left, right = two(p, page); sound, = take('Sounds'); new_panel(p, left, 'Sounds', [sound]); dress(p, sound, [], margin_bottom=0.0)
    chapter(p, page, 'Formats'); left, right = two(p, page)
    new_panel(p, left, 'General', [language, *take('Currency', 'Wages', 'Temperature', 'Height', 'ShortDistance', 'LongDistance')])
    new_panel(p, right, 'Numbers and dates', take('Format', 'Separator', 'Positive', 'Negative', 'DecimalSymbol', 'DigitGroupingSymbol')); new_panel(p, left, 'Data language', [data, *take('SortAttributes', 'DisplayPositionAndRole')])
    chapter(p, page, 'Saving & Loading'); left, right = two(p, page); fill(p, left, *take('AutoSave')); fill(p, right, *take('SaveLocation'))
    chapter(p, page, 'Gameplay'); fill(p, page, *take('Processing'))
    chapter(p, page, 'Match'); left, right = two(p, page); fill(p, left, *take('Highlights')); fill(p, right, replays_of(p, page), *take('In-mach')); new_panel(p, right, 'Match processing', take('MatchSchedulingOptions', 'MatchStorageSpace'))
    chapter(p, page, 'Accessibility'); left, right = two(p, page); blind, = take('ColorBlindMode'); dress(p, blind, []); fill(p, left, blind)
    chapter(p, page, 'Third Party'); fill(p, page, *take('ThirdParty'))
    if parts: raise Unexpected(f'All Preferences also has {list(parts)}')
