"""Every function of FM's that Outlier hooks was tried with the hook library itself (tools/hook-check). 0.39.0 hooked one it can't move, and FM
closed at its first screen, without a line in any log."""
import os, re, sys

import pytest

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.join(ROOT, 'tools', 'hook-check'))
import hooks                                    # noqa: E402

# The jump at the beginning is only taken where FM's function is given nothing to work on, and there a prefix of ours keeps FM's function from being called
# (here: test rdx,rdx, the first argument after the point itself, which is the template)
GUARDED = {'SIChartPoint.Initialise': ('Projection.cs', 'private static bool PointPrefix(UnityEngine.AddressableAssets.AssetReferenceT<VisualTreeAsset> template) => template != null;')}


def tried():
    lines = open(os.path.join(ROOT, 'tools', 'hook-check', 'hooks.txt'), encoding='utf-8').read().splitlines()
    return dict(line.split('\t') for line in lines if not line.startswith('#'))


def wrong(found, known):
    out = []
    for (t, n), files in found.items():
        said = known.get(f'{t}.{n}', 'was never tried: run tools/hook-check/check.py')
        if said != 'ok' and f'{t}.{n}' not in GUARDED: out.append(f'{files[0]}: {t}.{n} {said}')
    return out


def test_every_hook_is_one_the_library_can_set():
    assert wrong(hooks.source(), tried()) == []


def test_guarded_ones_have_their_guard():
    for name, (file, line) in GUARDED.items():
        text = open(os.path.join(ROOT, 'plugin', 'Outlier', file), encoding='utf-8').read()
        assert line in text and 'prefix: new HarmonyMethod(typeof(Projection), nameof(PointPrefix))' in text, name


def test_the_hook_that_closed_0_39_0_is_refused():
    text = 'h.Patch(AccessTools.Method(typeof(Panel), nameof(Panel.OnForcedActivation), new[] { typeof(bool), typeof(Panel) }), postfix: x);'
    assert hooks.of('PageStay.cs', text) == [('Panel', 'OnForcedActivation')]
    assert 'bytes off' in wrong({('Panel', 'OnForcedActivation'): ['PageStay.cs']}, tried())[0]


def test_a_hook_that_cannot_be_told_is_an_error():
    with pytest.raises(ValueError): hooks.of('New.cs', 'h.Patch(m, postfix: x);')


# ---- our own side of a hook: Harmony finds it by its name alone, so the name may stand for one function only

NAMED = re.compile(r'HarmonyMethod\(\s*typeof\((\w+)\)(?:\s*,\s*nameof\(\s*(?:\w+\.)?(\w+)\s*\))?')
TYPE = re.compile(r'^[ \t]*(?:(?:public|private|internal|protected|static|sealed|abstract|partial|unsafe|readonly) )*(?:class|struct) (\w+)', re.M)


def twice(files):
    """(class, function) of ours that a hook names and the class has more than once. files: name -> text"""
    texts = {n: re.sub(r'(?<!:)//[^\n]*', '', t) for n, t in files.items()}
    parts, out = {}, set()
    for n, t in texts.items():
        for m in TYPE.finditer(t): parts.setdefault(m[1], set()).add(n)
    for n, t in texts.items():
        for m in NAMED.finditer(t):
            # where the name comes by way of a helper, every name the file says in words or by nameof is looked at
            names = [m[2]] if m[2] else re.findall(r'nameof\(\s*(\w+)\s*\)|"(\w+)"', t)
            for name in {a if isinstance(a, str) else a[0] or a[1] for a in names}:
                there = re.compile(r'^[ \t]*(?:\[[^\n]*?\][ \t]*)*(?:(?:public|private|internal|protected|static|unsafe) )+[^\n=;(]*?\b' + name + r'(?:<\w+>)?\(', re.M)
                n_ = sum(len(there.findall(texts[f])) for f in parts.get(m[1], ()))
                if n_ > 1 or n_ == 0 and m[2]: out.add((m[1], name, n_))
    return out


def test_what_a_hook_calls_stands_once_in_its_class():
    folder = os.path.join(ROOT, 'plugin', 'Outlier')
    files = {f: open(os.path.join(folder, f), encoding='utf-8').read() for f in os.listdir(folder) if f.endswith('.cs')}
    assert sum(len(NAMED.findall(t)) for t in files.values()) > 80
    assert twice(files) == set()


def test_the_name_that_kept_0_56_0_from_keeping_pages_is_refused():
    one = 'internal static partial class PageKeep\n{\n    h.Patch(x, prefix: new HarmonyMethod(typeof(PageKeep), nameof(Returns)));\n    private static bool Returns(PanelHistoryManager __instance, int __0) => true;\n}'
    two = 'internal static partial class PageKeep\n{\n    private static bool Returns(PageKeepRule.Page page) => false;\n}'
    assert twice({'PageKeep.cs': one}) == set()
    assert twice({'PageKeep.cs': one, 'PageAhead.cs': two}) == {('PageKeep', 'Returns', 2)}
