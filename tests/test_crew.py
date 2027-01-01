"""Staff's five pages (CrewPages.cs): wired where every page of ours is, and FM is asked by names it has."""
import os
import re

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))


def read(*p):
    with open(os.path.join(ROOT, *p), encoding='utf-8') as f: return f.read()


def test_can_be_switched_off_and_is_wired():
    page = read('plugin', 'Outlier', 'CrewPages.cs')
    assert 'new("StaffPages"' in read('plugin', 'Outlier', 'Settings.cs') and 'Settings.On("StaffPages")' in page
    for f in ('Fade.cs', 'Probe.cs', 'SaveLoad.cs', 'ProcTime.cs'): assert 'CrewPages.' in read('plugin', 'Outlier', f), f


def test_it_is_asked_before_the_club_page():
    row = next(l for l in read('plugin', 'Outlier', 'Fade.cs').splitlines() if 'club = !proc &&' in l)
    assert row.index('CrewPages.Opened') < row.index('ClubPage.Opened')


def test_the_attributes_are_those_of_fms_own_comparison():
    ours = set(re.findall(r'new\("(\w+Attribute)"', read('plugin', 'Outlier', 'CrewFacts.cs')))
    fms = set(re.findall(r'"(\w+Attribute)"', read('plugin', 'Outlier', 'Staff.cs')))
    assert len(ours) == 22 and fms <= ours, fms - ours


def test_nothing_is_written_to_fm():
    for f in ('CrewPages.cs', 'CrewRead.cs'): assert not re.search(r'Fm\.(Write|Send|Put)\b', read('plugin', 'Outlier', f)), f


def test_nothing_stays_open_with_fm_once_the_page_is_left_or_continue_is_pressed():
    page, ask = read('plugin', 'Outlier', 'CrewPages.cs'), read('plugin', 'Outlier', 'CrewRead.cs')
    reads = page[page.index('private static void Reads('):]
    assert re.search(r'else if \(_ahead \|\| _looked\) \{ if \(now - _openAt > 0\.5f\) DayGoes\(\); return; \}', reads)
    assert reads.index('.Pressed) return;') < reads.index('_base = new(now)')
    run = read('plugin', 'Outlier', 'ContinueRun.cs')
    assert run.index('CrewPages.DayGoes();') < run.index('Fm.LetAnswered(3')
    assert ask.count('Stays = true') == 1, 'only the watch of the open page; what is answered of the rest is let go at a Continue'
