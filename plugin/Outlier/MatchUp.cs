using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UIElements;
using static Outlier.KeyFindings;

namespace Outlier;

// Portal > Fixture Schedule, an upcoming match (v1.0 21:9 audit, 19 Dec): FM's team body tile (#FixtureTeamBody, 6x9)
// shows the two team news lists and leaves about 300 of its 722 units empty below them (a played match fills the same
// tile with ratings). Outlier puts a key players match-up there: each side's standout players by data score (weighted
// percentile at the player's best position against the league read's position peers, 300+ minutes), the measure each
// stands out in, and the average score of the side's 11 most-used players.
// Only league teams have data (the league read covers the human's division): a side outside it says so, and with
// neither side known nothing is added. Shown only while FM shows no ratings and no key events (an upcoming match), in
// the room FM leaves: as many rows as fit, none if fewer than three would.
internal static class MatchUp
{
    private const string RootName = "olr-matchup";
    // Room around the box: FM's team news text starts 24.3 in from the tile's edge (padding extra-extra-large).
    private const float Top = 12f, Bottom = 12f, Side = 24.3f;
    // Inside the box, everything but the rows: borders 2, padding 10 + 10, title 16 + 8, team header 20 + 4.
    private const float Fixed = 70f, RowAim = 34f, RowMin = 28f, RowMax = 40f;
    private const int MaxRows = 8;

    private static VisualElement _tile, _sw, _has, _ratings, _events, _root;
    private static TextElement _home, _away;
    private static string _sig, _hn, _an;
    private static List<League.Known> _homeP, _awayP;   // the league read's players for the names last seen
    private static int _teamsRead = -1;
    private static float _next, _at;
    private static uint _ver;
    private static int _reads = -1, _notes;

    private static readonly Regex Tag = new("<[^>]*>");
    private static readonly Regex Colour = new("<color=\"?#([0-9A-Fa-f]{6})");

    private static void Note(string s) { if (_notes++ < 12) Out.Line("matchup: " + s); }

    // From the census walk: an element named FixtureTeamBody (FM's grid tile on the Fixture Schedule).
    public static void Notice(VisualElement tile)
    {
        if (_tile != null && _tile.Pointer == tile.Pointer) return;
        var has = tile.Q("HasData", (string)null);
        var sw = has?.hierarchy.parent;
        if (sw == null || sw.name != "BindableSwitchElement_Fixture") return;
        Unmount();
        _tile = tile; _has = has; _sw = sw;
        _ratings = has.Q("PlayerRatingsVisible", (string)null);
        _events = has.Q("KeyEventsVisible", (string)null);
        _home = has.Q("HomeTeamName", (string)null)?.TryCast<TextElement>();
        _away = has.Q("AwayTeamName", (string)null)?.TryCast<TextElement>();
        _root = new VisualElement { name = RootName };
        _root.style.display = DisplayStyle.None;
        _root.style.flexShrink = 0;
        has.hierarchy.Add(_root);
        _sig = null; _ver = 0; _next = 0; _reads = -1;
        Note($"panel added under the team news (team names {(_home != null && _away != null ? "found" : "MISSING")}, ratings switch {(_ratings != null ? "found" : "MISSING")}, events switch {(_events != null ? "found" : "MISSING")})");
    }

    private static void Unmount()
    {
        try { _root?.RemoveFromHierarchy(); } catch { }
        _tile = _sw = _has = _ratings = _events = _root = null;
        _home = _away = null;
        _sig = _hn = _an = null; _homeP = _awayP = null; _teamsRead = -1;
    }

    public static void Tick(float now)
    {
        if (_root == null || now < _next) return;
        _next = now + 0.25f;
        try
        {
            if (_tile.panel == null || _has.panel == null) { Unmount(); return; }
            // nothing on the tile's screen changed and no new league read: the last look still holds (2 s at most)
            uint ver = Ui.Ver(_has);
            if (ver != 0 && ver == _ver && League.Reads == _reads && now - _at < 2f) return;
            _reads = League.Reads; _at = now;
            Look();
            _ver = Ui.Ver(_has);   // after Outlier's own changes, so they don't count as FM's
        }
        catch (Exception e) { Note("stopped: " + e.Message); Unmount(); }
    }

    private static bool Shown(VisualElement e) => e != null && e.resolvedStyle.display != DisplayStyle.None;

    private static void Look()
    {
        // an upcoming match: FM shows neither the ratings nor the key events
        if (!Shown(_has) || Shown(_ratings) || Shown(_events) || !League.Ready) { Hide(); return; }
        string hn = TeamName(_home, out var hc), an = TeamName(_away, out var ac);
        if (hn.Length == 0 || an.Length == 0) { Hide(); return; }
        float room = Room();
        if (float.IsNaN(room)) return;   // not laid out yet: the next look
        // matched to the league's teams again only when the names or the league read change
        if (hn != _hn || an != _an || League.Reads != _teamsRead)
        {
            _hn = hn; _an = an; _teamsRead = League.Reads;
            _homeP = League.TeamPlayers(hn); _awayP = League.TeamPlayers(an);
        }
        var home = _homeP;
        var away = _awayP;
        float boxH = room - Top - Bottom;
        int rows = RowsFor(boxH);
        if (home == null && away == null || rows == 0)
        {
            Hide();
            string why = $"{hn}|{an}|{rows}";
            if (why != _sig) { _sig = why; Note(rows == 0 ? $"{hn} v {an}: only {room:0} units free under FM's team news, too few for the match-up" : $"{hn} v {an}: neither team is in the league read ({League.ByTeam.Count} teams)"); }
            return;
        }
        string sig = $"{hn}|{an}|{League.Reads}|{rows}|{Mathf.Round(boxH)}";
        if (sig != _sig)
        {
            _sig = sig;
            Build(hn, hc, home, an, ac, away, rows, boxH);
            Note($"{hn} v {an}: {rows} rows a side in {boxH:0} units ({(home != null ? home.Count + " players" : "no data")} / {(away != null ? away.Count + " players" : "no data")})");
        }
        _root.style.display = DisplayStyle.Flex;
    }

    private static void Hide()
    {
        if (_root.resolvedStyle.display != DisplayStyle.None) _root.style.display = DisplayStyle.None;
    }

    // The team's name as FM's card shows it (tags off) and the colour FM gives it there (the human's team stands out);
    // a colour too dark for Outlier's box falls back to the text colour.
    private static string TeamName(TextElement t, out Color col)
    {
        col = Text;
        string raw = t?.text ?? "";
        var m = Colour.Match(raw);
        if (m.Success && uint.TryParse(m.Groups[1].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var rgb))
        {
            var c = Hex(rgb);
            if (0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b >= 0.35f) col = c;
        }
        return Fm.Text(Tag.Replace(raw, "")).Trim();
    }

    // Units free in the tile below FM's own content (hidden parts are laid out as 0 x 0 at the top, so they don't count).
    private static float Room()
    {
        var sl = _sw.layout;
        if (float.IsNaN(sl.height) || sl.height < 100f) return float.NaN;
        var rs = _sw.resolvedStyle;
        float inner = sl.height - rs.borderTopWidth - rs.borderBottomWidth;
        float bottom = 0f;
        var h = _has.hierarchy;
        int n = h.childCount;
        for (int i = 0; i < n; i++)
        {
            var c = h[i];
            if (c == null || c.Pointer == _root.Pointer) continue;
            var l = c.layout;
            if (!float.IsNaN(l.yMax) && l.yMax > bottom) bottom = l.yMax;
        }
        return inner - bottom;
    }

    // Rows a side: about 34 units each, 3 to 8, each at least 28 (two lines of text).
    private static int RowsFor(float boxH)
    {
        float space = boxH - Fixed;
        if (space <= 0f) return 0;
        int n = Mathf.Clamp(Mathf.RoundToInt(space / RowAim), 0, MaxRows);
        return n >= 3 && space / n >= RowMin ? n : 0;
    }

    private sealed class Pick
    {
        public League.Known K;
        public League.Template Tpl;
        public string Pos;
        public int Score;
        public float Mins;
    }

    // A team's rated players (300+ minutes, a position and a data score), best first.
    private static List<Pick> Rank(List<League.Known> players)
    {
        int nm = League.Measures.Length;
        var list = new List<Pick>();
        foreach (var k in players)
        {
            float pos = k.Values[nm], mins = k.Values[nm + 1];
            if (float.IsNaN(pos) || float.IsInfinity(pos) || float.IsNaN(mins) || float.IsInfinity(mins) || mins < League.MinMinutes) continue;
            var tpl = League.For((int)pos);
            if (tpl == null) continue;
            var s = League.Score(tpl, k.Values);
            if (s == null) continue;
            list.Add(new Pick { K = k, Tpl = tpl, Pos = League.PosName((int)pos), Score = s.Value.score, Mins = mins });
        }
        return list.OrderByDescending(p => p.Score).ThenByDescending(p => p.Mins).ToList();
    }

    // The average data score of the team's 11 most-used players, if at least 8 of them are rated.
    private static int? Xi(List<League.Known> players)
    {
        int nm = League.Measures.Length;
        var used = players.Where(k => { float m = k.Values[nm + 1]; return !float.IsNaN(m) && !float.IsInfinity(m) && m > 0; })
                          .OrderByDescending(k => k.Values[nm + 1]).Take(11);
        var scores = new List<int>();
        foreach (var k in used)
        {
            float pos = k.Values[nm], mins = k.Values[nm + 1];
            if (mins < League.MinMinutes || float.IsNaN(pos) || float.IsInfinity(pos)) continue;
            var tpl = League.For((int)pos);
            if (tpl == null) continue;
            var s = League.Score(tpl, k.Values);
            if (s != null) scores.Add(s.Value.score);
        }
        return scores.Count >= 8 ? (int)Math.Round(scores.Average()) : null;
    }

    // The measure the player stands out in: his best percentile among those his position weighs (ties: the weightier).
    private static (int Measure, int Pct) Best(Pick p)
    {
        int best = -1, bp = -1;
        for (int i = 0; i < League.Measures.Length; i++)
        {
            if (p.Tpl.W[i] == 0) continue;
            var pc = League.Pct(p.Tpl, i, p.K.Values[i]);
            if (pc != null && (pc.Value > bp || pc.Value == bp && p.Tpl.W[i] > p.Tpl.W[best])) { bp = pc.Value; best = i; }
        }
        return (best, bp);
    }

    private static void Build(string hn, Color hc, List<League.Known> home, string an, Color ac, List<League.Known> away, int rows, float boxH)
    {
        _root.Clear();
        var b = _root;
        b.style.marginTop = Top; b.style.marginLeft = Side; b.style.marginRight = Side; b.style.marginBottom = 0;
        // Nathan 14:55 (13 Dec): a table inside a larger tile is boxed off, with room inside the border
        Border(b, 1, Hex(0x2B3644));
        Radius(b, 6);
        b.style.backgroundColor = Hex(0x141B24);
        b.style.paddingLeft = 12; b.style.paddingRight = 12; b.style.paddingTop = 10; b.style.paddingBottom = 10;
        b.style.overflow = Overflow.Hidden;

        var top = Row(b);
        top.style.height = 16; top.style.marginBottom = 8; top.style.alignItems = Align.Center; top.style.flexShrink = 0;
        var accent = new VisualElement();
        accent.style.width = 3; accent.style.height = 12; accent.style.marginRight = 8;
        accent.style.backgroundColor = Hex(0x9DB9DA);
        top.Add(accent);
        var cap = Lbl(top, "KEY PLAYERS", 12, Muted);
        cap.style.letterSpacing = 1.2f;
        cap.style.flexGrow = 1;
        Clip(Lbl(top, $"data score vs {League.Scope} peers", 11, Muted));

        // rows share the box's height, at most 40 units each (the box then ends higher: a tile with no team news has room
        // for more rows than are worth reading)
        float rowH = Mathf.Min(RowMax, (boxH - Fixed) / rows);
        b.style.height = Fixed + rows * rowH;
        var cols = Row(b);
        cols.style.flexGrow = 1;
        Team(cols, hn, hc, home, rows, rowH);
        var gap = new VisualElement();
        gap.style.width = 14; gap.style.flexShrink = 0;
        cols.Add(gap);
        Team(cols, an, ac, away, rows, rowH);
    }

    private static void Team(VisualElement cols, string name, Color col, List<League.Known> players, int rows, float rowH)
    {
        var c = new VisualElement();
        c.style.flexGrow = 1; c.style.flexBasis = 0; c.style.minWidth = 0;
        cols.Add(c);
        var head = Row(c);
        head.style.height = 20; head.style.marginBottom = 4; head.style.alignItems = Align.Center; head.style.flexShrink = 0;
        head.style.borderBottomWidth = 1; head.style.borderBottomColor = Hex(0x222C38);
        Fill(Lbl(head, name.ToUpperInvariant(), 11.5f, col, true));
        if (players == null)
        {
            var l = Lbl(c, $"Not in {(League.Competition.Length > 0 ? League.Competition : "the league")}: no league data for this side.", 11.5f, Muted);
            l.style.marginTop = 8;
            l.style.whiteSpace = WhiteSpace.Normal;
            return;
        }
        var xi = Xi(players);
        if (xi != null)
        {
            var xl = Lbl(head, "XI", 10.5f, Muted);
            xl.style.marginLeft = 6; xl.style.marginRight = 5;
            Badge(head, xi.Value.ToString(), Band(xi.Value), Deep, 28, 16, 10.5f);
        }
        var ranked = Rank(players);
        if (ranked.Count == 0)
        {
            var l = Lbl(c, $"No player has {League.MinMinutes}+ league minutes yet.", 11.5f, Muted);
            l.style.marginTop = 8;
            l.style.whiteSpace = WhiteSpace.Normal;
            return;
        }
        for (int i = 0; i < rows && i < ranked.Count; i++)
        {
            var p = ranked[i];
            var r = Row(c);
            r.style.height = rowH; r.style.flexShrink = 0; r.style.alignItems = Align.Center;
            if (i > 0) { r.style.borderTopWidth = 1; r.style.borderTopColor = Hex(0x1C2530); }

            var pill = new VisualElement();
            pill.style.width = 34; pill.style.height = 18; pill.style.flexShrink = 0; pill.style.marginRight = 8;
            pill.style.alignItems = Align.Center; pill.style.justifyContent = Justify.Center;
            pill.style.backgroundColor = Family(p.Tpl);
            Radius(pill, 3);
            r.Add(pill);
            Lbl(pill, p.Pos.Length > 0 ? p.Pos : p.Tpl.Short, 10f, Hex(0xF2F5F8), true);

            var mid = new VisualElement();
            mid.style.flexGrow = 1; mid.style.flexBasis = 0; mid.style.minWidth = 0;
            mid.style.overflow = Overflow.Hidden; mid.style.justifyContent = Justify.Center;
            r.Add(mid);
            Clip(Lbl(mid, League.ShortForm(p.K.Name), 12f, Text, true));
            var (m, pct) = Best(p);
            if (m >= 0)
            {
                var sub = Lbl(mid, $"{League.Measures[m].Label} {Tip.Ord(pct)}", 10.5f, Soft);
                sub.style.marginTop = 1;
                Clip(sub);
            }
            var sc = new VisualElement();
            sc.style.width = 30; sc.style.flexShrink = 0; sc.style.marginLeft = 6;
            sc.style.alignItems = Align.FlexEnd; sc.style.justifyContent = Justify.Center;
            r.Add(sc);
            Badge(sc, p.Score.ToString(), Band(p.Score), Deep, 30, 18, 11f);
        }
    }
}
