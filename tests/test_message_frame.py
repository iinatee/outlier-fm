"""Messages in one frame (MessageFrame.cs, MessageFrameRead.cs, inbox.py, messages.uss): wired where every page is, FM's page always given back, and the names both sides go by."""
import os
import re

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))


def read(*p):
    with open(os.path.join(ROOT, *p), encoding='utf-8') as f: return f.read()


PAGE, ASKS = read('plugin', 'Outlier', 'MessageFrame.cs'), read('plugin', 'Outlier', 'MessageFrameRead.cs')
SKIN, INBOX = read('skin', 'outlier', 'styles', 'messages.uss'), read('builder', 'inbox.py')


def test_wired():
    assert 'new("MessageFrame"' in read('plugin', 'Outlier', 'Settings.cs') and 'Settings.On("MessageFrame")' in PAGE
    for f in ('Probe.cs', 'SaveLoad.cs'): assert 'MessageFrame.' in read('plugin', 'Outlier', f), f
    assert '"messageframe"' in read('plugin', 'Outlier', 'CrashRule.cs') and "messages.uss" in read('skin', 'outlier', 'main.uss')


def test_what_is_changed_on_fms_page_is_put_back():
    """FM uses the same elements for the next message"""
    back = PAGE[PAGE.index('private static void Leave()'):PAGE.index('private static void Drop(')]
    for s in set(re.findall(r'_scroll\.style\.(\w+) = ', PAGE)): assert f'_scroll.style.{s} = StyleKeyword.Null' in back, s
    for s in set(re.findall(r's\.(\w+) = ', PAGE[PAGE.index('private static void Above('):PAGE.index('private static bool _under;')])): assert re.search(rf's\.{s} = (s\.\w+ = )*StyleKeyword\.Null', back), s
    assert 'RemoveFromClassList("olr-msg-sided")' in back and 'Back()' in back


def test_the_names_both_sides_go_by():
    for c in ('olr-msg-sided', 'olr-msg-main'): assert f'"{c}"' in PAGE and f'.{c}' in SKIN, c
    for c in ('olr-msg-match', 'olr-msg-who'): assert f"'{c}'" in INBOX and f'.{c}' in SKIN, c
    assert '"olr-msg-match"' in ASKS and '"olr-frame-main"' in PAGE and '"olr-frame-main"' in read('plugin', 'Outlier', 'ArchivePage.cs')
    assert "'OlrPast'" in INBOX and '"OlrPast"' in read('plugin', 'Outlier', 'MatchNowPast.cs')


def test_fm_is_told_nothing_but_by_a_press():
    for s in (PAGE, ASKS): assert 'SendEvent' not in s and 'HandleActionEvent(' not in s
    assert PAGE.count('SimulateButtonClick(') == 1 and PAGE.index('SimulateButtonClick(') > PAGE.index('void Clicked(')


def test_the_nxgn_message_is_left_to_its_own_page(): assert '!NxgnRule.Is(title)' in PAGE
