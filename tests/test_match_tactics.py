"""The match day screens (matchbars, matchmenus, matchinstructions, matchdata, matchtactics): what can be checked without FM's files"""
import collections
import glob
import os
import re

import pytest

import engine
import fmtable
import patches  # noqa: F401
import matchbars, matchdata, matchinstructions, matchmenus, matchtactics as mt

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..')
MODULES = (matchbars, matchmenus, matchinstructions, matchdata, mt)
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
    cs, py = read('plugin', 'Outlier', 'MatchTable.cs'), read('matchtactics.py')
    for name in ('OlrWaitLine', 'OlrWaitText'): assert f'"{name}"' in cs and f"'{name}'" in py
    assert 'Changes wait for Confirm' in py and '"Changes wait for Confirm"' in read('plugin', 'Outlier', 'MatchTableRule.cs')


def test_each_cell_is_used_and_has_one_file_of_fms():
    assert {v[4] for v in mt.COLUMNS.values()} == set(mt.CELLS)
    assert len({g for _, g in mt.CELLS.values()}) == len(mt.CELLS) == len({n for n, _ in mt.CELLS.values()})


def test_no_two_modules_write_over_the_same_file_of_fms():
    """An unused template of FM's becomes a page or cell of ours; used by two modules, one screen would show the other's"""
    by = collections.defaultdict(set)
    for f in glob.glob(os.path.join(ROOT, '*.py')):
        for name, guid in re.findall(r"'([\w-]*(?:[Pp]hone|Cell)[\w-]*)', *'([0-9a-f]{32})'", open(f, encoding='utf-8').read()): by[guid].add(os.path.basename(f))
    twice = {g: sorted(v) for g, v in by.items() if len(v) > 1 and g not in SHARED}
    assert not twice


SHARED = {'ea1fd3f918a96a048b7b079b5550bdaa'}                       # SmallPlayerRatingCell, one of FM's in use: patches.py and playerpage.py show it


def test_the_match_modules_come_after_the_ones_they_build_on():
    first = min(i for i, m in enumerate(ORDER) if m in NAMES)
    for before in ('bubbles', 'tactics', 'playerviews', 'matchday'):
        assert max(i for i, m in enumerate(ORDER) if m == before) < first, before
    assert all(m in NAMES or m == 'aspect169' or i < first for i, m in enumerate(ORDER))


@pytest.mark.parametrize('name', ['matchinstructions', 'matchdata', 'matchtactics'])
def test_pages_laid_out_for_a_wide_screen_leave_fms_at_16_9(name):
    class Ctx: aspect = '16:9'; env = None
    mine = [fn for (_, _, fn), m in zip(engine.PATCHES, ORDER) if m == name]
    assert mine and all(isinstance(fn(Ctx()), engine.Unused) for fn in mine)


def test_every_class_of_ours_has_a_rule():
    sheets = ''.join(re.sub(r'/\*.*?\*/', '', open(f, encoding='utf-8').read(), flags=re.S) for f in glob.glob(os.path.join(ROOT, 'skin', 'outlier', 'styles', '*.uss')))
    code = ''.join(read(n + '.py') for n in NAMES)
    given = set(re.findall(r"'(olr-(?:m[a-z]+|match[a-z-]*|sq[a-z-]*)(?:-[a-z]+)*)'", code)) - set(mt.COLUMNS)
    assert given and not {c for c in given if '.' + c not in sheets}


def test_the_plugins_match_page_finds_what_it_needs_of_fms():
    """MatchNow.cs looks for these by name and reads or presses FM's own; one it can't find leaves a part of the page empty"""
    cs, py = read('plugin', 'Outlier', 'MatchNow.cs'), read('matchdata.py')
    for name in ('OlrNowOr', 'OlrNow', 'OlrNowPitch', 'OlrNowDugout', 'OlrNowMomentum'): assert f'"{name}"' in cs and f"'{name}'" in py, name
    assert '$"OlrNowPass{i}"' in cs and "f'OlrNowPass{i}'" in py
    assert 'or.SetVisible(1)' in cs                                  # the second side is the page of 0.19: _now fills the first
    assert re.search(r"now, at = p\.b\.when\(.*NO,", py)
    # a name without its flag is none in the game: whatever is looked up gets both
    assert py.count('self._called(') == 2 and "p._called(_only(t.named('OlrNowOr')" in py


def test_the_plugins_tactics_page_finds_what_it_needs_of_fms():
    """MatchShape.cs lays Outlier's two lists over FM's table and presses its lists; without one of these it leaves FM's page as it is"""
    cs, py = read('plugin', 'Outlier', 'MatchShape.cs'), read('matchtactics.py')
    for name in ('OlrManNo', 'OlrMatchFoot', 'OlrWaitLine', 'OlrWaitText'): assert f'"{name}"' in cs and re.search(rf"name='{name}'|, '{name}'", py), name
    assert "_set(t, number, name='OlrManNo')" in py                  # the name comes with its flag: without it it is none in the game
    columns = {c for v in mt.VIEWS.values() for c, *_ in v}
    assert {'name', 'ip-role', 'oop-role', 'picked-role'} <= columns and all(f'"{c}"' in cs for c in ('name', 'ip-role', 'oop-role', 'picked-role'))


def test_what_is_only_read_lies_out_of_reach_of_the_mouse():
    assert matchdata.NOW_AWAY + 1200 < 0


def test_the_pitch_has_its_place_before_the_plugin_puts_it_there():
    cs = read('plugin', 'Outlier', 'MatchNowPlan.cs'); n = {k: float(v) for k, v in re.findall(r'(MidX|MapW|NowW|NowH|PassY|MinW|NeedH) = ([\d.]+)f?', cs)}
    k = matchbars.K; w = 3237 / k; left = n['MidX'] + n['MapW'] + (w - 2 * n['MidX'] - 2 * n['MapW'] - n['NowW']) / 2
    assert [matchdata.NOW_PITCH[x] for x in ('left', 'top', 'width', 'height')] == pytest.approx([left * k, (n['PassY'] + 26) * k, n['NowW'] * k, n['NowH'] * k], abs=2)
    # at 3440 x 1440 the page has its full size under the band
    assert w >= n['MinW'] and (1355 - matchbars.TOP - 195) / k >= n['NeedH']


def test_the_bars_stand_in_the_band():
    assert matchbars.BAR + 4 + matchbars.CLUBS <= matchbars.TOP      # the score is four higher than the bars
