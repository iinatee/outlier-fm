"""FM answers for the stories of its page of News only where it finds a team, a number and a search by name beside the question (GetContextsInternal, 27.2.1).

To 0.52.0 the plugin asked without them: no answer ever came but for the transfers, and nothing said so (NewsSite.TickAhead)."""
import pathlib, re

SRC = (pathlib.Path(__file__).parent.parent / 'plugin' / 'Outlier' / 'NewsSite.cs').read_text(encoding='utf-8')


def test_the_lists_are_asked_with_the_names_fm_looks_for():
    place = re.search(r'ClubAsk\.Place Lists\(TypedValue team\) => ClubAsk\.PlaceOf\((.*)\);', SRC).group(1)
    assert re.match(r'ClubOurs\.Club, team,', place)
    assert '("number", TypedValue.Create(0))' in place and '("debugsearchid", TypedValue.Create(0))' in place


def test_the_place_is_there_before_the_first_ask():
    ahead = SRC[SRC.index('_ahead = new Ahead {'):]
    assert 0 < ahead.index('a.A.At = Lists(team);') < ahead.index('a.A.Ask(')


def test_what_holds_them_is_looked_at_each_time():
    """Rail.Holder is none while FM has the side list off the screen (Team Selection, a match)"""
    assert not re.search(r'Rail\.Holder\.panel', SRC)
