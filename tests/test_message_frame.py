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


def test_nothing_of_fms_that_can_be_pressed_goes_out_of_reach():
    """A page of ours only where it leaves nothing behind; the buttons over the advice only once ours stand; every way out of it says why in the log"""
    page = PAGE[PAGE.index('private static void Page('):PAGE.index('private static void NotOwn(')]
    assert page.index('LeftBehind()') < page.index('_main = Made(') < page.index('Above(true)')
    assert 'ClubButton' in PAGE and PAGE.count('e.name is "') == 1          # only badges are let go
    advice = PAGE[PAGE.index('private static void Advice('):PAGE.index('private static string Said(')]
    for what in ('Away(o.Tabs)', 'Away(o.Head)'): assert advice.index('_side is not { Ready: true }') < advice.index(what), what
    assert re.search(r'_foot is \{ Ready: true \} && [^\n]+Away\(o\.Head\)', advice) and 'Only(o.Tabs, o.Act, o.See)' in advice and 'Only(o.Head, apply, ack)' in advice
    assert 'DisplayStyle.None' not in PAGE[PAGE.index('private static void Foot('):PAGE.index('private static List<SIButton> Buttons(')]
    assert '#PortalMessagesToolActionBar' not in SKIN or 'display: none' not in SKIN[SKIN.index('#PortalMessagesToolActionBar'):].split('}')[0]
    assert 'age > Last' in PAGE and 'DynamicCardId' not in ASKS


def test_fms_page_is_seen_without_waiting_for_what_stands_in_the_column():
    """Clicking through the inbox must not blink: only the advice and pages of ours wait"""
    narrow = PAGE[PAGE.index('private static void Narrow('):PAGE.index('private static void Wide(')]
    wait = narrow[narrow.index('bool up = Side(now)'):narrow.index('Reveal(); o.Put = true; Foot(); Note($"{o.F.Kind} beside')]
    assert wait.count('return') == 1 and wait.index('MsgKind.Advice') < wait.index('return')
    show = PAGE[PAGE.index('private static void Show('):PAGE.index('private static void Narrow(')]
    assert 'o.A.AllIn' not in show.replace('{o.A?.AllIn}', '')


def test_the_nxgn_page_the_archive_and_the_frame_share_fms_page():
    """All three use FM's one scroll: what the NXGN page has hidden stays so, neither looks for the page anew while the other stands in it, and no picture is taken of a message out of sight"""
    nxgn = read('plugin', 'Outlier', 'NxgnPage.cs')
    leave = PAGE[PAGE.index('private static void Leave()'):PAGE.index('private static void Above(')]
    assert leave.index('NxgnPage.Hides(_scroll)') < leave.index('if (!nxgn) _scroll.style.display = StyleKeyword.Null')
    assert leave.index('if (_under) Above(false)') < leave.index('if (nxgn) _scroll.style.opacity = 0f')
    for page in (PAGE, nxgn): assert 'ClubStage.Showing(_scroll))' not in page[page.index('private static bool Find('):][:900]
    shoot = read('plugin', 'Outlier', 'ArchivePage.cs'); shoot = shoot[shoot.index('private static void Shooting('):]
    assert shoot.index('if (MessageFrame.Unseen) return;') < shoot.index('Cards(s)') < shoot.index('Grab(s)')
