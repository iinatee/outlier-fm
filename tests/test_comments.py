"""Code that ended up behind a comment on its own line: it builds, and what it did is gone. (Nearly so after 0.56.0: the line that shows a large graph in a match stood behind "the match page's own corner".)"""
import glob, os, re

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
# a statement after another one, up to the end of the line
CODE = re.compile(r';\s+(?:return|break|continue|[\w.\[\]]+(?:\([^;]*\)|\s*[-+*/|&]?=\s[^;]+|\+\+|--));\s*$')


def remark(line):
    """what stands behind // on a line, '' where there is nothing (not within words)"""
    inside, i = False, 0
    while i < len(line) - 1:
        c = line[i]
        if inside and c == '\\': i += 2; continue
        if c == '"' and line[max(0, i - 1):i + 2] != "'\"'": inside = not inside
        elif not inside and line.startswith('//', i): return line[i + 2:]
        i += 1
    return ''


def swallowed(text):
    """lines with code before the comment and a statement at the end of it"""
    return [n for n, l in enumerate(text.splitlines(), 1) if (r := remark(l)) and l.split('//')[0].strip() and CODE.search(r)]


def test_no_code_stands_behind_a_comment():
    found = [f'{os.path.basename(f)}:{n}' for f in sorted(glob.glob(os.path.join(ROOT, 'plugin', 'Outlier', '*.cs'))) for n in swallowed(open(f, encoding='utf-8').read())]
    assert found == []


def test_the_line_that_hid_the_large_graphs_is_found():
    assert swallowed("o.top = p.Y - hy;      // the match page's own corner s.opacity = Math.Min(1, l.On * 2.5f); l.Show(true);") == [1]
    assert swallowed('Go("http://a; b();");      // (a league table\'s rows are tiles of their own)') == []
