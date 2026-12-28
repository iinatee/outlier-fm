"""The boxes of Pkd, IP Role and OOP Role (tacticcells.py): one place in the column, one size, room for the longest text. Runs without FM's files."""
import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), 'builder'))
import tacticcells as C  # noqa: E402

LINE = 1.3                              # FM's outline, each side
ROLE_WIDE, POSITION_WIDE = 37.2, 46.0   # "BWM" and "WB (R)" in the game, measured on the owner's picture of 25 Dec 2026
NEW, SAVED = 72, 70                     # our views, and the role columns of a view saved before


def test_the_longest_texts_fit():
    for column in (NEW, SAVED):
        assert column - C.LEFT - C.RIGHT - C.ARROW - LINE - C.INSET >= ROLE_WIDE, column
    for column in (NEW, 64): assert column - C.LEFT - C.RIGHT - 2 * LINE - C.INSET >= POSITION_WIDE, column


def test_the_outline_closes_where_two_parts_meet():
    left, right = C.corners(right=False), C.corners(left=False)
    assert sorted(left) == sorted(right) and all((left[k] == 0) != (right[k] == 0) for k in left)
    assert set(C.corners().values()) == {C.ROUND}
