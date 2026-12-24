using System;
using UnityEngine;
using UnityEngine.UIElements;
using static Outlier.KeyFindings;

namespace Outlier;

// FM opens its pages over a match (Tactics, Opposition Instructions, Penalties) as far down as its own bars over the match need, 85 units; ours are 48 high
// (matchbars.py: OlrBand), and what was between them stood black under the band. The page begins where the band ends, and has that much more room.
//  * Once the gap has been the same in two frames, and only one that can be this one; nothing where something on the way up cuts the page off.
//  * Looked at again when it is laid out: a page that lost at its foot what it won at its head gets FM's place back.
// Log: in the part's own lines.
internal sealed class MatchLift
{
    private readonly VisualElement _panel; private readonly Action<string> _note; private VisualElement _band; private float _gap = float.NaN, _foot, _at = -1, _from = -1; private bool _over, _on; private StyleLength _was;
    internal MatchLift(VisualElement panel, Action<string> note) { _panel = panel; _note = note; }

    // It is decided and laid out: what is measured from now on is what the page gets
    internal bool Rests => _over || _on && Time.frameCount > _frame + 1;
    private int _frame;

    internal void Tick(float now)
    {
        if (_over || _panel.panel == null) return; if (_from < 0) _from = now;
        var at = _panel.worldBound; if (!(at.width > 100) || !(at.height > 100)) return;
        if (_on)
        {
            if (now - _at < 0.1f) return; _over = true;                      // laid out by now
            if (Math.Abs(at.yMax - _foot) > 1.5f || Math.Abs(at.y - Under()) > 1.5f) { End(); _note($"moving FM's page up by {_gap:0} left it from {at.y:0} to {at.yMax:0}, not to {_foot:0}: taken back"); }
            return;
        }
        if (now - _from > 3f) { _over = true; return; }
        float under = Under(), gap = at.y - under; if (float.IsNaN(gap)) return;
        if (!(Math.Abs(gap - _gap) < 0.1f)) { _gap = gap; return; }
        if (!ShapeRule.Lifts(gap)) { if (Math.Abs(gap) > 1f) _note($"FM's page begins {gap:0} under the bar: left there"); _over = true; return; }
        if (Cut(under) is { } name) { _note($"FM's page can't go up by {gap:0}: #{name} cuts it off"); _over = true; return; }
        _on = true; _at = now; _frame = Time.frameCount; _was = _panel.style.marginTop; _foot = at.yMax; _panel.style.marginTop = _panel.resolvedStyle.marginTop - gap; _note($"FM's page begins {gap:0} further up, where the bar ends");
    }

    private float Under()
    {
        if (_band?.panel == null || !_band.areAncestorsAndSelfDisplayed)
        {
            VisualElement top = _panel; while (top.hierarchy.parent is { } up) top = up;
            _band = Seen(top);
        }
        return _band == null ? float.NaN : _band.worldBound.yMax;
    }
    // FM keeps one band for each of its reasons to show it: the one that is on the screen
    private static VisualElement Seen(VisualElement top)
    {
        VisualElement hit = null; var all = top.Query<VisualElement>("OlrBand", (string)null).ToList(); for (int i = 0; i < all.Count && hit == null; i++) if (all[i].areAncestorsAndSelfDisplayed && all[i].worldBound.height > 20) hit = all[i]; return hit;
    }
    // Who, of what holds the page, would cut off what stands higher
    private string Cut(float to)
    {
        for (var e = _panel.hierarchy.parent; e != null; e = e.hierarchy.parent) { if (e.worldBound.y <= to + 0.5f) return null; if (e.ShouldClip()) return e.name; }
        return null;
    }
    internal void End() { if (!_on) return; _on = false; _over = true; try { _panel.style.marginTop = _was; } catch { } }
}
