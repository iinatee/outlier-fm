"""The archive of messages (MessageKeep.cs, ArchivePage.cs): wired where every part is, FM is told of nothing, and what is kept is only ever added to."""
import os
import re

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))


def read(*p):
    with open(os.path.join(ROOT, 'plugin', 'Outlier', *p), encoding='utf-8') as f:
        return f.read()


def test_wired():
    keep, page = read('MessageKeep.cs'), read('ArchivePage.cs')
    assert 'new("MessageArchive"' in read('Settings.cs') and 'Settings.On("MessageArchive")' in keep and 'MessageKeep.On' in page
    for f in ('Probe.cs', 'SaveLoad.cs'):
        assert 'MessageKeep.' in read(f) and 'ArchivePage.' in read(f), f
    assert '"archive"' in read('CrashRule.cs')
    assert 'MessageKeep.DayGoes()' in read('ContinueRun.cs') and 'MessageKeep.Came()' in read('Mail.cs')


def test_fm_is_told_nothing():
    """No event and no value goes to FM. Pressed are its own row of a message, its own "All" where that row stands in another tab, and the link of a name that was pressed."""
    both = read('MessageKeep.cs') + read('ArchivePage.cs')
    for word in ('SendEvent', 'HandleActionEvent', 'Fm.SetValue', 'B.Set('):
        assert word not in both, word
    page = read('ArchivePage.cs')
    assert len(re.findall(r'SimulateButtonClick\(', both)) == 2 and page.index('void Opening(') < page.index('SimulateButtonClick(')
    assert both.count('InvokeLink(') == 1 and page.index('void Who(') < page.index('InvokeLink(') < page.index('void Clicked(')
    # FM's numbers made of several can be below nought
    assert 'is > 0 and var uid' not in page
    # and nothing is opened that wasn't pressed: FM takes an opened message as read
    assert page.count('Go(m, uid)') == 1 and 'pressed && (MessageKeep.UidOf' in page and page.count(', true); return;') == 2


def test_the_file_is_only_added_to():
    keep = read('MessageKeep.cs')
    assert keep.count('FileMode.Append') == 1 and 'FileMode.Create' not in keep and 'WriteAll' not in keep and 'File.Move' not in keep
    # a picture is the one thing that is ever deleted, and by a second press alone
    assert keep.count('File.Delete(') == 1 and 'File.Delete(pic)' in keep
    page = read('ArchivePage.cs')
    assert page.count('MessageKeep.Delete(') == 1 and page.index('case "gone"') < page.index('MessageKeep.Delete(') < page.index('case "open"')


def test_a_message_that_waits_for_an_answer_stays():
    page = read('ArchivePage.cs')
    press = page[page.index('private static void Press('):page.index('private sealed class Shot')]
    assert 'ArchiveAt.Can or ArchiveAt.Failed' in press and '_priority == true && _answered == false ? ArchiveAt.Must' in page


def test_the_switch_stands_in_messages_not_in_home():
    """Home stays standing under Messages with the same tile: only the list whose own page holds the open message is taken (0.60.2 took Home's)."""
    page = read('ArchivePage.cs'); find = page[page.index('bool Find('):page.index('ListIn(VisualElement e')]
    assert 'a.name is not ("ElementBindingRoot" or "PortalMessagesTool")' in find and 'if (named == null) { others++;' in find and '_base = named;' in find
    assert find.index('_base = named;') < find.index('Gone(ref _switch)')


def test_the_picture_waits_for_the_message_to_be_seen():
    """MessageFrame and NxgnPage keep FM's page unseen while they make a message up, and may begin anew: a picture taken then would be empty."""
    page = read('ArchivePage.cs'); shoot = page[page.index('private static void Shooting('):page.index('private static VisualElement Ours()')]
    assert shoot.index('!Seen(s)') < shoot.index('if (!Cards(s))') < shoot.index('Grab(s)')
    for name, of in (('olr-nxgn', 'NxgnPage.cs'), ('olr-frame-main', 'MessageFrame.cs')):
        assert f'"{name}"' in page and f'"{name}"' in read(of), name
