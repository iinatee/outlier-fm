using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using static Outlier.KeyFindings;

namespace Outlier;

// Club overview (template ClubSiteBlock): Nathan's example of a poorly used screen (13 Dec 05:21).
// FM's four columns are First Team / About / Transfer History / News. Outlier puts a squad data panel
// over the News column: the players listed in FM's First Team table, each with their data score for
// their best position and the measure they stand out in. Players come from FM's own table (by name,
// matched to the league read), so it works for any club in the league; for other clubs (fewer than
// three matches) FM's News column stays.
internal static class ClubSite
{
    private const string RootName = "olr-club-data";
    private static VisualElement _first, _news, _host, _root, _body;
    private static Rect _lastRect;
    private static float _next, _repinAt;
    private static string _sig;
    private static int _notes;

    // Fallback when FM's table cells give no names: the club's squad from the table's own binding
    // (tactic.SquadPlayers), read directly. Works for clubs outside the user's league too.
    private static readonly List<(SI.Bindable.Bindings.Key, SI.Bindable.Bindings.ValueChangedCallback)> Handles = new();
    private static readonly Queue<SI.Core.TypedValue> Sources = new();
    private static readonly List<League.Known> Direct = new();
    private static int _directState, _issued, _answered; // 0 none, 1 asked, 2 reading, 3 done
    private static float _directSince, _firstSeen, _quietSince;
    private static int _seenAnswers = -1;
    // 0.10.14: a club of another league is ranked against its own (OtherLeagues), position by position
    private static readonly List<(SI.Bindable.Bindings.Key, SI.Bindable.Bindings.ValueChangedCallback)> LeagueHandles = new();
    private static readonly Dictionary<League.Template, PeerPool> Pools = new();
    private static OtherLeagues.Whose _whose;
    private static PeerPool Pool(League.Template t) => t != null && Pools.TryGetValue(t, out var p) ? p : League.Home;

    // From the census walk: FM's #FirstTeam column of the club overview.
    public static void Notice(VisualElement firstTeam)
    {
        if (_first != null && _first.Pointer == firstTeam.Pointer) return;
        var parent = firstTeam.hierarchy.parent;
        if (parent == null) return;
        VisualElement news = null;
        for (int i = 0; i < parent.hierarchy.childCount; i++)
            if (parent.hierarchy[i]?.name == "News") { news = parent.hierarchy[i]; break; }
        if (news == null) return;
        Unmount();
        _first = firstTeam; _news = news; _host = parent;
        _lastRect = default; _sig = null; _next = 0;
        _directState = 0; Direct.Clear(); Sources.Clear(); Fm.Release(Handles); Fm.Release(LeagueHandles); _whose = null; Pools.Clear(); _firstSeen = UnityEngine.Time.realtimeSinceStartup;
        _root = new VisualElement { name = RootName };
        _root.style.position = Position.Absolute;
        _root.style.display = DisplayStyle.None;
        _root.style.backgroundColor = Hex(0x121921);
        Border(_root, 1, Hex(0x2F3B4A));
        Radius(_root, 8);
        _root.style.paddingLeft = 14; _root.style.paddingRight = 14; _root.style.paddingTop = 12; _root.style.paddingBottom = 12;
        _root.style.overflow = Overflow.Hidden;
        var sv = new ScrollView(ScrollViewMode.Vertical);
        sv.style.flexGrow = 1;
        sv.verticalScrollerVisibility = ScrollerVisibility.Hidden;
        sv.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
        _root.Add(sv);
        _body = new VisualElement();
        sv.Add(_body);
        _host.hierarchy.Add(_root);
        if (_notes++ < 10) Out.Line($"clubsite: panel mounted over #News in #{_host.name}");
    }

    private static void Unmount()
    {
        try { _root?.RemoveFromHierarchy(); } catch { }
        _first = _news = _host = _root = _body = null;
        Fm.Release(LeagueHandles);
        _whose = null;
    }

    // Who the club's players are ranked against is known, and read.
    private static bool Ranked(List<League.Known> players)
    {
        if (_whose == null)
        {
            var one = players.Find(k => k.Src != null);
            if (one != null) _whose = OtherLeagues.Ask(one.Src, LeagueHandles);
        }
        bool all = true;
        foreach (var k in players)
        {
            var t = Hover.Template(k.Values);
            if (t == null || !(k.Values[League.Measures.Length + 1] >= League.MinMinutes)) continue;
            var p = OtherLeagues.For(_whose, t);
            if (p == null) all = false; else Pools[t] = p;
        }
        return all;
    }

    public static void Tick(float now)
    {
        if (_root == null) return;
        try
        {
            if (_first.panel == null || _host.panel == null) { Unmount(); return; }
            Pin(now);
            if (_directState == 2) { DirectIssue(); }
            if (now < _next) return;
            _next = now + (_directState == 1 || _directState == 2 ? 0.25f : 2f);
            if (!League.Ready) return;
            // 0.7.78 (code sweep 18 Dec): FM's table cells are no longer searched for names first. In every run they
            // matched none (FM's names carry colour tags), and each search walked up to 4,000 elements every 2 s
            // while the club page was open (frames of 17-21 ms); the players come from the table's own list.
            var players = DirectRead(now);
            bool ranked = players.Count < 3 || Ranked(players);
            if (!ranked) _next = now;
            string sig = string.Join("|", players.Select(p => p.Name)) + "#" + League.Reads + "#" + Mathf.Round(_lastRect.width) + (ranked ? "" : "#reading");
            if (sig == _sig || !ranked && now - _whose?.At < 0.4f) return;   // our own league's clubs: at once, whole
            _sig = sig;
            if (players.Count < 3) { _root.style.display = DisplayStyle.None; return; }
            Build(players, ranked);
            _root.style.display = DisplayStyle.Flex;
        }
        catch (Exception e) { if (_notes++ < 10) Out.Line("clubsite: " + e.Message); Unmount(); }
    }

    private static void Pin(float now)
    {
        var r = _news.layout;
        if (float.IsNaN(r.width) || r.width < 50 || r.height < 50) return;
        var mine = _root.layout;
        bool drift = float.IsNaN(mine.width) || Mathf.Abs(mine.width - r.width) > 1f || Mathf.Abs(mine.height - r.height) > 1f;
        if (r == _lastRect && !(drift && now >= _repinAt)) return;
        _repinAt = now + 0.25f;
        _lastRect = r;
        _root.style.left = r.x; _root.style.top = r.y; _root.style.width = r.width; _root.style.height = r.height;
        if (_root.hierarchy.parent != null && _host.hierarchy.IndexOf(_root) != _host.hierarchy.childCount - 1) _root.BringToFront();
    }

    private static void Build(List<League.Known> players, bool ranked)
    {
        _body.Clear();
        int nm = League.Measures.Length;

        var top = Row(_body);
        top.style.alignItems = Align.Center;
        top.style.marginBottom = 8;
        var accent = new VisualElement();
        accent.style.width = 3; accent.style.height = 12; accent.style.marginRight = 8;
        accent.style.backgroundColor = Hex(0x9DB9DA);
        top.Add(accent);
        var cap = Lbl(top, "SQUAD DATA", 12, Muted);
        cap.style.letterSpacing = 1.2f;
        cap.style.flexGrow = 1;
        if (!ranked) { Loader.Wait(_body, $"Reading {Guards.InLeague(Array.Find(_whose.Names, x => x != null), false)}\u2026", 220f, false); return; }
        var theirs = Pools.Values.FirstOrDefault(p => !p.Ours) ?? League.Home;
        Lbl(top, $"against {Guards.InLeague(theirs.League, theirs.Ours)}", 11, Muted);

        // Nathan 14:55: a table inside a larger tile is boxed off, with room inside the border.
        var t = new VisualElement();
        Border(t, 1, Hex(0x2B3644));
        Radius(t, 6);
        t.style.overflow = Overflow.Hidden;
        t.style.backgroundColor = Hex(0x141B24);
        _body.Add(t);
        var head = Row(t);
        head.style.height = 26; head.style.alignItems = Align.Center;
        head.style.backgroundColor = Hex(0x1A222D);
        head.style.paddingLeft = 10; head.style.paddingRight = 10;
        // Fixed widths from the panel's width, the same in every row (flex shares let content shift them per row).
        // 0.7.72: the name cell also holds the player hover icon (IconW), so it takes a larger share and SCORE is narrower
        // (its badge is 32 wide): at the 424-wide panel the name keeps ~125 px, as wide as the longest short form needs.
        float avail = (float.IsNaN(_lastRect.width) ? 420f : _lastRect.width) - 28f - 20f - 4f - (42 + 40 + 44);
        // 0.10.8: and the player's picture: the name keeps its 125 where BEST still has 76 (a badge and a short name)
        float nameW = Mathf.Max(110f, Mathf.Floor(Mathf.Max(avail * 0.62f, Mathf.Min(avail - 76f, IconW + 125f)))), bestW = Mathf.Max(76f, Mathf.Floor(avail - nameW));
        H(head, "POS", 42, false); H(head, "PLAYER", nameW, false); H(head, "MINS", 40, true); H(head, "SCORE", 44, true); H(head, "BEST", bestW, false).style.paddingLeft = 10;

        int scored = 0;
        foreach (var k in players)
        {
            float pos = k.Values[nm], mins = k.Values[nm + 1];
            var tpl = float.IsNaN(pos) || float.IsInfinity(pos) ? null : League.For((int)pos);
            bool trusted = mins >= League.MinMinutes;
            var r = Row(t);
            r.style.height = 30; r.style.alignItems = Align.Center;
            r.style.paddingLeft = 10; r.style.paddingRight = 10;
            r.style.borderTopWidth = 1; r.style.borderTopColor = Hex(0x222C38);

            var pc = Cell(r, 42, false);
            var pill = new VisualElement();
            pill.style.width = 38; pill.style.height = 18;
            pill.style.alignItems = Align.Center; pill.style.justifyContent = Justify.Center;
            pill.style.backgroundColor = Family(tpl);
            Radius(pill, 3);
            pc.Add(pill);
            string pn = float.IsNaN(pos) || float.IsInfinity(pos) ? "" : League.PosName((int)pos);
            Lbl(pill, pn != "" ? pn : tpl?.Short ?? "-", 10.5f, Hex(0xF2F5F8), true);

            var score = tpl == null ? null : League.Score(tpl, k.Values, null, Pool(tpl));
            var nc = Cell(r, nameW, false);
            Icon(nc, k, tpl, trusted, score);
            Fill(Lbl(nc, League.ShortForm(k.Name), 12.5f, Text, true));
            Lbl(Cell(r, 40, true), float.IsNaN(mins) || float.IsInfinity(mins) ? "-" : ((int)mins).ToString(), 12, trusted ? Soft : Hex(0x6B7686));

            var sc = Cell(r, 44, true);
            if (score != null && trusted)
            {
                scored++;
                Badge(sc, score.Value.score.ToString(), Band(score.Value.score), Deep, 32, 18, 11.5f);
                var (kk, tt) = (k, tpl);
                Tip.Add(sc, (_, __) => ScoreTip.Of(kk.Name, tt, kk.Values, null, Pool(tt)));
            }
            else Lbl(sc, "-", 12, Muted);

            var so = Cell(r, bestW, false);
            so.style.paddingLeft = 10;
            if (!trusted) Fill(Lbl(so, "Too few mins", 11.5f, Hex(0x6B7686)));
            else if (tpl != null)
            {
                int best = -1, bp = -1;
                for (int i = 0; i < nm; i++)
                {
                    if (tpl.W[i] == 0) continue;
                    var p = League.Pct(tpl, i, k.Values[i], Pool(tpl));
                    if (p != null && (p.Value > bp || (p.Value == bp && tpl.W[i] > tpl.W[best]))) { bp = p.Value; best = i; }
                }
                if (best >= 0)
                {
                    Badge(so, bp.ToString(), Band(bp), Deep, 28, 16, 10.5f);
                    var l = Lbl(so, League.Measures[best].Short, 12, Hex(0xC9D1DB));
                    l.style.marginLeft = 6;
                    Fill(l);
                }
            }
        }
        var note = Lbl(_body, $"Data score: about how many in 100 of the player's position in the league they beat, {League.MinMinutes}+ minutes to be rated.", 11, Muted);
        note.style.marginTop = 8;
        note.style.whiteSpace = WhiteSpace.Normal;
        if (_notes++ < 10) Out.Line($"clubsite: built {players.Count} players ({scored} scored), panel {_lastRect}");
    }

    // Nathan 22:40 (15 Dec, club overview): "Add a player hover on this screen". FM's player hover icon beside each name,
    // as in Key Findings (PlayerIcon: FM's own card, bound under this screen's view). Rows with no FM player keep a spacer
    // so the names line up.
    private static readonly float IconW = FaceSize.RowRoom(FaceSize.Small);
    private static int _iconNotes;
    private static void Icon(VisualElement cell, League.Known k, League.Template tpl, bool trusted, (int score, int counted)? score)
    {
        Il2CppSystem.Object obj = null;
        try { obj = k.Src?.Get(); } catch { }
        VisualElement h = null;
        if (obj != null)
        {
            var kk = k;
            h = PlayerIcon.For(cell, obj, () => ClubTip(kk, tpl, trusted, score), FaceSize.Small, Faces.Id(null, k.Name));
        }
        if (h != null) return;
        if (_iconNotes++ < 2) Out.Line($"clubsite: no hover icon for {k.Name} ({(obj == null ? "no FM player" : "icon not made")})");
        var gap = new VisualElement();
        gap.style.width = IconW; gap.style.flexShrink = 0;
        cell.Add(gap);
    }

    // Outlier's player tip: shown by the icon only if FM's own card can't be.
    private static Tip.Info ClubTip(League.Known k, League.Template tpl, bool trusted, (int score, int counted)? score)
    {
        int nm = League.Measures.Length;
        float pos = k.Values[nm], mins = k.Values[nm + 1];
        var i = new Tip.Info { Title = k.Name, Accent = Family(tpl) };
        string pn = float.IsNaN(pos) || float.IsInfinity(pos) ? "" : League.PosName((int)pos);
        i.Row("Position", pn != "" ? $"{pn} \u00b7 {tpl?.Name}" : tpl?.Name ?? "-");
        i.Row("Minutes", float.IsNaN(mins) || float.IsInfinity(mins) ? "-" : ((int)mins).ToString());
        if (score != null && trusted) i.Row("Data score", $"{score.Value.score} / 100", Band(score.Value.score));
        if (trusted && tpl != null)
            foreach (var mi in KeyMeasures(tpl))
            {
                float v = k.Values[mi];
                if (float.IsNaN(v) || float.IsInfinity(v)) continue;
                var pc = League.Pct(tpl, mi, v, Pool(tpl));
                i.Row(League.Measures[mi].Label, pc != null ? $"{Num(v)}  \u00b7  {Tip.Ord(pc.Value)} percentile" : Num(v), pc != null ? Band(pc.Value) : Text);
            }
        i.Note = trusted ? "Percentiles against " + Guards.PeerPhrase(League.Peers(tpl, Pool(tpl)), tpl?.Short, Pool(tpl).League, Pool(tpl).Ours, League.MinMinutes) : $"Under {League.MinMinutes} minutes: too few to rate";
        return i;
    }

    private static List<League.Known> DirectRead(float now)
    {
        if (_directState == 3) return Direct;
        if (_directState == 0)
        {
            // First choice: the table's own source list (every row, not just the drawn ones).
            var table = FindTable(_first, 0);
            Il2CppSystem.Collections.IList src = null;
            try { src = table?.SourceData; } catch { }
            int count = Fm.N(src);
            if (count > 0)
            {
                for (int i = 0; i < Math.Min(count, 60); i++) { var p = Fm.AsTyped(src[i]); if (p != null) Sources.Enqueue(p); }
                _directState = 2;
                _directSince = now;
                _issued = _answered = 0;
                if (_notes++ < 10) Out.Line($"clubsite: reading {Sources.Count} players from the table's source list (#{table.name})");
                return Direct;
            }
            var tactic = Fm.Context(_first, "tactic", out var where);
            if (tactic == null)
            {
                if (now - _firstSeen < 6f) return Direct; // the table may still be filling
                if (_notes++ < 10) Out.Line($"clubsite: no source list (table {(table == null ? "not found" : "empty")}) and no tactic binding found");
                _directState = 3;
                return Direct;
            }
            _directState = 1;
            _directSince = now;
            _issued = 1; _answered = 0;
            if (_notes++ < 10) Out.Line($"clubsite: reading the squad from tactic.SquadPlayers (bound at {where})");
            Handles.Add(Fm.Request(tactic, "SquadPlayers", v =>
            {
                if (_directState != 1) return;
                _answered++;
                var l = Fm.AsList(v);
                int n = Math.Min(Fm.N(l), 60);
                for (int i = 0; i < n; i++) { var p = Fm.AsTyped(l[i]); if (p != null) Sources.Enqueue(p); }
                _directState = 2;
            }));
            return Direct;
        }
        if (_directState == 1 && now - _directSince > 5f) { _directState = 3; if (_notes++ < 10) Out.Line("clubsite: tactic.SquadPlayers did not answer"); return Direct; }
        if (_answered != _seenAnswers) { _seenAnswers = _answered; _quietSince = now; }
        // A few fields never answer for some players: finish once answers stop for 1 s.
        if (_directState == 2 && Sources.Count == 0 && (_answered >= _issued || now - _quietSince > 1f || now - _directSince > 8f))
        {
            _directState = 3;
            Fm.Release(Handles);
            Direct.RemoveAll(k => string.IsNullOrEmpty(k.Name));
            foreach (var k in Direct) k.Values = League.Trusted(k.Values);   // 0.10.14: no figure where FM left a success rate at 0
            if (_notes++ < 10) Out.Line("clubsite: names " + string.Join(", ", Direct.Select(k => $"{k.Name}[{k.Name.Length}]")));
            if (_notes++ < 10) Out.Line($"clubsite: squad read directly, {Direct.Count} players ({_answered}/{_issued} answers)");
        }
        return _directState == 3 ? Direct : new List<League.Known>();
    }

    private static SI.Bindable.StreamedListView FindTable(VisualElement e, int d)
    {
        if (e == null || d > 30) return null;
        try { var t = e.TryCast<SI.Bindable.StreamedListView>(); if (t != null) return t; } catch { }
        for (int i = 0; i < e.hierarchy.childCount; i++)
        {
            var f = FindTable(e.hierarchy[i], d + 1);
            if (f != null) return f;
        }
        return null;
    }

    private static void DirectIssue()
    {
        var fields = League.Fields;
        for (int k = 0; k < 6 && Sources.Count > 0; k++)
        {
            var src = Sources.Dequeue();
            var row = new float[fields.Length];
            for (int f = 0; f < row.Length; f++) row[f] = float.NaN;
            var kn = new League.Known { Name = "", Values = row, Src = src };
            Direct.Add(kn);
            League.Asks(row, (fi, what) => Ask(src, what, v => { float x = (float)(Fm.Num(v) ?? double.NaN); row[fi] = float.IsNaN(x) ? float.NegativeInfinity : x; }));
            Ask(src, "Name", v => kn.Name = Fm.Text(v?.AsString() ?? ""));
        }
    }

    private static void Ask(SI.Core.TypedValue src, string path, Action<SI.Core.TypedValue> sink)
    {
        _issued++;
        bool done = false;
        try { Handles.Add(Fm.Request(src, path, v => { if (done) return; done = true; _answered++; try { sink(v); } catch { } })); }
        catch { _answered++; }
    }

    private static VisualElement H(VisualElement row, string text, float w, bool right, float grow = 1f)
    {
        var c = Cell(row, w, right, grow);
        var l = Lbl(c, text, 10.5f, Muted);
        l.style.letterSpacing = 0.8f;
        return c;
    }

    private static VisualElement Cell(VisualElement row, float w, bool right, float grow = 1f)
    {
        var c = new VisualElement();
        c.style.flexDirection = FlexDirection.Row;
        c.style.alignItems = Align.Center;
        c.style.justifyContent = right ? Justify.FlexEnd : Justify.FlexStart;
        c.style.overflow = Overflow.Hidden;
        if (w > 0) { c.style.width = w; c.style.flexShrink = 0; } else { c.style.flexGrow = grow; c.style.flexBasis = 0; c.style.minWidth = 40; }
        row.Add(c);
        return c;
    }
}
