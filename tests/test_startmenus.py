"""The start menu's list (startmenus.py). That a patch fits FM's own templates shows in the patch run: anything it was not
written for is a SKIP and stays FM's."""
import os, sys

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
import patches  # noqa: F401  (loads every patch module in its own order)
import startmenus as S

ONLINE = ['MarketingBanner', 'MainMenuOnline', 'MainMenuLoadGame', 'MainMenuStartNewCareerNationalTeam', 'MainMenuStartNewCareer',
          'MainMenuStartNewCareerShuffleDraft']
OFFLINE = ['MainMenuStore', 'MainMenuManagerProfiles', 'MainMenuStartNewCareer', 'MainMenuLoadGame']


def test_the_list_has_every_tile_once_and_no_empty_row():
    for tiles in (ONLINE, OFFLINE, ONLINE + ['LoadMostRecentSave'], OFFLINE + ['LoadMostRecentSave']):
        plan = S.menu_plan(tiles)
        assert sorted(p[0] for p in plan) == sorted(tiles)
        y = 0
        for _, x, top, w, h in plan: assert (x, top, w) == (0, y, S.MENU_COLUMNS); y += h


def test_the_last_career_comes_first_and_new_game_after_it():
    assert [p[0] for p in S.menu_plan(ONLINE + ['LoadMostRecentSave'])][:3] == ['LoadMostRecentSave', 'MainMenuStartNewCareer', 'MainMenuLoadGame']


def test_a_menu_with_a_tile_we_do_not_know_stays_fms():
    assert S.menu_plan(ONLINE + ['SomethingNew']) is None
