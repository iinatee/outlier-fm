"""taken.py: a cell or page of ours is never written over a template of FM's that another of FM's files asks for (0.18 to 0.47.2: Fixtures without competitions)."""
import glob
import os
import re
import sys

BUILDER = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), 'builder')
sys.path.insert(0, BUILDER)
import matchdata
import matchtactics
import playerviews
import taken

# FM's own templates we only point at, as they are
POINTED_AT = {'PersonPicture', 'PlayerNameButton', 'TeamIcon16px', 'TeamIcon20px', 'TacticalPlannerTeamInstructionsBlock', 'TacticalPlannerTeamInstructionsPitchBlock'}


def _pairs():
    out = set()
    for f in glob.glob(os.path.join(BUILDER, '*.py')):
        with open(f, encoding='utf-8') as h: out |= set(re.findall(r"\('([A-Za-z][\w. -]+)',\s*'([0-9a-f]{32})'\)", h.read()))
    return out


def test_the_list_knows_the_cell_that_was_lost(): assert '383b161ed8976c24e99fdd6a0aa8217e' in taken.outside() and '14ad232d26ae41ba8a9e2728cf3952f3' in taken.outside()


def test_only_numbers_in_the_list(): assert all(re.fullmatch('[0-9a-f]{32}', g) for g in taken.outside())


def test_no_cell_of_a_table_is_one_fm_asks_for():
    away = taken.outside(); mine = [*matchtactics.CELLS.values(), *playerviews.CELLS.values(), matchdata.BREAK, matchtactics.TWIN]
    assert [n for n, g in mine if g in away] == [] and len({g for _, g in mine}) == len(mine)


def test_every_template_named_in_the_builder_is_free_or_known():
    away = taken.outside(); assert sorted(n for n, g in _pairs() if g in away and n not in taken.KNOWN and n not in POINTED_AT) == []
