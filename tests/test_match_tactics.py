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
