"""The Player Database's 14 views (playerviews.py): what each shows on both screen shapes, and that the plugin's list of names is theirs."""
import os
import pytest
import fmtable
import playerviews as pv

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..')
WIDE, FLAT = 2008, 1350          # the table at 21:9 (the owner's 3440 x 1440) and about what it has at 16:9
BY_NAME = {v['name']: v for v in pv.VIEWS}


def shown(v, area):
    pr = pv.priorities(v)
    return list(fmtable.layout([fmtable.Column(c, w, w, float(pv.WORDS.get(c, 0)), pr[c]) for c, w, _ in v['columns']], area))


@pytest.mark.parametrize('name', BY_NAME)
def test_every_column_shows_at_21_9(name):
    v = BY_NAME[name]; ids = [c for c, _, _ in v['columns']]
    assert len(set(ids)) == len(ids)
    assert shown(v, WIDE) == ids


@pytest.mark.parametrize('name', BY_NAME)
def test_the_columns_a_view_is_for_stay_at_16_9(name):
    v = BY_NAME[name]; left = shown(v, FLAT)
    assert len(left) >= 8 and left[0] == v['columns'][0][0]
    gone = [c for c, _, _ in v['columns'] if c not in left]
    assert all(pv.priorities(v)[c] for c in gone)


@pytest.mark.parametrize('name', BY_NAME)
def test_room_that_is_left_goes_to_the_words(name):
    """a figure's column keeps its width, so that the gaps between figures are even (owner 24 Dec: "alignment tidying")"""
    v = BY_NAME[name]; pr = pv.priorities(v)
    got = fmtable.layout([fmtable.Column(c, w, w, float(pv.WORDS.get(c, 0)), pr[c]) for c, w, _ in v['columns']], WIDE)
    for c, w, _ in v['columns']:
        assert got[c] == w or c in pv.WORDS and got[c] >= w, c
    assert WIDE - 44 - sum(got.values()) < 1


def test_one_rule_for_how_a_column_stands():
    used = {c for v in pv.VIEWS for c, _, _ in v['columns']}
    assert set(pv.WORDS) | set(pv.MONEY) | set(pv.DRAWN) | {pv.TAG} | set(pv.GAP) <= used            # nothing in the lists that no view has
    assert pv.stands('age') == ('mid', False) and pv.stands('goals') == ('mid', False) and pv.stands('olr-area-vision') == ('mid', False)
    assert pv.stands('position') == ('gap', False) and pv.stands('scouted-best-role-ip') == ('left', True)
    assert pv.stands('transfer-value') == ('tag', False) and pv.stands('expected-assists-per90') == ('mid', True)


def test_no_column_that_is_empty_for_other_clubs_players():
    assert not {c for v in pv.VIEWS for c, _, _ in v['columns']} & set(pv.NOT_FOR_STRANGERS)


def test_names():
    assert len(pv.VIEWS) == 14 and len(BY_NAME) == 14
    assert len({v['fm'] for v in pv.VIEWS}) == 14          # the plugin knows a view by FM's number


def test_the_plugins_list_is_up_to_date():
    assert open(os.path.join(ROOT, pv.DATA), encoding='utf-8').read() == pv.data()      # else: python builder/playerviews.py


def test_the_plugin_knows_each_column_it_works_out():
    cs = open(os.path.join(ROOT, 'plugin', 'Outlier', 'OwnColumns.cs'), encoding='utf-8').read()
    used = {c for v in pv.VIEWS for c, _, _ in v['columns'] if c.startswith('olr-')}
    assert used == set(pv.COLUMNS)
    for c in used:
        assert c.startswith('olr-area-') or f'["{c}"]' in cs, c
    src = open(os.path.join(ROOT, 'builder', 'playerviews.py'), encoding='utf-8').read()
    for n in ('one', 'two', 'now', 'later', 'range', 'high', 'wage', 'low', 'number', 'said'):
        assert f'"olr-in-{n}"' in cs and f"'{n}'" in src
    assert '"olr-own"' in cs and pv.HOST == 'olr-own' and pv.SHOWN == 'olr-own-text'
