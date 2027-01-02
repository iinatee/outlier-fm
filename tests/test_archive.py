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
    """No event and no value goes to FM; the one thing pressed is FM's own row, for Open in inbox."""
    both = read('MessageKeep.cs') + read('ArchivePage.cs')
    for word in ('SendEvent', 'HandleActionEvent', 'InvokeLink', 'Fm.SetValue', 'B.Set('):
        assert word not in both, word
    page = read('ArchivePage.cs')
    assert len(re.findall(r'SimulateButtonClick\(', both)) == 1 and 'SimulateButtonClick(' in page[page.index('void Opening('):]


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
