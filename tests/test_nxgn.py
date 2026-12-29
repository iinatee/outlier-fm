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
    look = lst[lst.index('case Step.Look:'):lst.index('case Step.Lists:')]
    assert 'Send(' not in look and 'Press(' not in look
