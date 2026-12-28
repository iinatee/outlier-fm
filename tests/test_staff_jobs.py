"""FM says a person's job (JobString) only beside a team and who asks. Asked without them it never answers: up to 0.48.1 your staff's
jobs all read "-" beside a staff member's contract, and the table came seconds late, as it waited for them."""
import os, re

PLUGIN = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), 'plugin', 'Outlier')


def test_your_staffs_jobs_are_asked_beside_your_team():
    with open(os.path.join(PLUGIN, 'Negotiation.cs'), encoding='utf-8') as f: text = f.read()
    crew = text[text.index('private static void AskCrew('):text.index('private static bool CrewReady(')]
    ask = re.search(r'Q\("JobString",.*\);', crew)
    assert ask and ask.group(0).endswith(', _crewSide);')
    assert re.search(r'_crewSide \?\?= ClubAsk\.PlaceOf\(null, _team, null, more: new\[\] \{ \("human", _us\) \}\)', crew)
