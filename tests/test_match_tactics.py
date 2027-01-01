"""The match day screens (matchbars, matchmenus, matchinstructions, matchdata, matchtactics): what can be checked without FM's files"""
import collections
import glob
import os
import re

import pytest

import engine
import fmtable
import patches  # noqa: F401
import matchbars, matchdata, matchinstructions, matchmenus, matchset, matchtactics as mt

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..')
MODULES = (matchbars, matchmenus, matchinstructions, matchdata, mt, matchset)
NAMES = [m.__name__ for m in MODULES]
ORDER = [getattr(fn, '__wrapped__', fn).__module__ for _, _, fn in engine.PATCHES]


def read(*path): return open(os.path.join(ROOT, *path), encoding='utf-8').read()


def shown(view, area):
    return list(fmtable.layout([fmtable.Column(c, w, w, g if g else -1.0, drop) for c, w, g, drop in mt.VIEWS[view]], area))


@pytest.mark.parametrize('view', mt.VIEWS)
def test_every_column_shows_beside_the_pitch_at_21_9(view):
    ids = [c for c, *_ in mt.VIEWS[view]]
    assert len(set(ids)) == len(ids)
    assert shown(view, 2590) == ids                                 # the table on a 3440 x 1440 screen, the pitch beside it


@pytest.mark.parametrize('view', mt.VIEWS)
def test_what_the_view_is_for_is_the_last_to_go(view):
    left = shown(view, 1750)                                        # two pitches beside it (Both)
    for c in ('name', 'olr-md-fitness', 'olr-md-rating', 'olr-md-goals'): assert c in left
    assert left[0] == mt.VIEWS[view][0][0]


def test_the_plugin_has_a_heading_for_every_column():
    cs = read('plugin', 'Outlier', 'MatchTableRule.cs')
    assert dict(re.findall(r'\["(olr-md-[a-z]+)"\] = "([^"]+)"', cs)) == mt.HEADS
    assert '"olr-md-says"' in cs and 'olr-md-says' in mt.COLUMNS


def test_what_the_plugin_looks_for_is_there():
    cs, py = read('plugin', 'Outlier', 'MatchTable.cs'), read('builder', 'matchtactics.py')
    for name in ('OlrWaitLine', 'OlrWaitText'): assert f'"{name}"' in cs and f"'{name}'" in py
    assert "'Changes waiting'" in py and 'Waits = "Changes waiting"' in read('plugin', 'Outlier', 'MatchTableRule.cs')
    assert "b.words(waits[0], 'No changes waiting'" in py            # the bar's left end says so while there are none


def test_each_cell_is_used_and_has_one_file_of_fms():
    assert {v[4] for v in mt.COLUMNS.values()} == set(mt.CELLS)
    assert len({g for _, g in mt.CELLS.values()}) == len(mt.CELLS) == len({n for n, _ in mt.CELLS.values()})


def test_no_two_modules_write_over_the_same_file_of_fms():
    """An unused template of FM's becomes a page or cell of ours; used by two modules, one screen would show the other's"""
    by = collections.defaultdict(set)
    for f in glob.glob(os.path.join(ROOT, 'builder', '*.py')):
        for name, guid in re.findall(r"'([\w-]*(?:[Pp]hone|Cell)[\w-]*)', *'([0-9a-f]{32})'", open(f, encoding='utf-8').read()): by[guid].add(os.path.basename(f))
    twice = {g: sorted(v) for g, v in by.items() if len(v) > 1 and g not in SHARED}
    assert not twice


SHARED = {'ea1fd3f918a96a048b7b079b5550bdaa'}                       # SmallPlayerRatingCell, one of FM's in use: patches.py and playerpage.py show it


def test_the_match_modules_come_after_the_ones_they_build_on():
    first = min(i for i, m in enumerate(ORDER) if m in NAMES)
    for before in ('bubbles', 'tactics', 'playerviews', 'matchday'):
        assert max(i for i, m in enumerate(ORDER) if m == before) < first, before
    assert all(m in NAMES or m in ('ingameeditor', 'cuts169', 'aspect169') or i < first for i, m in enumerate(ORDER))


def test_the_card_of_every_instruction_leaves_fms_at_16_9_but_not_the_buttons_the_plugins_lists_are_filled_with():
    """matchset.py's lists are there at both shapes. Filled with FM's own templates for telephones they close the game (no root for bindings)"""
    class Ctx:
        aspect = '16:9'; env = None; objs = {}
    def left(fn):
        try: return isinstance(fn(Ctx()), engine.Unused)
        except Exception: return False                                        # it looks for FM's files: it is at work
    mine = {name: left(fn) for (_, name, fn), m in zip(engine.PATCHES, ORDER) if m == 'matchinstructions'}
    assert mine == {**{f'Instructions in a match: one of {n} choices next to each other': False for n in (2, 3, 4, 5)},
                    'Instructions in a match: every choice of both sides on one card': True}


@pytest.mark.parametrize('name', ['matchdata', 'matchtactics', 'matchset'])
def test_what_the_plugins_match_pages_read_is_there_at_16_9_too(name):
    class Ctx:
        aspect = '16:9'; env = None; objs = {}
        def tree(self, _): return None
        def other(self, _): return {}
    mine = [fn for (_, _, fn), m in zip(engine.PATCHES, ORDER) if m == name]
    assert mine
    for fn in mine:
        try: assert not isinstance(fn(Ctx()), engine.Unused)
        except Exception: pass        # it looks for FM's files: it is at work


def test_every_class_of_ours_has_a_rule():
    sheets = ''.join(re.sub(r'/\*.*?\*/', '', open(f, encoding='utf-8').read(), flags=re.S) for f in glob.glob(os.path.join(ROOT, 'skin', 'outlier', 'styles', '*.uss')))
    code = ''.join(read('builder', n + '.py') for n in NAMES)
    given = set(re.findall(r"'(olr-(?:m[a-z]+|match[a-z-]*|sq[a-z-]*)(?:-[a-z]+)*)'", code)) - set(mt.COLUMNS)
    assert given and not {c for c in given if '.' + c not in sheets}


def test_the_plugins_match_page_finds_what_it_needs_of_fms():
    """MatchNow.cs looks for these by name and reads or presses FM's own; one it can't find leaves a part of the page empty"""
    cs, py = read('plugin', 'Outlier', 'MatchNow.cs'), read('builder', 'matchdata.py')
    for name in ('OlrNowOr', 'OlrNow', 'OlrNowPitch', 'OlrNowDugout', 'OlrNowMomentum', 'OlrBreak', 'OlrNowXg'): assert f'"{name}"' in cs and f"'{name}'" in py, name
    assert '$"OlrNowPass{i}"' in cs and "f'OlrNowPass{i}'" in py
    assert 'or.SetVisible(1)' in cs                                  # the second side is the page of 0.19: _now fills the first
    assert re.search(r"now, at = p\.b\.when\(.*NO,", py)
    # what a full match is read from, turned by the plugin
    part = read('builder', 'matchset.py'); assert '"OlrFullOr"' in cs and "p._called(r, 'OlrFullOr')" in part and '_read(p, there)' in part and '"OlrNowRead"' in cs and "'OlrNowRead'" in py
    # a name without its flag is none in the game: whatever is looked up gets both
    assert py.count('self._called(') == 2 and "p._called(_only(t.named('OlrNowOr')" in py


def test_the_plugins_tactics_page_finds_what_it_needs_of_fms():
    """MatchShape.cs lays Outlier's two lists over FM's table and presses its lists; without one of these it leaves FM's page as it is"""
    cs, py = read('plugin', 'Outlier', 'MatchShape.cs'), read('builder', 'matchtactics.py')
    for name in ('OlrManNo', 'OlrMatchFoot', 'OlrWaitLine', 'OlrWaitText'): assert f'"{name}"' in cs and re.search(rf"name='{name}'|, '{name}'", py), name
    assert "_set(t, switch, name='OlrWaits')" in py and 'Q("OlrWaits"' in read('plugin', 'Outlier', 'MatchTool.cs')
    assert "_set(t, number, name='OlrManNo')" in py                  # the name comes with its flag: without it it is none in the game
    columns = {c for v in mt.VIEWS.values() for c, *_ in v}
    assert {'name', 'ip-role', 'oop-role', 'picked-role'} <= columns and all(f'"{c}"' in cs for c in ('name', 'ip-role', 'oop-role', 'picked-role'))


def test_what_is_only_read_lies_out_of_reach_of_the_mouse():
    assert matchdata.NOW_AWAY + 1200 < 0


def test_the_pitch_has_its_place_before_the_plugin_puts_it_there():
    """MatchStage.Hole at the size the page is drawn for"""
    cs = read('plugin', 'Outlier', 'MatchStage.cs'); n = {k: float(v) for k, v in re.findall(r'(Side|Gap|Top|Foot|BandH|PitchW|FullW|FullH|LeastW|LeastH) = ([\d.]+)', cs)}
    assert '(PitchW - pw) / 2' in cs and 'pw = Math.Min(R(ph * 418 / 271), PitchW - 2 * 196)' in cs and 'ph = R(room - 2 * 8)' in cs
    head = float(re.search(r'float HeadH = ([\d.]+)', read('plugin', 'Outlier', 'ClubScene.cs')).group(1)); y = n['Top'] + n['BandH'] + n['Gap'] + 1 + head; room = n['FullH'] - n['Foot'] - 1 - y
    wide = min(round((room - 16) * 418 / 271), n['PitchW'] - 392); high = round(wide * 271 / 418)
    assert [matchdata.NOW_PITCH[x] for x in ('left', 'top', 'width', 'height')] == pytest.approx([n['Side'] + (n['PitchW'] - wide) / 2, y + (room - high) / 2, wide, high], abs=1)
    # at 3440 x 1440 the page has its room under the band and over the squad bar
    assert 2257 >= n['LeastW'] and 945 - matchbars.TOP - matchbars.SQUAD['21:9']['high'] >= n['LeastH']


def test_the_bars_stand_in_the_band():
    assert matchbars.BAR + 3 + matchbars.CLUBS <= matchbars.TOP      # the score is three higher than the bars


def test_the_ways_a_man_runs_are_placed_from_the_edges_of_his_marker():
    """FM puts the two arrows 4 from the left and right of what they are in. 0.21 put each in an element with no size of its own, and
    they came out over and behind the player's face (owner, 24 Dec: "Bug with the direction indicators on squad tactics")"""
    assert mt.WHOLE == dict(position='absolute', left=0.0, right=0.0, top=0.0, bottom=0.0)
    assert re.search(r"for way in \('IPRoleRemapper', 'OOPRoleRemapper'\): instead\(.*\*\*WHOLE\)", read('builder', 'matchtactics.py'))
    # 16 wide each: clear of the face, and of the pencil that stands 4 out of it on the right
    import pitch, tactics
    beside = (pitch.WIDE - pitch.FACE) / 2
    assert 4 + 16 < beside and 4 + 16 < beside - 4


def test_the_tactics_button_over_a_talk_has_room_round_its_icon_and_its_word(monkeypatch):
    # 0.46.1, 27 Dec 2026: the icon touched the word and the word the edge of the button
    class Tree:
        refs = {1: 'SIButton', 2: 'VisualElement', 3: 'SIText'}; saved = False
        def named(self, name): return [1] if name == 'tactic' else []
        def children(self, rid): return [2, 3] if rid == 1 else []
        def save(self): self.saved = True
    class Ink(dict):
        saved = False
        def put(self, rid, **style): self.setdefault(rid, {}).update(style)
        def save(self): self.saved = True
    t, ink = Tree(), Ink()
    monkeypatch.setattr(matchbars, '_open', lambda ctx, name: {'TeamTalkHeaderPanel': t}[name]); monkeypatch.setattr(matchbars, 'Inline', lambda ctx, tree: ink); monkeypatch.setattr(matchbars, '_kind', lambda tree, rid: tree.refs[rid])
    fn = next(f for _, label, f in engine.PATCHES if getattr(f, '__name__', '') == 'tactics_button'); assert fn(None) and t.saved and ink.saved
    assert ink[1]['padding_left'] == ink[1]['padding_right'] >= 8 and ink[2]['margin_right'] >= 4 and 3 not in ink
    # another button than the one it was written for is left to FM
    Tree.children = lambda self, rid: [2]; t.saved = False
    with pytest.raises(matchbars.Unexpected): fn(None)
    assert not t.saved
