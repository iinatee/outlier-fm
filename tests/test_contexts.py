"""Names set beside an ask ("contexts") go on a node of our own (Fm.Place), never on one that stands for FM's object.
FM keeps one shared value per property of an object. BuildRequest(object).AddContext(name) writes into it wherever the object
has a property of that name, for every page of FM's: 0.10.17 to 0.10.22 made the manager their own club that way, and Club
History opened empty. FM's names can't be told apart here, so no file may do it at all."""
import os, re

import pytest

PLUGIN = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), 'plugin', 'Outlier')
# Written on purpose: the number of the page FM's own stack shows, a value of the page itself and not of a club or person (selectedTabIndex): on the Data Hub,
# and on a page that is put back to the tab it was left on. And the players ticked in a mentoring group (SelectedPlayers), which FM's own editor writes there too.
# And the section an editor's page shows, a name of the page's that FM's tabs fill in the same way (field)
# And the season, position and tactic FM's Squad Planner page looks at, which its own tabs, pitch and drop-down write there
ON_PURPOSE = {'Expand.cs': 1, 'PageLeft.cs': 1, 'MentorWrite.cs': 1, 'PlannerWrite.cs': 2, 'PlannerPages.cs': 1, 'EditorPage.cs': 1}


def code(text):
    """the source without comments"""
    return re.sub(r'(?<!:)//[^\n]*', '', re.sub(r'/\*.*?\*/', '', text, flags=re.S))


def faults(name, text):
    lines, out, spared = code(text).split('\n'), [], ON_PURPOSE.get(name, 0)
    for n, line in enumerate(lines, 1):
        if re.search(r'\.AddContext\(|\bBuildRequest\(', line):
            out.append(f'{name}:{n} sets names on FM\'s object: use Fm.Place')
        elif re.search(r'\bCreateUniqueChild\(', line):
            out.append(f'{name}:{n} FM has 256 names for these and then none: use Fm.Child')
        elif re.search(r'\bPlaceOf\(.*\)\.Key\b', line):
            out.append(f'{name}:{n} keeps the key of a place alone: it goes when nobody holds the place')
        elif re.search(r'\bFm\.Once\(\s*\$?"[^"]*\.Tactic\b', line):
            out.append(f'{name}:{n} asks for a team\'s tactic with nothing beside it: never sent without "boolean" (0.58.3), ask from a ClubAsk.PlaceOf that has it')
        elif (m := re.search(r'\bB\.Set\(ref (\w+)', line)):
            # the node set on was made by Fm.Child, a few lines up in the same method
            before = '\n'.join(lines[max(0, n - 45):n])
            key = m.group(1)
            for alias in re.findall(rf'\b{key} = (\w+);', before): key = alias
            if not re.search(rf'\b{key} = (Fm\.)?Child\(', before):
                if spared: spared -= 1
                else: out.append(f'{name}:{n} writes on a node it did not make')
    return out


@pytest.mark.parametrize('name', sorted(f for f in os.listdir(PLUGIN) if f.endswith('.cs')))
def test_names_are_never_set_on_fms_object(name):
    with open(os.path.join(PLUGIN, name), encoding='utf-8') as f:
        assert faults(name, f.read()) == []


@pytest.mark.parametrize('line', [
    'var b = BindingUtils.BuildRequest(Fm.B, person).AddContext(Fm.Span("club"), person);',     # 0.10.22's fault, as it was
    'b = b.AddContext(Fm.Span(name), v);',
    'var k = Fm.Key(row); Fm.B.Set(ref k, ref span, v);',
    'var k = BindingUtils.CreateUniqueChild(B, Bindings.RootKey, Span("olrplace"));',          # 0.10.17 to 0.13.0: no asks with names after 256 of them
    'Fm.Request(club, "Name", sink, ClubAsk.PlaceOf(club, null, null).Key);',
    'Fm.Once("game.GameCurrentManager.Team.Tactic.HasTactic", sink);',                        # 0.58.3: 24 times, and never an answer
])
def test_the_fault_is_seen(line):
    assert faults('X.cs', line)


def test_a_node_of_our_own_is_fine():
    assert faults('X.cs', 'key = Fm.Child(view, "olr");\nvar k = key;\nFm.B.Set(ref k, ref span, v);') == []


def test_ticks_go_to_the_value_itself():
    """0.57.0 wrote the ticked players with the key a Request gives back: that is the group's own node, so FM never heard of them"""
    with open(os.path.join(PLUGIN, 'MentorWrite.cs'), encoding='utf-8-sig') as f: text = code(f.read())
    assert re.search(r'var key = _table\[0\]\.Key;', text) and '_table.Add(Fm.Live(_held, Ticks' in text and 'Fm.Request(' not in text
    with open(os.path.join(PLUGIN, 'Probe.cs'), encoding='utf-8-sig') as f: assert 'return (ask.Key = B.Bind(ref node, ref span, ask.Owner, ask.On.Fms), ask.Mine);' in code(f.read())


# 0.49.0 closed FM as a save came up: these names stand for a whole row of one of FM's lists (a DisplayValuePair). FM looks up the row's number in it
# without a check, and with the bare number in its place FM's data side stops for good ("Application Error"), without a word in any log
ROWS = {'monthindex', 'trainingschedulecategory', 'statcategory'}


def bare(name, text):
    """where one of these names is given a number or the row's number instead of the row"""
    text, out = code(text), []
    for m in re.finditer(r'\("(\w+)",\s*((?:\([^()]*\))?[^(),]*(?:\([^()]*\))?)', text):
        if m.group(1) in ROWS and re.search(r'\bCreate\(|\bNum\(|\bV\(|\.Value\b|^\s*-?\d', m.group(2)):
            out.append(f'{name}:{text.count(chr(10), 0, m.start()) + 1} gives {m.group(1)} as a number: FM wants the row of its list')
    return out


@pytest.mark.parametrize('name', sorted(f for f in os.listdir(PLUGIN) if f.endswith('.cs')))
def test_rows_are_given_whole(name):
    with open(os.path.join(PLUGIN, name), encoding='utf-8-sig') as f: assert not bare(name, f.read())


def test_a_bare_number_is_found():
    assert bare('x', 'At(("monthindex", TypedValue.Create(k)))')
    assert bare('x', 'At(("date", date), ("trainingschedulecategory", (TypedValue)g.Value))')
    assert not bare('x', 'At(("monthindex", (TypedValue)F.MonthRows[k]))')
    assert not bare('x', 'At(("date", date), ("trainingschedulecategory", r))')


# FM puts a change of the squad plan where the first ask for CurrentPlan that is open looks, whoever asked (0.58.1: a winger went to the goalkeepers). Only these two may ask, and take it away at once
@pytest.mark.parametrize('name', sorted(f for f in os.listdir(PLUGIN) if f.endswith('.cs') and f not in ('PlannerAim.cs', 'PlannerRead.cs')))
def test_nobody_else_asks_for_the_current_plan(name):
    with open(os.path.join(PLUGIN, name), encoding='utf-8-sig') as f: assert not re.search(r'CurrentPlan[."]', code(f.read()))
