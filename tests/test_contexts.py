"""Names set beside an ask ("contexts") go on a node of our own (Fm.Place), never on one that stands for FM's object.
FM keeps one shared value per property of an object. BuildRequest(object).AddContext(name) writes into it wherever the object
has a property of that name, for every page of FM's: 0.10.17 to 0.10.22 made the manager their own club that way, and Club
History opened empty. FM's names can't be told apart here, so no file may do it at all."""
import os, re

import pytest

PLUGIN = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), 'plugin', 'Outlier')
# Written on purpose: the number of the page FM's own stack shows, a value of the page itself and not of a club or person (selectedTabIndex): on the Data Hub,
# and on a page that is put back to the tab it was left on
ON_PURPOSE = {'Expand.cs': 1, 'PageLeft.cs': 1}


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
])
def test_the_fault_is_seen(line):
    assert faults('X.cs', line)


def test_a_node_of_our_own_is_fine():
    assert faults('X.cs', 'key = Fm.Child(view, "olr");\nvar k = key;\nFm.B.Set(ref k, ref span, v);') == []
