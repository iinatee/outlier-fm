using System;
using System.Collections.Generic;
using SI.Bindable;
using SI.Core;
using SI.UI;
using UnityEngine;
using UnityEngine.UIElements;
using static Outlier.KeyFindings;

namespace Outlier;

// The report of a match that is over, on one page (owner 29 Dec 2026 01:22, of 0.51: "Match report could do with being one screen - why not model it after the full time
// report screen?"; 01:34: "Build it as drawn", Fm Skin/screens/match-report/v1). MatchGridPast.cs draws it, MatchNowPast.cs asks FM, MatchTool how such a page stands over FM's.
//
//  * It is FM's PastMatchTeamReport: any match that has been played, whoever played it, opened from Fixtures, results, a competition's page. Not while a match is being
//    played: what is known then is of that match, and FM's page stays FM's.
//  * It has the room of FM's #Card-frame, beside the side list and under the bar. FM's page goes on under it, out of sight: Goals and its list, View Stats and Load Graphs are
//    FM's own buttons there, and its graphs are read there.
//  * Load Graphs: of some matches FM has graphs that it loads only when asked. Once it has, all is asked again, and what stood there stays until the new is in.
//  * The page is held out of sight until ours is on it (Holds), for a second and a half at the most.
// [Views] MatchReport. Log: "matchreport:".
internal sealed class MatchPast : MatchTool
{
    private static MatchPast _this;
    internal MatchPast() : base("matchreport", "MatchReport", "PastMatchTeamReport") { _this = this; }

    private MatchNow.PastRead _s, _next; private float _lookAt, _nextAt, _loadAt = -100; private int _anew; private string _plan = ""; private readonly HashSet<string> _news = new(); private IntPtr _seen;
    private SIButton _play, _stats, _load; private SIDropdown _which; private int _down = -1; private bool _open; private float _openAt;

    protected override bool InMatch => false;
    protected override bool Beneath => true;
    protected override string[] Parts => MatchGrid.PastParts;
    protected override (float W, float H) Least => (MatchGrid.ReportW, MatchGrid.ReportH);
    protected override (float W, float H, float K, bool Smaller) Narrow => (MatchGrid.NeedW(MatchGrid.LeastSlim), MatchGrid.ReportH, MatchGrid.LeastK(MatchGrid.LeastSlim), false);
    protected override Func<float, float, bool, (float X, float Y, float W, float H)> CardSide => MatchGrid.PastMan;
    protected override bool Known => _s is { Known: true };
    protected override Bx Draw(string part, float w, float h) => _s == null ? null : MatchGrid.PastPart(_s.F, part, w, h);
    protected override void Dressed(VisualElement host) { host.style.backgroundColor = Hex(Olr.Deep); ThemeUi.Page(host); }

    protected override VisualElement Veiled(VisualElement panel) => panel.Q("Card-frame", (string)null);
    protected override VisualElement Content(VisualElement panel) => panel.Q("Card-frame", (string)null);
    protected override bool Framed => true;
    protected override Rect? Frame(Page p)
    {
        if (p.Cover?.panel == null) return null; var all = p.Panel.worldBound; var at = p.Cover.worldBound; var c = p.Cover.contentRect; if (!(c.width > 100) || !(c.height > 100) || float.IsNaN(at.x + at.y + all.x + all.y)) return null;
        return new Rect(at.x - all.x + c.x, at.y - all.y + c.y, c.width, c.height);
    }

    // A page of this kind has been opened: it is shown once ours stands on it, or FM's is to be seen
    internal static bool Holds(VisualElement panel) => _this?.P is { Given: false } p && panel != null && p.Panel.Pointer == panel.Pointer && Fade.Hold(panel, () => _this.P is not { Given: false, Shown: false } q || q.Panel.Pointer != panel.Pointer, 1.8f, 0.14f);

    protected override void Forget() { _s?.End(); _next?.End(); _s = _next = null; _plan = ""; _seen = IntPtr.Zero; _anew = 0; _loadAt = -100; }
    protected override void Closed(VisualElement panel) => Forget();
    protected override void Left() { _play = _stats = _load = null; Shut(); _which = null; }

    // ---- what it is about ------------------------------------------------------------------------------------------------------------------------------------------

    protected override MatchNow.Match Asked(Page p, float now)
    {
        if (now >= _lookAt)
        {
            _lookAt = now + (_s == null ? 0.02f : 0.25f); TypedValue v = null; try { v = Fm.Context(p.Cover, "fixture", out _, true, p.Panel.hierarchy.parent); } catch { }
            // the same page may be given another match (the arrows, a press on a result): then all of it is another one's
            if (v?.Get() is { } its && its.Pointer != _seen) { _seen = its.Pointer; if (_s == null || Another(_s.V, v, out bool sure) && (sure || _anew++ < 5)) { _next?.End(); _next = null; _s?.End(); _s = Begun(p, v, now); p.Card?.Shut(); p.Built = p.Built && p.Shown; if (p.Host != null) Soon(Parts); } }
        }
        if (_s == null) return null; string open = p.Card?.Open ?? ""; long until = Idle.ForPage(p.Shown ? 1.5 : 4);
        if (_next is { } n) { n.Tick(now, until, ""); if (n.Known && (n.Settled || now > _nextAt + 5)) { _s.End(); _s = n; _next = null; _plan = ""; Soon(Parts); } }
        _s.Tick(now, until, open); return _s.M;
    }
    private MatchNow.PastRead Begun(Page p, TypedValue v, float now) => new(Fm.Rewrap(v), p.Panel, p.Cover, now);
    // sure: FM's own numbers say so; without them a page that only looks new each time isn't asked for again and again
    private static bool Another(TypedValue a, TypedValue b, out bool sure) { sure = false; if (ClubAsk.Record(a) is { Kind: >= 0 } x && ClubAsk.Record(b) is { Kind: >= 0 } y) { sure = true; return x != y; } try { return !a.Equals(b); } catch { return true; } }

    protected override bool Begin(MatchNow.Match m, float now) => _s?.M == m;
    protected override bool Fresh(MatchNow.Match m, string open, float now) => false;      // asked for with the rest

    protected override void Read(MatchNow.Match m, float now, long until)
    {
        var s = _s; Buttons(s, now); _news.Clear(); s.News(_news); foreach (string k in _news) Mark(k);
        var g = s.F.Report.Stage.Grid; string open = P.Card?.Open ?? ""; if (open != g.Open) { g.Open = open; Soon("hteam", "ateam"); }
        string plan = MatchGrid.PastPlan(s.F); if (plan != _plan) { _plan = plan; Soon(Parts); }
        Choosing(now);
    }

    // ---- FM's own buttons ----------------------------------------------------------------------------------------------------------------------------------------------

    private float _buttonsAt;
    private static bool Can(SIButton b) => b?.panel != null && b.enabledInHierarchy && b.areAncestorsAndSelfDisplayed;
    private void Buttons(MatchNow.PastRead s, float now)
    {
        if (now < _buttonsAt || P.Cover is not { } fm) return; _buttonsAt = now + 0.3f; var f = s.F;
        if (_play?.panel == null) _play = fm.Q("StartPastMatchPlayback", (string)null)?.TryCast<SIButton>(); if (_load?.panel == null) _load = fm.Q("loadmatch", (string)null)?.TryCast<SIButton>();
        if (_which?.panel == null) _which = First(fm.Q("mentality-dropdown", (string)null), e => e.TryCast<SIDropdown>() != null)?.TryCast<SIDropdown>(); if (_stats?.panel == null) _stats = First(fm.Q("statsOnlyView", (string)null), e => e.TryCast<SIButton>() != null)?.TryCast<SIButton>();
        bool watch = Can(_play), stats = Can(_stats), load = Can(_load); string says = f.Watch; if (_which?.panel != null && First(_which, e => e.TryCast<TextElement>() is { } t && NowRule.Plain(t.text) is { Length: > 1 and < 30 })?.TryCast<TextElement>() is { } words) says = NowRule.Plain(words.text);
        // FM has loaded them: everything is asked for again, as an ask that was open before isn't told
        if (_loadAt > 0 && !load && f.CanLoad && _next == null) { _loadAt = -100; _nextAt = now; _next = Begun(P, s.V, now); Note("FM has loaded its graphs: asked again"); }
        if ((watch, stats, load, says) == (f.CanWatch, f.CanStats, f.CanLoad, f.Watch)) return; if (!_told && now - P.From > 1) { _told = true; Note($"FM's buttons: play {(watch ? $"\"{says}\"" : "no")}, statistics {(stats ? "yes" : "no")}, load graphs {(load ? "yes" : "no")}"); }
        (f.CanWatch, f.CanStats, f.CanLoad, f.Watch) = (watch, stats, load, says); Mark("score", "stats");
    }
    private bool _told;

    // FM's list of what can be watched, opened under our arrow: FM opens a list where the thing it belongs to stands, and that is out of sight
    private void Choosing(float now)
    {
        if (_which is not { } menu) { _down = -1; _open = false; return; } if (menu.panel == null) { Shut(); _which = null; return; }
        if (_open) { if (now - _openAt > 0.3f && !menu.IsOpen) { Shut(); _buttonsAt = 0; } return; }
        if (_down < 0 || !FmMenu.Free(ref _down)) return; menu.ShowDropdown(); _open = true; _openAt = now; _down = -1;
    }
    private void Shut() { _down = -1; if (!_open && _which?.style.translate.keyword == StyleKeyword.Null) return; _open = false; try { if (_which?.panel != null) _which.style.translate = StyleKeyword.Null; } catch { } }

    protected override void Pressed(string what, string[] q)
    {
        if (_s is not { } s || P is not { } p) return; void Own(SIButton b, string name) { if (Can(b)) { Note(name + " pressed"); b.SimulateButtonClick(false); } else { Note($"{name}: FM's button can't be pressed now"); _buttonsAt = 0; } }
        switch (q[0])
        {
            case "goals" when q.Length > 1:
                if (_which?.panel == null || _open || _down >= 0) break; var o = p.Host.worldBound; var at = _which.worldBound; if (float.IsNaN(at.x + at.y)) break;
                var (x, y, w, _) = MatchGrid.PastScore(p.Wide, p.High); _which.style.translate = new StyleTranslate(new Translate(o.x + (x + w - 13) * p.K - at.xMax, o.y + (y + 54) * p.K - at.yMax)); _down = Beat.Count; break;
            case "goals": Own(_play, "FM's highlights"); break; case "fullstats": Own(_stats, "View Stats"); break;
            case "load": Own(_load, "Load Graphs"); _loadAt = Time.realtimeSinceStartup; break;
            case "menu": case "set": if (MatchNow.Choose(s.M, what)) Soon("menu", "hteam", "ateam"); break;
            case "second": if (MatchNow.Choose(s.M, what)) Soon("menu", "hnet", "anet", "hshots", "ashots", "hheat", "aheat"); break;
            case "wide": case "shut": case "pick": case "phase": if (MatchNow.Choose(s.M, what)) Soon("menu", "hwide", "awide"); break;
        }
    }
}
