# What FM is handed of ours can never be given back (plugin/Outlier/Spares.cs, Lent.cs): one piece for every ask and every row made FM slower at each
# Continue (0.57.0, 1 Jan 2027: 716,000 asks, 733 to 788 ms; 224,000 in 0.56.0). So what is made again and again uses one again, or lets go of what it knew.
import os

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))


def source(name):
    with open(os.path.join(ROOT, 'plugin', 'Outlier', name), encoding='utf-8') as f: return f.read()


def method(text, head):
    at = text.index(head); return text[at:text.index('\n    }\n', at)]


def test_an_ask_makes_no_piece_of_its_own():
    probe = source('Probe.cs')
    for head in ('public static void Once(', 'Cb) Request(TypedValue source', 'Cb) Within(', 'private static Asked Ask('):
        assert 'ConvertDelegate' not in method(probe, head), head
    assert probe.count('DelegateSupport.ConvertDelegate') == 2      # Heard, Repeated


def test_a_page_holds_its_own_word_for_an_ask():
    # two asks may have the same piece one after the other: what is given back late must not end the later one
    probe = source('Probe.cs')
    assert 'ReferenceEqualityComparer.Instance' in probe and 'return (ask.Key, ask.Mine);' in probe and 'ask.Mine = new(ask.On.Fms.Pointer)' in probe


def test_a_piece_is_free_only_once_fm_has_called_it():
    # let go of without an answer FM may still call it, so nothing but an answer gives one back (RepliesTests have the rest)
    assert '.Back(' not in source('Probe.cs') and source('Replies.cs').count('.Back(') == 1
    assert '.Back(' in method(source('Replies.cs'), 'private void Hears(')


def test_every_answer_is_held_against_the_figure_that_was_asked_for():
    probe = source('Probe.cs')
    assert 'hears(key.m_key, v)' in probe and 'ask.Figure = B.BindOneShot(ref span, ask.Owner, ask.On.Fms).m_key;' in method(probe, 'public static void Once(')
    assert 'ask.Figure = Bindings.MakeKey(ref root, ref span).m_key;' in method(probe, 'Cb) Request(TypedValue source')


def test_the_switch_puts_back_a_piece_for_each():
    assert 'Settings.On("AsksReused")' in source('Probe.cs') and 'new("AsksReused", ' in source('Settings.cs')


def test_tiles_rows_and_menus_lend_what_they_hear_with():
    for name in ('ClubView.cs', 'FmButton.cs', 'Slots.cs', 'PlayerIcon.cs', 'Hover.cs', 'Glow.cs'):
        assert 'ConvertDelegate' not in source(name), name
    assert 'ConvertDelegate' not in source('KeyFindings.cs')


def test_it_is_given_up_only_with_the_elements():
    drop = method(source('ClubView.cs'), 'private void Drop(Tile t, bool whole = true)')
    assert drop.index('RemoveFromHierarchy') < drop.index('Lent.Over(t.Keep)')
    over = method(source('Lent.cs'), 'Over(List<object> keep, int first)'); assert '.Off()' in over and 'keep.RemoveRange(0, first)' in over
