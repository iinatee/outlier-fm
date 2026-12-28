"""Staff offers by department (StaffOffers.cs): the page is wired where every page of ours is."""
import os

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))


def read(*p):
    with open(os.path.join(ROOT, *p), encoding='utf-8') as f: return f.read()


def test_can_be_switched_off_and_is_wired():
    page = read('plugin', 'Outlier', 'StaffOffers.cs')
    assert 'new("StaffOffers"' in read('plugin', 'Outlier', 'Settings.cs') and 'Settings.On("StaffOffers")' in page
    for f in ('Fade.cs', 'Probe.cs', 'SaveLoad.cs'): assert 'StaffOffers.' in read('plugin', 'Outlier', f), f


def test_fms_own_names_are_asked():
    page = read('plugin', 'Outlier', 'StaffOffers.cs')
    for name in ('StaffTransferActivityCard', 'StaffSubGroupJobsData', 'TransferActivityStaffListIn', 'TransferActivityStaffListOut'): assert name in page, name


def test_it_is_asked_before_the_club_page():
    # The club page's watch holds every page that is about a club until it knows better, and whoever holds a page ends the row of those asked: in 0.48.0 the
    # staff offers were asked after it, and so never
    row = next(l for l in read('plugin', 'Outlier', 'Fade.cs').splitlines() if 'club = !proc &&' in l)
    assert row.index('StaffOffers.Opened') < row.index('ClubPage.Opened') < row.index('ClubHistory.Opened')
