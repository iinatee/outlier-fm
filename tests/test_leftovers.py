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
    assert probe.count('DelegateSupport.ConvertDelegate') == 2      # Ear, Repeated


def test_a_page_holds_its_own_word_for_an_ask():
    # two asks may have the same piece one after the other: what is given back late must not end the later one
    probe = source('Probe.cs')
    assert 'ReferenceEqualityComparer.Instance' in probe and 'return (ask.Key, ask.Mine);' in probe and 'Mine = new(ear.Cb.Pointer)' in probe


def test_what_fm_says_again_and_again_keeps_its_piece():
    pump = method(source('Probe.cs'), 'public static void Pump()')
    assert 'Ears.Back' not in pump and 'Free(' not in pump


def test_tiles_rows_and_menus_lend_what_they_hear_with():
    for name in ('ClubView.cs', 'FmButton.cs', 'Slots.cs', 'PlayerIcon.cs', 'Hover.cs', 'Glow.cs'):
        assert 'ConvertDelegate' not in source(name), name
    assert 'ConvertDelegate' not in source('KeyFindings.cs')


def test_it_is_given_up_only_with_the_elements():
    drop = method(source('ClubView.cs'), 'private void Drop(Tile t, bool whole = true)')
    assert drop.index('RemoveFromHierarchy') < drop.index('Lent.Over(t.Keep)')
    over = method(source('Lent.cs'), 'Over(List<object> keep, int first)'); assert '.Off()' in over and 'keep.RemoveRange(0, first)' in over
