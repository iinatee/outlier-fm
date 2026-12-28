"""matchprefs.py: what can be checked without FM's files"""
import os
import re
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.join(ROOT, 'builder'))
import engine  # noqa: E402
import patches  # noqa: E402,F401
import matchprefs as mp  # noqa: E402
import preferences as pr  # noqa: E402

read = lambda *p: open(os.path.join(ROOT, *p), encoding='utf-8').read()
CODE = read('builder', 'matchprefs.py')
MINE = [p for p in engine.PATCHES if p[1].startswith('Match settings:')]


def test_the_columns_fill_the_window_and_nothing_overlaps():
    at = 0
    for x, wide in mp.PLACES.values():
        assert x == at; at += wide
    # 16:9 is 1,680 across; down, FM keeps 85 for the match's bar, 32 round the window and 47 for its header
    assert at * 82 <= 1680 - 32 and mp.HIGH * 82 <= 945 - 85 - 32 - 47
    # the four are FM's own places for its blocks; Replays has moved in with Interface
    assert set(mp.FMS) - set(mp.PLACES) == {'ReplaysBlock'} and "'ReplaysBlock', 'HighlightsPreferencesBlock'" in CODE


def test_a_template_has_one_patch():
    given = [fn.template for _, _, fn in MINE if hasattr(fn, 'template')] + [fn.template for _, name, fn in engine.PATCHES if name.startswith('Preferences:') and hasattr(fn, 'template')]
    assert len(MINE) == 6 and len(given) == len(set(given))


def test_every_group_of_preferences_with_something_for_a_match_is_there():
    for group in ('In-machPreferencesBlock', 'ReplaysBlock', 'SoundsPreferencesBlock', 'WindowModeResolutionPreferencesBlock', '3DPreferencesBlock'): assert re.search(rf"(fresh|whole)\(p, .*, '{group}'", CODE), group
    for group in ('DisplayPlayerInfoPreferencesBlock', 'MatchDayPreferencesBlock'): assert re.search(rf"taken\(p, \w+, '{group}'", CODE), group


def test_the_shade_goes_from_this_window_alone():
    sheet = re.sub(r'/\*.*?\*/', '', read('skin', 'outlier', 'styles', 'matchday.uss'), flags=re.S)
    assert re.findall(r'([^{}\n]+)\{[^}]*--midnight-alpha-65: rgba\(0, 0, 0, 0\)', sheet) == [f'.{mp.CLEAR} '] and CODE.count('CLEAR)') == 1
    assert 'midnight-alpha-65' not in ''.join(read('skin', 'outlier', 'styles', f) for f in os.listdir(os.path.join(ROOT, 'skin', 'outlier', 'styles')) if f != 'matchday.uss')


def test_the_plugin_knows_the_window_by_what_is_here():
    code, line = read('plugin', 'Outlier', 'MatchPrefs.cs'), read('plugin', 'Outlier', 'PrefHelp.cs')
    for name in (mp.CARD, 'olr-own-rate', 'GraphicsQuality', pr.NAME[2], pr.ABOUT[2], pr.SETTING): assert f'"{name}"' in code, name
    assert '"OlrMatchPrefList"' in line and CODE.count("'OlrMatchPrefList'") == 1
    # one line for the four columns, in the one with the most room
    assert '"OlrPrefHelp"' in line and len(re.findall(r'\bfoot\(p, ', CODE)) == 2      # its own definition, and Replays and Interface


def test_each_group_has_a_frame_and_the_columns_end_together():
    # The owner 26 Dec 2026, on 0.38: "the menu could use some framing"
    assert len(re.findall(r'framed\(p, ', CODE)) - 1 == 9 and len(re.findall(r'framed\(p, page, True', CODE)) == 4
    assert re.search(r'\.olr-su-card \{', read('skin', 'outlier', 'styles', 'tactics.uss')) and "['olr-su-card']" in CODE
    # no bar for scrolling: the tile is 9 cells of 82 less FM's 16
    assert mp.FULL <= mp.HIGH * 82 - 16 - 2
    # a lit row, which goes 10 and 8 past its words, stays inside the frame
    assert mp.FRAME['padding_left'] > -pr.OUT['margin_left'] and mp.FRAME['padding_right'] > -pr.OUT['margin_right']


def test_a_name_has_room_beside_a_control():
    # "Match Information Display" broke within "Information", 98 wide at the largest text size; "Enhanced Lighting" is 151
    for block in ('AdaptiveLayoutBlock', 'MiscellaneousBlock'):
        room = mp.PLACES[block][1] * 82 - 24 - 2 - mp.FRAME['padding_left'] - mp.FRAME['padding_right'] - pr.CONTROL - 16
        assert room >= 151, block
