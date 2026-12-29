"""preferences.py: what can be checked without FM's files"""
import os
import re
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.join(ROOT, 'builder'))
import engine  # noqa: E402
import patches  # noqa: E402,F401
import preferences as pr  # noqa: E402

read = lambda *p: open(os.path.join(ROOT, *p), encoding='utf-8').read()
CODE = read('builder', 'preferences.py')
ONLY_PLUGIN = {'olr-pref-name', 'olr-pref-row'}       # read by PrefHelp.cs, no rule of their own
MINE = [p for p in engine.PATCHES if p[1].startswith('Preferences:')]


def test_every_part_is_in_fms_shared_bundle_and_has_a_name_of_its_own():
    # Data Language is FM's only window outside it with one of the changed rows, and the window's size stands with FM's layouts
    assert len(MINE) == 50 and [name for b, name, _ in MINE if b != engine.GLOBAL] == ['Preferences: a window as large as what is in it', 'Preferences: the switch in Data Language']
    assert len({name for _, name, _ in MINE}) == len(MINE)


def test_each_template_is_set_out_once():
    # a second patch of the same template would start its new elements at other numbers, but box it twice
    given = [fn.template for _, _, fn in MINE if hasattr(fn, 'template')]
    assert len(given) == len(set(given)) == len(MINE) - 5


def test_every_class_has_a_rule_and_every_rule_is_used():
    rules = re.sub(r'/\*.*?\*/', '', read('skin', 'outlier', 'styles', 'tactics.uss'), flags=re.S)
    assert set(re.findall(r"'(olr-pref-[a-z-]*)'", CODE)) == set(re.findall(r'\.(olr-pref-[a-z-]*)', rules)) | ONLY_PLUGIN == {'olr-pref-item', 'olr-pref-word', 'olr-pref-about'} | ONLY_PLUGIN


def test_the_line_at_the_foot_is_the_plugins_and_without_it_fms_words_stay():
    sheet, code = read('skin', 'outlier', 'styles', 'tactics.uss'), read('plugin', 'Outlier', 'PrefHelp.cs')
    assert '.olr-own-help .olr-pref-about' in sheet and '.olr-pref-about' not in sheet.replace('.olr-own-help .olr-pref-about', '')
    for name in ('olr-own-help', pr.NAME[2], pr.ABOUT[2], 'OlrPrefHelp', pr.SETTING): assert f'"{name}"' in code
    assert "p.box(parent, 'OlrPrefHelp'" in CODE and len(re.findall(r'\bfoot\(p, ', CODE)) == 3      # Quick and Detailed


def test_a_setting_outlier_replaces_is_hidden_only_by_the_plugin():
    # without it, or with its tab off, FM's own is the only one there is
    sheet, page = read('skin', 'outlier', 'styles', 'tactics.uss'), read('plugin', 'Outlier', 'PrefPage.cs')
    for what in re.findall(r"replaced\(p, .*, '(\w+)'\)", CODE):
        assert f'.olr-own-{what} .olr-fm-{what}' in sheet and f'"olr-own-{what}"' in page
    assert len(re.findall(r"replaced\(p, .*, '", CODE)) == 2


def test_the_tab_is_saved_with_fms_confirm_button():
    # The owner 26 Dec 2026, on 0.39.1: "Preferences shouldn't save unless confirm is clicked." Every way from the tab to outlier.cfg waits for it
    page, kept, stay = (read('plugin', 'Outlier', n) for n in ('PrefPage.cs', 'Settings.cs', 'PageStay.cs'))
    for store in ('ThemeUi.Store = () => ', 'PrefPage.Store = () => ', 'ScaleUi.Store = r => ', 'v.Writes = on => '): assert store + 'PrefHold.Write(' in kept
    assert 'ConfirmButton = "ConfirmButton"' in page and stay.count('PrefPage.Goes(') == 2
    # each scale's colours, the player's own and the limits: kept, read and put back
    for name in ('training, own', 'limits', 'training limits', 'percentiles, own', 'attributes, own'): assert page.count(f'"{name}"') == 3, name


def test_the_tab_is_in_the_window_of_the_start_menu_too():
    # The owner 29 Dec 2026 19:12: "You can't select the outlier preferences tab from the game start screen." FM opens another window there, by another name
    page, plan = (read('plugin', 'Outlier', n) for n in ('PrefPage.cs', 'PrefPlan.cs'))
    assert '!PrefPlan.IsWindow(panel?.name)' in page and '"PreferencesFMMenuCard" or "PreferencesFullscreenMenuCard"' in plan


def test_the_3d_settings_say_when_they_can_be_changed():
    # and only once: the window during a match shows the same group
    assert pr.CUSTOM.endswith('Custom.') and 'Custom' not in read('plugin', 'Outlier', 'MatchPrefs.cs').split('internal static class')[1]


def test_the_sections_at_the_left_light_up_too():
    code = read('plugin', 'Outlier', 'PrefHelp.cs')
    for name in ('olr-pref-item', 'OlrPrefChapter', 'buttongroup__button--active'): assert f'"{name}"' in code and name in CODE


def test_a_button_gets_fms_small_picture_and_nothing_else_moves():
    # the name stands in the binding with its length before it, so only one as long fits
    assert len(pr.LARGE) == len(pr.SMALL) and pr.LARGE != pr.SMALL
    assert [a['m_argumentBytes'] for a in pr._arguments({'a': [{'m_argumentBytes': [1]}, {'b': {'m_argumentBytes': [2], 'c': {'m_argumentBytes': [3]}}}]})] == [[1], [2], [3]]


def test_a_chosen_page_is_not_pulled_out_of_its_list():
    # the rule for FM's menus pulls the item over the tick beside it; in a list's own field there is none (owner 25 Dec 2026: "Some items are cut off")
    sheet = re.sub(r'/\*.*?\*/', '', read('skin', 'outlier', 'styles', 'chrome.uss'), flags=re.S); item = '.navigation-_navigation-dropdown-menu_item_base-default'
    at = {sel.strip(): body for sel, body in re.findall(r'([^{}]+)\{([^}]*)\}', sheet) if item in sel}
    menu, = [k for k, b in at.items() if 'margin: -3px -28px 0 -24px' in b]; field, = [k for k in at if k.startswith('.si-dropdown__selection-field')]
    assert f'margin: 0 0 0 -{pr.PAGE_IN:.0f}px' in at[field] and field.count('.') > menu.count('.')


def test_no_colour_is_fixed():
    # a box, a heading and the open section follow the chosen theme: the only colours written here are see-through
    assert not re.findall(r'#[0-9A-Fa-f]{6}', CODE)
    assert pr.LINE[3] < 0.1 < pr.UNDER[3] < 0.4 and pr.NONE[3] == 0 and set(re.findall(r'_color\s*=\s*(\w+)', CODE)) == {'LINE', 'UNDER', 'NONE'}


def test_the_window_fits_every_screen_and_quick_fits_the_window():
    # FM's cells are 82, less one gap; its header and buttons take some 115, and a screen always has 945
    high = pr.WINDOW[1] * 83 - 12
    assert high + 128 <= 945 and pr.WINDOW[0] * 83 <= 1680 * 0.85
    room = high - pr.HELP
    # three groups at the right, 9 rows of one line, at FM's larger text too
    for text in (1, 1.2): assert 3 * (pr.HEAD * text + 1) + 2 * pr.GAP + 9 * max(pr.ROW, 14 * 1.533 * text + 7) <= room
    # without the plugin 7 of them have FM's line under the name, one of those two (sizes: 14 and 12, FM's lines are 1.533 as high)
    name, about, over = 14 * 1.533, 12 * 1.533, 2 * 3 + 1
    assert 3 * (pr.HEAD + 1) + 2 * pr.GAP + 3 * max(pr.ROW, name + over) + 6 * (name + about + over) + 2 * about <= room


def test_the_outlier_tab_has_the_same_measures():
    plan = read('plugin', 'Outlier', 'PrefPlan.cs')
    assert f'Gap = {pr.GAP:.0f}, Across = {pr.ACROSS:.0f}, Head = {pr.HEAD:.0f}, Row = {pr.ROW:.0f}, Help = {pr.HELP:.0f}, Wide_ = {pr.CONTROL:.0f}, Step = {pr.STEP:.0f}, ListW = {pr.LIST:.0f}, Item = {pr.ITEM:.0f};' in plan


class Layout:
    def __init__(self, tt): self.tt = tt; self.saved = None
    def read_typetree(self): return self.tt
    def save_typetree(self, tt): self.saved = tt


def layouts(size=(12, 6)):
    at = lambda: dict(zip('xy', size))
    objs = {}
    for g, d in (('QuickPreferencesFMMenuCardGridComposition', 'QuickPreferencesBlockDescriptionFM'), ('AllPreferencesOverviewPreferencesFMMenuCardGridComposition', 'DetailedPreferencesBlockDescription')):
        objs[g] = Layout({'m_gridComponents': [{'m_location': {'x': 0, 'y': 0, 'width': size[0], 'height': size[1]}, 'm_gridElementConfigs': [{'Size': at()}], 'm_minSize': at(), 'm_maxSize': at()}]})
        objs[d] = Layout({'<Configurations>k__BackingField': [{'Size': at()}]})
    return type('Ctx', (), {'objs': objs})()


def test_the_window_gets_its_size_and_another_one_of_fms_stops_the_build():
    ctx = layouts(); pr.window_size(ctx)
    for o in ctx.objs.values():
        assert o.saved is o.tt and "'x': 12" not in str(o.tt) and "'width': 12" not in str(o.tt)
    ctx = layouts((10, 6))
    try: pr.window_size(ctx)
    except pr.Unexpected: assert all(o.saved is None for o in ctx.objs.values())
    else: raise AssertionError('another size was taken')


class Tree:
    """as much of a template as remap needs"""
    def __init__(self, *paths):
        self.refs = {n + 10: {'rid': n + 10, 'data': {'uxmlAssetId': p[-1]}} for n, p in enumerate(paths)}
        self.R = list(self.refs.values())
        self.refs[1] = {'rid': 1, 'data': {'m_SerializedDataOverride': [{'m_ElementId': p[-1], 'm_ElementIdsPath': list(p), 'm_SerializedData': {'rid': n + 10}} for n, p in enumerate(paths)]}}

    def given(self): return self.refs[1]['data']['m_SerializedDataOverride']


def test_a_value_moves_to_the_element_that_took_its_place():
    t = Tree((5, 7, 8), (5, 9), (7, 9))
    assert pr.remap(t, (7, 8), (7, 3)) == 1
    assert [o['m_ElementIdsPath'] for o in t.given()] == [[5, 7, 3], [5, 9], [7, 9]]
    assert t.given()[0]['m_ElementId'] == t.refs[10]['data']['uxmlAssetId'] == 3


def test_a_value_for_a_word_that_went_is_dropped():
    t = Tree((5, 9), (5, 8))
    assert pr.remap(t, (5, 9), None) == 1
    assert [o['m_ElementIdsPath'] for o in t.given()] == [[5, 8]] and 10 not in t.refs and len(t.R) == 1


def test_every_outlier_variable_a_sheet_asks_for_exists():
    folder = os.path.join(ROOT, 'skin', 'outlier', 'styles')
    css = re.sub(r'/\*.*?\*/', '', ''.join(read(folder, f) for f in sorted(os.listdir(folder)) if f.endswith('.uss')), flags=re.S)
    assert set(re.findall(r'var\((--olr-[\w-]+)', css)) <= set(re.findall(r'(--olr-[\w-]+)\s*:', css))


# The owner 26 Dec 2026, on 0.36.0: FM writes no words into what isn't displayed, so the explanations at the foot stayed empty
def test_fms_explanations_are_out_of_sight_but_displayed():
    rule = re.search(r'\.olr-own-help \.olr-pref-about \{([^}]*)\}', read('skin', 'outlier', 'styles', 'tactics.uss')).group(1)
    assert 'opacity: 0' in rule and 'position: absolute' in rule and 'display' not in rule


# "All preferences should come back, but cleaner": in the sections' own order, and every setting of FM's in it (an unknown one: Unexpected)
def test_all_preferences_has_every_section():
    part = CODE[CODE.index("@prefs('AllPreferencesBlock')"):]
    assert re.findall(r"chapter\(p, page, '([^']*)'", part) == ['Display', 'Audio', 'Formats', 'Saving & Loading', 'Gameplay', 'Match', 'Accessibility', 'Third Party']
    assert 'AllPreferencesTabButton' not in CODE
