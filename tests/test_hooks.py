"""Every function of FM's that Outlier hooks was tried with the hook library itself (tools/hook-check). 0.39.0 hooked one it can't move, and FM
closed at its first screen, without a line in any log."""
import os, sys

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
