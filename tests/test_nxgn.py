"""The NXGN message as a page of ours (NxgnPage.cs, NxgnShortlist.cs): wired where every page is, and careful with what it presses."""
import os
import re

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))


def read(*p):
    with open(os.path.join(ROOT, *p), encoding='utf-8') as f:
        return f.read()


def test_wired():
    page = read('plugin', 'Outlier', 'NxgnPage.cs')
    assert 'new("Wonderkids"' in read('plugin', 'Outlier', 'Settings.cs') and 'Settings.On("Wonderkids")' in page
    for f in ('Probe.cs', 'SaveLoad.cs'):
        assert 'NxgnPage.' in read('plugin', 'Outlier', f), f
    assert '"nxgn"' in read('plugin', 'Outlier', 'CrashRule.cs')


def test_only_a_press_changes_anything():
    """FM is sent something from NxgnShortlist alone, and that begins with a click only."""
    page, lst = read('plugin', 'Outlier', 'NxgnPage.cs'), read('plugin', 'Outlier', 'NxgnShortlist.cs')
    assert 'SendEvent' not in page and 'HandleActionEvent(' not in page
    assert len(re.findall(r'\.SendEvent\(', lst)) == 1 and len(re.findall(r'\.HandleActionEvent\(', lst)) == 1
    assert len(re.findall(r'_making\.Begin\(', page)) == 1 and '_making.Begin(' in page[page.index('void Clicked('):]
    steps = read('plugin', 'Outlier', 'NxgnMaking.cs')
    look = steps[steps.index('case Step.Look:'):steps.index('case Step.Lists:')]
    assert '_fm.Make(' not in look and '_fm.Press(' not in look and '_fm.HoldLists(' not in look
    assert steps.count('_fm.Make(') == 1 and steps.count('_fm.Press(') == 1


def test_a_new_shortlist_is_for_players():
    """FM makes one for staff unless the players' shortlists are open while it is told to (27.2.1)"""
    lst, steps = read('plugin', 'Outlier', 'NxgnShortlist.cs'), read('plugin', 'Outlier', 'NxgnMaking.cs')
    assert 'Fm.Hold(' in lst and 'Fm.Live(_held, Name' in lst and 'Name = "HumanShortlists"' in lst
    assert '("isplayerrecruitment", TypedValue.Create(true))' in read('plugin', 'Outlier', 'NxgnPage.cs')
    hold = steps[steps.index('case Step.Hold:'):steps.index('case Step.Made:')]
    assert hold.index('_fm.Held()') < hold.index('_fm.Make(') and 'Let()' not in hold


def test_the_press_never_goes_to_another_shortlist_or_asks():
    lst = read('plugin', 'Outlier', 'NxgnShortlist.cs')
    press = lst[lst.index('public void Press('):]
    assert 'i.Data is not TypedValue' in press and 'with, false)' in press
