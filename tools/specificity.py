"""Outlier sits on FM's own stylesheets, and a rule of FM's wins over a skin rule of the same specificity (seen in game,
12 Dec 2026: Key/Preferable fills and the Tactics pitch panel kept FM's values). So every Outlier rule that restyles one
of FM's classes repeats that class twice more (.x -> .x.x.x), two classes' worth of extra weight. Rules with an #id, and
rules on Outlier's own olr- classes, are left alone. Run on a sheet to rewrite it in place; running it again changes
nothing (a class already repeated is left as it is)."""
import re, sys

def boost(sel):
    s = sel.strip()
    if not s or '#' in s: return sel
    classes = list(re.finditer(r'\.([A-Za-z_][\w-]*)', s))
    if not classes: return sel
    m = classes[-1]; c = m.group(1)
    if c.startswith('olr-'): return sel
    if s[:m.start()].endswith('.' + c): return sel          # already boosted
    return sel.replace(s, s[:m.end()] + ('.' + c) * 2 + s[m.end():])

def rewrite(css):
    keep = []
    def hide(m): keep.append(m.group(0)); return '\x00%d\x00' % (len(keep) - 1)
    css = re.sub(r'/\*.*?\*/', hide, css, flags=re.S)
    out = _rewrite(css)
    return re.sub(r'\x00(\d+)\x00', lambda m: keep[int(m.group(1))], out)

def _rewrite(css):
    out, i = [], 0
    for m in re.finditer(r'(/\*.*?\*/)|([^{}]+)\{', css, re.S):
        if m.group(1): continue
        out.append(css[i:m.start(2)])
        sels = m.group(2)
        lead = re.match(r'\s*', sels).group(0)
        parts = sels[len(lead):].split(',')
        if parts[0].strip().startswith(':root') or parts[0].strip().startswith('@'):
            out.append(sels)
        else:
            out.append(lead + ','.join(boost(p) for p in parts))
        i = m.end(2)
    out.append(css[i:])
    return ''.join(out)

if __name__ == '__main__':
    for p in sys.argv[1:]:
        s = open(p).read(); t = rewrite(s)
        if t != s: open(p, 'w').write(t); print('boosted', p)
