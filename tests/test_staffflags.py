"""Staff's badges (staffflags.py): the event of "Bid", which FM reads byte by byte, the room, and that the players' badges are left alone. That it fits
FM's own templates shows in the patch run."""
import os
import sys

import pytest

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.join(ROOT, 'builder'))
import engine
import patches  # noqa: F401  (registers them)
import staffflags as S
import taken
from popup import Unexpected

with open(S.__file__, encoding='utf-8') as f: SOURCE = f.read()

HEAD = b'\xd3ef\x07\x02\x0b\0\0\0\x01\0\x01\0\x03\0\0\0\x01\x01\0/\0\0\0\x01\0\x01\x01\x01 '
TAIL = b'\x01\0\x03\0\0\0\x01\x01\0\x01\x01'


def _event(guid, args): b = HEAD + guid + TAIL + args + b'\0\0'; return b'\x01' * 5 + len(b).to_bytes(4, 'little') + b


# as FM's own files have them: the badge's card on a telephone, and a button that opens the staff offers
FM_CARD = _event(S.CARD, b'\x03\x17\0\0\0\x01\x01\x06player\t\0\0\0\x01\x01\x06person\0\x15\0\0\0\x01\x01\x05human\x08\0\0\0\x01\x01\x05human\0\x13\0\0\0\x01\x01\x04team\x07\0\0\0\x01\x01\x04team\0')
FM_STAFF = _event(S.OFFERS, b'\x01\x13\0\0\0\x01\x01\x04club\x07\0\0\0\x01\x01\x04club\0')


def test_a_value_is_written_as_fm_writes_it():
    assert S._given('club', 'club') in FM_STAFF and all(S._given(a, b) in FM_CARD for a, b in (('player', 'person'), ('human', 'human'), ('team', 'team')))


def test_bid_opens_the_staff_offers_with_the_club_and_the_person():
    b = S.offers_event(FM_CARD); given = b'\x02' + S._given('club', 'human.Club') + S._given('selectedplayer', 'person')
    assert b == _event(S.OFFERS, given) and S.CARD not in b and int.from_bytes(b[5:9], 'little') == len(b) - 9


@pytest.mark.parametrize('b', [FM_STAFF, FM_CARD[:-1], FM_CARD + b'\0'])
def test_another_event_is_left_alone(b):
    with pytest.raises((Unexpected, ValueError)): S.offers_event(b)


def test_the_page_and_the_name_are_the_plugins_too():
    with open(os.path.join(ROOT, 'plugin', 'Outlier', 'StaffBid.cs'), encoding='utf-8') as f: cs = f.read()
    assert f'"{S.OFFERS.decode()}"' in cs and f'Person = "{S.PERSON}"' in cs
    with open(os.path.join(ROOT, 'plugin', 'Outlier', 'data', 'pages.txt'), encoding='utf-8') as f: pages = f.read()
    assert f'221703168 {S.OFFERS.decode()} club' in pages and 'selectedplayer?' in next(x for x in pages.splitlines() if x.startswith('1361953024 '))


def test_three_badges_have_room_in_a_table_too(): assert S.STEP >= 32 + 3 and S.WIDE == 3 * S.STEP and S.COLUMN_W * 0.95 >= S.WIDE


def test_the_players_badges_are_not_touched():
    """no patch here opens a template or table of the players', and FM's own badges are only read"""
    assert 'PlayerTableFactory' not in SOURCE.replace(S.FACTORY, '') and S.FACTORY.startswith('NonPlayer') and all(b.startswith('report-non-player') for b in S.BANNERS)
    assert SOURCE.count("_instead(ctx, 'NonPlayerReportHeader'") == 1 and SOURCE.count('_instead(ctx, ') == 3 and SOURCE.count('_open(ctx, ') == 1 and SOURCE.count('_over(ctx, ') == 3


def test_every_patch_runs_before_the_hover_card():
    at = lambda m: [i for i, p in enumerate(engine.PATCHES) if p[2].__module__ == m]
    assert len(at('staffflags')) == 5 and max(at('staffflags')) < min(at('staffpopup'))
