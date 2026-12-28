"""A row of FM's CurrentInjuryList is the player. Asked for its "Player" or for "InjuryDuration", which an injury has, it never
answers: the Continue pop-up of 0.18 to 0.45.1 had grey heads and no time out for that. ClubAsk.Injured asks it rightly."""
import glob, os, re

PLUGIN = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), 'plugin', 'Outlier')


def test_every_injury_list_is_read_by_injured():
    seen = 0
    for path in glob.glob(os.path.join(PLUGIN, '*.cs')):
        with open(path, encoding='utf-8-sig') as f: text = re.sub(r'(?<!:)//[^\n]*', '', f.read())
        for m in re.finditer(r'"CurrentInjuryList"', text):
            seen += 1
            assert '.Injured(row,' in text[m.end():m.end() + 500], os.path.basename(path)
        assert not re.search(r'"(Player\.)?InjuryDuration', text), os.path.basename(path)
    assert seen >= 3
