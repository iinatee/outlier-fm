using System;
using System.Collections.Generic;
using System.Diagnostics;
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
// The panel's elements are made once per visit to the screen, a part a frame while it is hidden (made in one go they
// cost a frame of several ms: 0.7.82 review; the box and both headers in one frame took 6.4 ms in game, 0.7.83 makes
// them a part a frame), then only refilled when the match, the league read or FM's team news changes.
// 0.7.83 (0.7.82 in game, 19 Dec: a player FM's team news had out injured was listed): players FM's team news has out
// of the match (injured, suspended, unregistered or ineligible, away with the national team; FM's row icon says which)
// are left out; a doubtful one stays, as FM's own row above says. Each team's news is matched to that team's players
// only, by the exact name in the row's link (dump v1tn1: a section a team, its header naming the team).
internal static class MatchUp
{
    private const string RootName = "olr-matchup";
    // Room around the box: FM's team news text starts 24.3 in from the tile's edge (padding extra-extra-large).
    private const float Top = 12f, Bottom = 12f, Side = 24.3f;
    // Inside the box, everything but the rows: borders 2, padding 10 + 10, title 16 + 8, team header 20 + 4.
    // A row holds a name (11.5 px, a 17.6-unit line) over a measure (10 px, 15.3): 34 units at least.
    private const float Fixed = 70f, RowAim = 36f, RowMin = 34f, RowMax = 42f;
    private const int MaxRows = 8, MinRows = 3;

    private sealed class RowUi
    {
        public VisualElement Row, Pill, Who, Best, Badge;
        public League.Known Shown;   // whose picture and hover icon Who holds
        public Label Pos, Name, Measure, Pct, Score;
    }

    private sealed class SideUi
    {
        public VisualElement Col, XiBadge;
        public Label Title, XiTag, XiNum, Msg;
        public readonly List<RowUi> Rows = new();
    }

    private sealed class Pick
    {
        public League.Known K;
        public League.Template Tpl;
        public string Pos;
        public int Score;
        public float Mins;
    }

    private static VisualElement _tile, _sw, _has, _ratings, _events, _root, _rejected;
    private static TextElement _home, _away;
    private static Label _scope;
    // 0.7.85 (0.7.84 run, Bayern München v Roda: 'RODA JC KERKRADE · CONTI…' and '… data score vs Ere…'): the line at the top
    // and a continued column's title are each picked from texts longest first, the first that fits its label once laid
    // out (FitStep), looked at in the frames after a fill (_fitLooks) until it fits or the shortest shows
    private static string[] _scopeLadder, _moreLadder;
    private static int _scopeStep, _moreStep, _fitLooks, _fitNotes, _fitFrame = -1;
    private static readonly SideUi[] Sides = new SideUi[2];
    private static string _hn, _an, _rawH, _rawA, _nameH, _nameA;
    private static Color _colH, _colA;
    private static uint _rgbH, _rgbA;   // FM's colour for each name (0: none, the text colour)
    // what the panel last showed and how it was sized, kept as plain fields (compared each look without making strings)
    private static bool _shown, _filled, _sized;
    private static string _fillH, _fillA, _whyH, _whyA;
    private static int _fillReads, _fillRows, _sizeRows, _whyReads, _whyFit, _whyListed;
    private static uint _fillRgbH, _fillRgbA;
    private static float _sizeRowH, _rejectedAt;
    // FM's parts of #HasData (held: read each look without new wrappers) and what lies under them (their bottom margins,
    // the switch's and #HasData's bottom border and padding), read once a visit: FM's styles there don't change
    private static readonly List<VisualElement> Kids = new();
    private static float[] _kidMargin;
    private static float _inset = float.NaN;
    private static List<League.Known> _homeP, _awayP;
    private static List<Pick> _rankH, _rankA;
    private static int? _xiH, _xiA;
    private static int _teamsRead = -1, _reads = -1, _notes, _failNotes, _fails, _mounts;
    private static uint _ver;
    private static float _next, _lookAt, _checkAt;
    // FM's team news (#TeamNewsVisible) and the players it has out of the match, a set of names for each side (names, not
    // the league read's player objects: a league re-read makes new ones). Read when the fixture or the league read
    // changes, then on each look for 1.5 s (FM binds the news a frame or more after the names) at most every 0.1 s, then
    // at most every 0.5 s while the screen changes.
    // 0.7.84: a read that differs from what is shown is used only once the next read, 0.1 s or more later, finds the
    // same (LastH/LastA: the previous read): FM binds a fixture card it made again for another fixture over more than
    // one frame, and a read between those frames mixed two fixtures' news (19 Dec: Bayern's out Pinaev with Groningen's
    // out Ghorbani). After a fixture change the panel waits for two reads that agree (or 0.5 s) before it shows.
    private static VisualElement _news;
    private static readonly HashSet<string> OutH = new(StringComparer.OrdinalIgnoreCase), OutA = new(StringComparer.OrdinalIgnoreCase),
        FoundH = new(StringComparer.OrdinalIgnoreCase), FoundA = new(StringComparer.OrdinalIgnoreCase),
        LastH = new(StringComparer.OrdinalIgnoreCase), LastA = new(StringComparer.OrdinalIgnoreCase);
    private static bool _haveLast, _newsSettled;
    // _else*: reads of another match's news; _blank*: reads with no team heading (fourth review: each its own budget)
    private static int _agree, _holds, _holdNotes, _elseHolds, _elseNotes, _blankHolds, _blankNotes;
    private static float _fixtureAt;
    private static List<Pick> _showH, _showA;
    private static int _outVer, _fillOut = -1, _showOut = -1, _showRanks = -1, _ranks, _newsNotes, _newsLines, _scanFails;
    private static uint _newsVer;
    private static float _newsUntil, _newsAt;
    private static string _missed;
    // the panel's first parts, one a frame: the box with its title row, then each team's header (0.7.83)
    private static int _part, _rowsMade, _builtNotes;
    private static VisualElement _cols;
    private static readonly double[] PartMs = new double[3];
    // 0.7.84 (F3: the first parts took 3.61 and 2.66 ms in the 19 Dec run, the same part for the other side 0.14): the
    // game's and .NET's collections during each part, to tell a collection from a first-use cost in the next run's line
    private static readonly int[] PartGc = new int[3], PartNetGc = new int[3];
    private static int GameGc() { try { return Il2CppSystem.GC.CollectionCount(0); } catch { return -1; } }
    private static double _rowMs, _rowMs1;

    private static readonly Regex Tag = new("<[^>]*>");
    private static readonly Regex Colour = new("<color=\"?#([0-9A-Fa-f]{6})");
    // FM's names in its texts are links: <link="0"><style="Norml">Mauricio Reyna</style></link>
    private static readonly Regex Link = new("<link[^>]*>(.*?)</link>", RegexOptions.Singleline);

    private static void Note(string s) { if (_notes++ < 16) Out.Line("matchup: " + s); }
    // the team news lines have their own budget (Note's is shared by every other kind of line)
    private static void NewsNote(string s) { if (_newsLines++ < 16) Out.Line("matchup: " + s); }

    // From the census walk: an element named FixtureTeamBody (FM's grid tile on the Fixture Schedule).
    public static void Notice(VisualElement tile)
    {
        if (_tile != null && _tile.Pointer == tile.Pointer) return;
        // a tile turned down is looked at again after 10 s (FM might not have made its parts yet)
        if (_rejected != null && _rejected.Pointer == tile.Pointer && Time.realtimeSinceStartup - _rejectedAt < 10f) return;
        if (_fails >= 3) return;   // stopped for the session (logged)
        var has = tile.Q("HasData", (string)null);
        var sw = has?.hierarchy.parent;
        if (sw == null || sw.name != "BindableSwitchElement_Fixture") return;
        var ratings = has.Q("PlayerRatingsVisible", (string)null);
        var events = has.Q("KeyEventsVisible", (string)null);
        var home = has.Q("HomeTeamName", (string)null)?.TryCast<TextElement>();
        var away = has.Q("AwayTeamName", (string)null)?.TryCast<TextElement>();
        // without it nobody is left out (the panel still shows: the team news is FM's own, right above)
        var news = has.Q("TeamNewsVisible", (string)null);
        if (ratings == null || events == null || home == null || away == null)
        {
            // without the ratings and key events switches a played match can't be told from an upcoming one: nothing added
            _rejected = tile;   // held: its address can't be reused while it is remembered
            _rejectedAt = Time.realtimeSinceStartup;
            Note($"FM's team body is not as expected (ratings {ratings != null}, key events {events != null}, team names {home != null && away != null}): no match-up");
            return;
        }
        Unmount();
        _tile = tile; _has = has; _sw = sw; _ratings = ratings; _events = events; _home = home; _away = away; _news = news;
        if (news == null && _newsNotes++ < 1) Note("FM's team news (#TeamNewsVisible) not found: no player is left out");
        var hh = has.hierarchy;
        for (int i = 0; i < hh.childCount; i++) { var c = hh[i]; if (c != null) Kids.Add(c); }
        _root = new VisualElement { name = RootName };
        _root.style.display = DisplayStyle.None;
        _root.style.flexShrink = 0;
        hh.Add(_root);
        if (_mounts++ < 3) Note($"panel added under the team news ({Kids.Count} parts of FM's above it)");
    }

    private static void Unmount()
    {
        try { _root?.RemoveFromHierarchy(); } catch { }
        _tile = _sw = _has = _ratings = _events = _root = null;
        _home = _away = null;
        _scope = null;
        Sides[0] = Sides[1] = null;
        _part = 0; _cols = null; _rowsMade = 0; _rowMs = _rowMs1 = 0;
        _news = null; OutH.Clear(); OutA.Clear(); FoundH.Clear(); FoundA.Clear(); LastH.Clear(); LastA.Clear(); _haveLast = _newsSettled = false; _agree = _holds = _elseHolds = _blankHolds = 0; _fixtureAt = 0f; _missed = null;
        _showH = _showA = null; _fillOut = _showOut = _showRanks = -1;
        _newsVer = 0; _newsUntil = _newsAt = 0f;
        _hn = _an = _rawH = _rawA = _nameH = _nameA = _fillH = _fillA = _whyH = _whyA = null;
        _rgbH = _rgbA = 0;
        _shown = _filled = _sized = false;
        Kids.Clear(); _kidMargin = null; _inset = float.NaN;
        _homeP = _awayP = null; _rankH = _rankA = null; _xiH = _xiA = null;
        _teamsRead = _reads = -1;
        _ver = 0;
    }

    private static void Fail(Exception e)
    {
        _fails++;
        if (_failNotes++ < 3) Out.Line($"matchup: stopped: {e.Message}{(_fails >= 3 ? " (3 errors: no match-up for the rest of this session)" : "")}");
        Unmount();
    }

    public static void Tick(float now)
    {
        if (_root == null) return;
        try
        {
            uint ver = Ui.Ver(_has);
            // gone with its screen (a detached element's version reads 0), or FM rebuilt the tile's insides
            if (ver == 0 || now >= _checkAt)
            {
                _checkAt = now + 2f;
                // (FM changing #HasData's own parts or the elements read here, never seen, starts the panel again at the
                // next census walk: Unmount forgets the tile)
                if (_tile.panel == null || _has.panel == null || _root.hierarchy.parent == null || _has.hierarchy.childCount != Kids.Count + 1
                    || _ratings.panel == null || _events.panel == null || _home.panel == null || _away.panel == null
                    || _news != null && _news.panel == null) { Unmount(); return; }
            }
            if (!Made()) { MakeSome(); return; }
            // looked at again when anything on the screen changed (each frame, so a played match's ratings never show
            // under the panel for more than a frame), when the league read changes, and every 2 s
            // 0.7.83 (second review): and every 0.1 s while FM's team news may still change after a fixture change (a news
            // bound a frame after the fixture's names came within the 0.1 s gap, and a still screen made the next look 2 s
            // later: the previous fixture's outs for up to 2 s)
            bool due = ver == 0 ? now >= _next : ver != _ver || League.Reads != _reads || now - _lookAt >= 2f
                       || _news != null && now < _newsUntil && now - _newsAt >= 0.1f || _fitLooks > 0 && _shown;   // code review: fit looks only while shown
            if (!due) return;
            _next = now + 0.25f; _lookAt = now; _reads = League.Reads;
            Look(now, ver);
            _ver = Ui.Ver(_has);   // after Outlier's own changes, so they don't count as FM's
        }
        catch (Exception e) { Fail(e); }
    }

    private static bool Made() => _part >= 3 && Sides[1] != null && Sides[1].Rows.Count >= MaxRows;

    // The panel's elements, a part a frame: the box with its title row, each team's header, then one row a frame (about
    // 1 ms in game: some 250 calls into the game at about 4 us each), the sides in turn. The first build's times are
    // logged once a session (which part costs what, in game).
    private static void MakeSome()
    {
        long t0 = Stopwatch.GetTimestamp();
        if (_part < 3)
        {
            int g0 = GameGc(), n0 = GC.CollectionCount(0);
            if (_part == 0) Shell();
            else if (_part == 1) Sides[0] = MakeSide(_cols);
            else
            {
                var gap = new VisualElement();
                gap.style.width = 14; gap.style.flexShrink = 0;
                _cols.Add(gap);
                Sides[1] = MakeSide(_cols);
            }
            int g1 = GameGc();
            PartGc[_part] = g0 < 0 || g1 < 0 ? -1 : g1 - g0;
            PartNetGc[_part] = GC.CollectionCount(0) - n0;
            PartMs[_part++] = Ms(t0);
            return;
        }
        var s = Sides[0].Rows.Count <= Sides[1].Rows.Count ? Sides[0] : Sides[1];
        if (s.Rows.Count < MaxRows) s.Rows.Add(MakeRow(s));
        double ms = Ms(t0);
        if (_rowsMade++ == 0) _rowMs1 = ms; else _rowMs += ms;
        if (Made() && _builtNotes++ < 1)
            Note($"made in parts of {PartMs[0]:0.00} / {PartMs[1]:0.00} / {PartMs[2]:0.00} ms (game GC +{PartGc[0]}/+{PartGc[1]}/+{PartGc[2]}, .NET GC +{PartNetGc[0]}/+{PartNetGc[1]}/+{PartNetGc[2]}), then rows of {_rowMs1:0.00} ms (the first) and {_rowMs / Math.Max(1, _rowsMade - 1):0.00} ms (the rest, on average)");
    }

    private static double Ms(long t0) => (Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency;

    private static void Shell()
    {
        var b = _root;
        var st = b.style;
        st.marginTop = Top; st.marginLeft = Side; st.marginRight = Side; st.marginBottom = 0;
        // The owner 14:55 (13 Dec): a table inside a larger tile is boxed off, with room inside the border
        Border(b, 1, Hex(Olr.Rule));
        Radius(b, 6);
        st.backgroundColor = Hex(Olr.Well);
        st.paddingLeft = 12; st.paddingRight = 12; st.paddingTop = 10; st.paddingBottom = 10;
        st.overflow = Overflow.Hidden;

        var top = Row(b);
        var ts = top.style;
        ts.height = 16; ts.marginBottom = 8; ts.alignItems = Align.Center; ts.flexShrink = 0;
        var accent = new VisualElement();
        var acs = accent.style;
        acs.width = 3; acs.height = 12; acs.marginRight = 8; acs.flexShrink = 0;
        acs.backgroundColor = Hex(Olr.Accent);
        top.Add(accent);
        var cap = HeadLbl(top, "KEY PLAYERS");
        var cs = cap.style;
        cs.flexShrink = 0; cs.marginRight = 10;
        var gap0 = new VisualElement();
        gap0.style.flexGrow = 1;
        top.Add(gap0);
        _scope = Lbl(top, "", 11, Muted);
        Clip(_scope);

        // the two teams' columns, filled at the next two frames
        _cols = Row(b);
        _cols.style.flexGrow = 1;
    }

    private static SideUi MakeSide(VisualElement cols)
    {
        var s = new SideUi { Col = new VisualElement() };
        var st = s.Col.style;
        st.flexGrow = 1; st.flexBasis = 0; st.minWidth = 0;
        cols.Add(s.Col);
        var head = Row(s.Col);
        var hs = head.style;
        hs.height = 20; hs.marginBottom = 4; hs.alignItems = Align.Center; hs.flexShrink = 0;
        hs.borderBottomWidth = 1; hs.borderBottomColor = Hex(Olr.Lifted);
        s.Title = Lbl(head, "", 11.5f, Text, true);
        Fill(s.Title);
        s.XiTag = Lbl(head, "XI", 10.5f, Muted);
        var xs = s.XiTag.style;
        xs.marginLeft = 6; xs.marginRight = 5; xs.flexShrink = 0;
        s.XiBadge = Box(head, 28, 16, out s.XiNum, 10.5f);
        s.Msg = Lbl(s.Col, "", 11.5f, Muted);
        var ms = s.Msg.style;
        ms.marginTop = 8; ms.whiteSpace = WhiteSpace.Normal; ms.display = DisplayStyle.None;
        return s;
    }

    // A filled box with one centred bold number (KeyFindings.Badge, but kept to be refilled).
    private static VisualElement Box(VisualElement parent, float w, float h, out Label text, float size)
    {
        var b = new VisualElement();
        var st = b.style;
        st.width = w; st.height = h; st.flexShrink = 0;
        st.alignItems = Align.Center; st.justifyContent = Justify.Center;
        Radius(b, 4);
        parent.Add(b);
        text = Lbl(b, "", size, Deep, true);
        text.style.unityTextAlign = TextAnchor.MiddleCenter;
        return b;
    }

    // 16:9: what a row leaves for his name and his best figure beside the position, the face and the score; and the letters his name fits in there
    internal static float MidRoom(float row) => row > 100f ? row - 34f - 44f - 30f : 84f;
    internal static float Letters(string name, float room) { float z = 11.5f; while (z > 9.5f && Sheet.Wide(name, z, true) + 2f > room) z -= 0.5f; return z; }

    private static RowUi MakeRow(SideUi s)
    {
        var r = new RowUi { Row = Row(s.Col) };
        var st = r.Row.style;
        st.height = RowAim; st.flexShrink = 0; st.alignItems = Align.Center; st.display = DisplayStyle.None;
        if (s.Rows.Count > 0) { st.borderTopWidth = 1; st.borderTopColor = Hex(Olr.Bar); }

        r.Pill = new VisualElement();
        var ps = r.Pill.style;
        ps.width = RailFold.On ? 29 : 34; ps.height = 18; ps.flexShrink = 0; ps.marginRight = RailFold.On ? 5 : 8;      // 16:9: "N. Gonzál..." and "Prog. p..." beside them
        ps.alignItems = Align.Center; ps.justifyContent = Justify.Center;
        Radius(r.Pill, 4);
        r.Row.Add(r.Pill);
        r.Pos = Lbl(r.Pill, "", 10f, Hex(Olr.White), true);

        r.Who = Row(r.Row);
        r.Who.style.alignItems = Align.Center; r.Who.style.flexShrink = 0;

        var mid = new VisualElement();
        var mst = mid.style;
        mst.flexGrow = 1; mst.flexBasis = 0; mst.minWidth = 0; mst.overflow = Overflow.Hidden; mst.justifyContent = Justify.Center;
        r.Row.Add(mid);
        r.Name = Lbl(mid, "", 11.5f, Text, true);
        Clip(r.Name);
        r.Best = Row(mid);
        r.Best.style.alignItems = Align.Center;
        r.Measure = Lbl(r.Best, "", 10f, Soft);
        Clip(r.Measure);
        // the percentile has its own label, so a long measure name is cut before it is
        r.Pct = Lbl(r.Best, "", 10f, Soft, true);
        var pcs = r.Pct.style;
        pcs.marginLeft = 4; pcs.flexShrink = 0;

        var sc = new VisualElement();
        var ss = sc.style;
        float mark = RailFold.On ? 26 : 30; ss.width = mark; ss.flexShrink = 0; ss.marginLeft = RailFold.On ? 4 : 6; ss.alignItems = Align.FlexEnd; ss.justifyContent = Justify.Center;
        r.Row.Add(sc);
        r.Badge = Box(sc, mark, 18, out r.Score, 11f);
        return r;
    }

    // displayed, it and every parent (a flag Unity keeps; no style object made per read)
    private static bool Shown(VisualElement e) => e != null && e.areAncestorsAndSelfDisplayed;

    private static void Look(float now, uint ver)
    {
        // an upcoming match: FM shows neither the ratings nor the key events
        if (!Shown(_has) || Shown(_ratings) || Shown(_events) || !League.Ready) { Hide(); return; }
        string hn = Name(_home, ref _rawH, ref _nameH, ref _colH, ref _rgbH), an = Name(_away, ref _rawA, ref _nameA, ref _colA, ref _rgbA);
        Color hc = _colH, ac = _colA;
        if (hn.Length == 0 || an.Length == 0) { Hide(); return; }
        float room = Room();
        if (float.IsNaN(room)) { Hide(); return; }   // the tile can't be measured (not laid out yet): the next look
        // matched to the league's teams, ranked and averaged again only when the names or the league read change
        bool fixture = hn != _hn || an != _an, reread = League.Reads != _teamsRead;
        if (fixture || reread)
        {
            _hn = hn; _an = an; _teamsRead = League.Reads;
            _homeP = League.TeamPlayers(hn); _awayP = League.TeamPlayers(an);
            _rankH = _homeP == null ? null : Rank(_homeP); _rankA = _awayP == null ? null : Rank(_awayP);
            _ranks++;
        }
        // who FM's team news has out of this match, read while it may change (see _news)
        if (fixture)
        {
            _newsUntil = now + 1.5f;
            // names read for another fixture are let go at once (0.7.84: before the read, which a new fixture's outs now
            // pass only when a second read agrees)
            _haveLast = false; _agree = _holds = _elseHolds = _blankHolds = 0;
            _fixtureAt = now;
            _newsSettled = _news == null;
            if (OutH.Count + OutA.Count > 0) { OutH.Clear(); OutA.Clear(); _outVer++; }
        }
        if (_news != null && (fixture || reread || now < _newsUntil && now - _newsAt >= 0.1f || ver != _newsVer && now - _newsAt >= 0.5f))
        {
            _newsVer = ver; _newsAt = now;
            // 0.7.83 (second review): an error here leaves the match-up on (it stopped it, three times for the session)
            try { ScanNews(hn, an, now); }
            catch (Exception e)
            {
                if (_scanFails++ < 3) NewsNote($"{hn} v {an}: FM's team news not read: {e.Message}");
            }
        }
        // 0.7.84 (review): after a fixture change the panel is filled once FM's team news has settled (two reads that
        // agree, or 0.5 s), with its outs, not with every player first and then again without them
        if (!_newsSettled && now - _fixtureAt < 0.5f) { Hide(); return; }
        if (_showRanks != _ranks || _showOut != _outVer)
        {
            _showRanks = _ranks; _showOut = _outVer;
            _showH = Avail(_rankH, OutH); _showA = Avail(_rankA, OutA);
            // 0.7.83 (second review): the XI is the side's 11 most-used players FM's team news doesn't have out
            _xiH = _homeP == null ? null : Xi(_homeP, OutH); _xiA = _awayP == null ? null : Xi(_awayP, OutA);
        }
        float boxH = room - Top - Bottom;
        int fit = RowsFor(boxH);
        // a side with fewer rated players lists those; the box is as tall as the longer list
        // 0.7.84 (F9, 19 Dec run: Bayern München v Roda showed Bayern's half empty but for its message): with one side
        // outside the league read, the known side's players fill both columns (the first column, then the second) and
        // the line at the top names the side with no league data
        var soloShow = _homeP != null ? _showH : _showA;
        // (review: with fewer than two columns' worth, the known side keeps its own column, as before)
        bool solo = (_homeP == null) != (_awayP == null) && (soloShow?.Count ?? 0) >= 2 * MinRows;
        int listed = solo ? ((soloShow?.Count ?? 0) + 1) / 2 : Math.Max(_showH?.Count ?? 0, _showA?.Count ?? 0);
        int rows = Math.Min(fit, listed);
        if (_homeP == null && _awayP == null || rows < MinRows)
        {
            Hide();
            if (hn != _whyH || an != _whyA || League.Reads != _whyReads || fit != _whyFit || listed != _whyListed)
            {
                _whyH = hn; _whyA = an; _whyReads = League.Reads; _whyFit = fit; _whyListed = listed;
                Note(_homeP == null && _awayP == null ? $"{hn} v {an}: neither team is in the league read ({League.ByTeam.Count} teams)"
                    : fit < MinRows ? $"{hn} v {an}: only {room:0} units free under FM's team news, too few for the match-up"
                    : $"{hn} v {an}: under {MinRows} rated players a side ({League.MinMinutes}+ minutes)"
                      + (OutH.Count + OutA.Count > 0 ? $", after leaving out the {OutH.Count + OutA.Count} FM's team news has out of the match" : ""));
            }
            return;
        }
        float rowH = Mathf.Min(RowMax, (boxH - Fixed) / rows);
        if (!_filled || hn != _fillH || an != _fillA || League.Reads != _fillReads || rows != _fillRows || _rgbH != _fillRgbH || _rgbA != _fillRgbA
            || _outVer != _fillOut)
        {
            _filled = true;
            _fillH = hn; _fillA = an; _fillReads = League.Reads; _fillRows = rows; _fillRgbH = _rgbH; _fillRgbA = _rgbA; _fillOut = _outVer;
            if (solo)
            {
                bool homeKnown = _homeP != null;
                string kn = homeKnown ? hn : an, un = homeKnown ? an : hn;
                var rated = homeKnown ? _rankH : _rankA;
                Ladder(_scope, ref _scopeLadder, ref _scopeStep,
                    $"no league data for {un} · data score vs {League.Scope} peers", $"no league data for {un} · vs {League.Scope} peers", $"no league data for {un}");
                FillSide(Sides[0], kn, homeKnown ? hc : ac, true, rated, soloShow, homeKnown ? _xiH : _xiA, rows);
                // second review: the second column is headed too (a bare right-hand column reads as the other side's)
                FillSide(Sides[1], kn + " \u00b7 continued", homeKnown ? hc : ac, true, rated, soloShow?.Skip(rows).ToList(), null, rows, more: true);
                Ladder(Sides[1].Title, ref _moreLadder, ref _moreStep, (kn + " \u00b7 continued").ToUpperInvariant(), "CONTINUED");
                Note($"{hn} v {an}: {un} not in the league read: {kn}'s players in two columns of {rows} ({Count(rated, soloShow)}), {room:0} units free");
            }
            else
            {
                Ladder(_scope, ref _scopeLadder, ref _scopeStep, $"data score vs {League.Scope} peers", $"vs {League.Scope} peers");
                FillSide(Sides[0], hn, hc, _homeP != null, _rankH, _showH, _xiH, rows);
                FillSide(Sides[1], an, ac, _awayP != null, _rankA, _showA, _xiA, rows);
                _moreLadder = null;
                Note($"{hn} v {an}: {rows} rows a side ({Count(_rankH, _showH)} / {Count(_rankA, _showA)}), {room:0} units free");
            }
        }
        // sizes only when they change (a refill keeps them; a new room or row count resizes in place)
        if (!_sized || rows != _sizeRows || Mathf.Abs(rowH - _sizeRowH) >= 0.05f)
        {
            _sized = true;
            _sizeRows = rows; _sizeRowH = rowH;
            _root.style.height = Fixed + rows * rowH;
            foreach (var s in Sides)
                for (int i = 0; i < rows && i < s.Rows.Count; i++) s.Rows[i].Row.style.height = rowH;
        }
        Show();
        if (_fitLooks > 0)
        {
            _fitLooks--;
            bool again = FitStep(_scope, _scopeLadder, ref _scopeStep, 1f);
            again |= FitStep(Sides[1]?.Title, _moreLadder, ref _moreStep, 1.06f);   // bold: measured with the regular face (Fill)
            if (!again) _fitLooks = 0;
        }
    }

    // A label's texts, longest first: the first is shown now, FitStep steps down after layout (0.7.85). The same texts
    // again (a refill for the same fixture) keep the step already found, so the longer text doesn't flash back.
    private static void Ladder(Label l, ref string[] ladder, ref int step, params string[] texts)
    {
        bool same = ladder != null && ladder.Length == texts.Length && ladder.SequenceEqual(texts);
        ladder = texts;
        if (!same) step = 0;
        if (l != null && l.text != texts[step]) l.text = texts[step];
        _fitLooks = 10;
        _fitFrame = Beat.Count;
    }

    // True while the label should be looked at again: not laid out yet, or a shorter text was just put in (its layout
    // comes in the next frame). slack: the measure is multiplied by it (a bold label measures narrower than it draws).
    private static bool FitStep(Label l, string[] ladder, ref int step, float slack)
    {
        if (l == null || ladder == null || step >= ladder.Length - 1) return false;
        // code review: not in the frame a text went in (its layout is the old text's until FM lays the panel out)
        if (Beat.Count == _fitFrame) return true;
        float w = l.layout.width;
        if (float.IsNaN(w) || w <= 0) return true;
        float need = l.MeasureTextSize(l.text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x * slack;
        if (need <= w + 0.5f) return false;
        if (_fitNotes++ < 6) Note($"'{l.text}' needs {need:0} of {w:0} units: '{ladder[step + 1]}'");
        step++;
        l.text = ladder[step];
        _fitFrame = Beat.Count;
        return true;
    }

    // Written only when it changes: each write of a style value makes a new game object and wrapper, even the same value.
    private static void Show()
    {
        if (_shown) return;
        _shown = true;
        _root.style.display = DisplayStyle.Flex;
    }

    private static void Hide()
    {
        if (!_shown) return;
        _shown = false;
        _root.style.display = DisplayStyle.None;
    }

    // "14 rated" or "19 rated, 1 out" or "no data", for the log
    private static string Count(List<Pick> ranked, List<Pick> shown)
        => ranked == null ? "no data" : ranked.Count + " rated" + (shown != null && shown.Count < ranked.Count ? $", {ranked.Count - shown.Count} out" : "");

    // The ranked players FM's team news doesn't have out of the match (the same list when nobody is out). A name in the
    // set names exactly one of the side's players (ScanNews).
    private static List<Pick> Avail(List<Pick> ranked, HashSet<string> outs)
        => ranked == null || outs.Count == 0 ? ranked : ranked.Where(p => !outs.Contains(p.K.Name)).ToList();

    // FM's team news icons (TeamNewsDataCollection: FM picks one by the row's Type and puts it on the row's image as a
    // style class): injured, banned, unregistered or ineligible, away with the national team. "Slightly injured" (a
    // doubtful player) isn't among them: the player may still play, and FM's row above says so.
    private static readonly string[] OutIcons =
    {
        "scaling-icons-condition-level-injured-size-small-16px",
        "game-concepts-banned_small",
        "ui-concepts-close_small",
        "game-concepts-national_small",
    };
    private const string Doubtful = "scaling-icons-condition-level-slightly-injured-size-small-16px";
    // a section a team: the human's team's news, then the other's (not home then away)
    private static readonly string[] Heads = { "ContextTeamNews", "OpponentTeamNews" };

    // Reads FM's team news: each section's header names its team ("<link>Roda JC Kerkrade</link> team news"), and each of
    // its rows with an out icon names the player in its link ("<link>Mauricio Reyna</link> out (knee ligament sprain)").
    // A name counts only when exactly one of that team's players (the league read) has it. Read only while the news may
    // change (Look).
    private static void ScanNews(string hn, string an, float now)
    {
        FoundH.Clear(); FoundA.Clear();
        int teams = 0, icons = 0, named = 0, ties = 0;
        HashSet<IntPtr> unsure = null;   // each icon once (one with two out classes is met under both)
        List<string> missed = null, unknown = null;
        foreach (var id in Heads)
        {
            var head = _news.Q(id, (string)null);
            if (head == null || !head.areAncestorsAndSelfDisplayed) continue;
            string raw = head.TryCast<TextElement>()?.text ?? "";
            int side = SideOf(raw, hn, an);
            if (side < 0)
            {
                // FM's news for another match (not bound to this fixture yet) or a name not recognised: not used
                (unknown ??= new()).Add(Plain(raw));
                continue;
            }
            teams++;
            var players = side == 0 ? _homeP : _awayP;
            var section = head.hierarchy.parent;
            // a side outside the league read lists nobody, so nobody of it needs leaving out
            if (players == null || section == null) continue;
            var found = side == 0 ? FoundH : FoundA;
            foreach (var cls in OutIcons)
            {
                var list = UQueryExtensions.Query(section).Class(cls).ToList();
                for (int i = 0; i < list.Count; i++)
                {
                    var icon = list[i];
                    if (icon == null || !icon.areAncestorsAndSelfDisplayed) continue;
                    // a row FM made again for another player could keep an old icon class: an icon with two team news
                    // classes (a doubtful one among them, say) is not trusted, and the player stays listed
                    if (Kinds(icon) > 1) { (unsure ??= new()).Add(icon.Pointer); continue; }
                    icons++;
                    // CalendarFixtureNewsRow: the row holds the icon's switch, then the row's text
                    var row = icon.hierarchy.parent?.hierarchy.parent;
                    if (row == null) continue;
                    var rh = row.hierarchy;
                    TextElement text = null;
                    for (int c = 0; c < rh.childCount && text == null; c++) text = rh[c]?.TryCast<TextElement>();
                    string rowText = text?.text;
                    if (string.IsNullOrEmpty(rowText)) continue;
                    named++;
                    string name = PlayerIn(rowText, players, ref ties);
                    if (name != null) found.Add(name);
                    else (missed ??= new()).Add(Plain(rowText));
                }
            }
        }
        string why = (unknown != null ? $"; news not of this match: {string.Join(" | ", unknown)}" : "")
                   + (missed != null ? $"; not one of the team's league players: {string.Join(" | ", missed)}" : "")
                   + (ties > 0 ? $" ({ties} name(s) two players share)" : "")
                   + (unsure != null ? $"; {unsure.Count} row icon(s) with two kinds at once, not used" : "");
        // second review: FM's news panel still on another match (no heading names either side) is no read of this one's:
        // two such reads would agree on nobody out and settle the panel before this match's news came. Third review: nor
        // is a panel with no heading shown at all (not filled yet); a match with no news at all shows at the 0.5 s limit
        if (teams == 0)
        {
            if (unknown != null)
            {
                if (_elseHolds++ < 10) _newsUntil = Math.Max(_newsUntil, now + 0.35f);
                if (_elseNotes++ < 3) Out.Line($"matchup: {hn} v {an}: FM's team news is still another match's ({string.Join(" | ", unknown)}): read again");
            }
            else
            {
                if (_blankHolds++ < 10) _newsUntil = Math.Max(_newsUntil, now + 0.35f);
                if (_blankNotes++ < 3) Out.Line($"matchup: {hn} v {an}: FM's team news shows no team heading yet: read again");
            }
            return;
        }
        bool same = FoundH.SetEquals(OutH) && FoundA.SetEquals(OutA);
        bool asLast = _haveLast && FoundH.SetEquals(LastH) && FoundA.SetEquals(LastA);
        LastH.Clear(); LastH.UnionWith(FoundH);
        LastA.Clear(); LastA.UnionWith(FoundA);
        _haveLast = true;
        _agree = asLast ? _agree + 1 : 1;
        if (_agree >= 2) _newsSettled = true;
        if (!same)
        {
            if (_agree < 2)
            {
                // held until the next read agrees: one 0.1 s or more later is made sure of, still screen or not (for about
                // a second of reads that keep disagreeing; then reads come with changes on screen, as before)
                if (_holds++ < 10) _newsUntil = Math.Max(_newsUntil, now + 0.35f);
                if (_holdNotes++ < 3)
                    Out.Line($"matchup: {hn} v {an}: FM's team news read differently ({icons} out icon(s), {named} with a text), "
                        + $"held until the next read agrees: {hn}: {Names(FoundH)}; {an}: {Names(FoundA)}");
                return;
            }
            OutH.Clear(); OutH.UnionWith(FoundH);
            OutA.Clear(); OutA.UnionWith(FoundA);
            _outVer++;
        }
        _holds = 0;
        if (same && why == (_missed ?? "")) return;
        _missed = why;
        NewsNote($"{hn} v {an}: FM's team news read ({teams} team(s), {icons} out icon(s), {named} with a text): left out "
            + (OutH.Count + OutA.Count == 0 ? "nobody" : $"{hn}: {Names(OutH)}; {an}: {Names(OutA)}") + why);
    }

    private static string Names(HashSet<string> s) => s.Count == 0 ? "none" : string.Join(", ", s);

    // How many of FM's team news icon kinds the icon carries (one, normally).
    private static int Kinds(VisualElement icon)
    {
        int n = icon.ClassListContains(Doubtful) ? 1 : 0;
        foreach (var c in OutIcons) if (icon.ClassListContains(c)) n++;
        return n;
    }

    // A text without FM's tags and link data.
    private static string Plain(string raw) => Fm.Text(Tag.Replace(raw ?? "", "")).Trim();

    // The text of the first link in FM's text (a name), or null without one.
    private static string LinkName(string raw)
    {
        if (string.IsNullOrEmpty(raw)) return null;
        var m = Link.Match(raw);
        return m.Success ? Plain(m.Groups[1].Value) : null;
    }

    // Which side a team news header names: 0 home, 1 away, -1 neither. The header's link is the team's name; the same name
    // as the fixture's (compared loosely) or the same league team. Without a link: the header text starting with a name.
    private static int SideOf(string raw, string hn, string an)
    {
        string team = LinkName(raw);
        if (team == null)
        {
            string text = Plain(raw);
            bool h = Starts(text, hn), a = Starts(text, an);
            if (h && a) return hn.Length >= an.Length ? 0 : 1;   // one name starts the other: the longer
            return h ? 0 : a ? 1 : -1;
        }
        string k = League.TeamKey(team);
        if (k.Length == 0) return -1;
        bool kh = k == League.TeamKey(hn), ka = k == League.TeamKey(an);
        if (kh != ka) return kh ? 0 : 1;
        if (kh) return -1;   // both names the same: never seen
        var p = League.TeamPlayers(team);
        if (p == null) return -1;
        if (ReferenceEquals(p, _homeP)) return 0;
        if (ReferenceEquals(p, _awayP)) return 1;
        return -1;
    }

    // The text starts with the whole name (not a longer word).
    private static bool Starts(string text, string name)
        => name.Length > 0 && text.StartsWith(name, StringComparison.OrdinalIgnoreCase)
           && (text.Length == name.Length || !char.IsLetterOrDigit(text[name.Length]));

    // The one player of the side a team news row names (their name as the league read has it), or null: the row's link
    // text exactly; a row without a link, the longest whole name its text starts with. A name two of the side's players
    // share names neither (counted in ties).
    private static string PlayerIn(string raw, List<League.Known> players, ref int ties)
    {
        string name = LinkName(raw);
        string hit = null;
        int n = 0;
        if (name != null)
        {
            foreach (var k in players)
                if (string.Equals(k.Name, name, StringComparison.OrdinalIgnoreCase)) { hit = k.Name; n++; }
        }
        else
        {
            string text = Plain(raw);
            foreach (var k in players)
            {
                var nm = k.Name;
                if (string.IsNullOrEmpty(nm) || !Starts(text, nm)) continue;
                if (hit == null || nm.Length > hit.Length) { hit = nm; n = 1; }
                else if (nm.Length == hit.Length) n++;
            }
        }
        if (n > 1) { ties++; return null; }
        return hit;
    }

    // more: the second column of a side whose opponent has no league data (see Look): its players continue the first
    // column's, under no title, and it has no message of its own
    private static void FillSide(SideUi s, string name, Color col, bool known, List<Pick> rated, List<Pick> ranked, int? xi, int rows, bool more = false)
    {
        s.Title.text = name.ToUpperInvariant();
        s.Title.style.color = col;
        bool showXi = known && xi != null;
        s.XiTag.style.display = showXi ? DisplayStyle.Flex : DisplayStyle.None;
        s.XiBadge.style.display = showXi ? DisplayStyle.Flex : DisplayStyle.None;
        if (showXi)
        {
            s.XiNum.text = xi.Value.ToString(CultureInfo.InvariantCulture);
            s.XiBadge.style.backgroundColor = Band(xi.Value);
        }
        string msg = more ? null
                   : !known ? $"Not in {(League.Competition.Length > 0 ? League.Competition : "the league")}: no league data for this side."
                   : rated == null || rated.Count == 0 ? $"No player has {League.MinMinutes}+ league minutes yet."
                   : ranked == null || ranked.Count == 0 ? "Every rated player is out of this match (FM's team news)." : null;
        s.Msg.style.display = msg != null ? DisplayStyle.Flex : DisplayStyle.None;
        if (msg != null) s.Msg.text = msg;
        for (int i = 0; i < s.Rows.Count; i++)
        {
            var r = s.Rows[i];
            bool on = msg == null && ranked != null && i < rows && i < ranked.Count;
            r.Row.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
            if (!on) continue;
            var p = ranked[i];
            r.Pill.style.backgroundColor = Family(p.Tpl);
            r.Pos.text = p.Pos.Length > 0 ? p.Pos : p.Tpl.Short;
            r.Name.text = League.ShortForm(p.K.Name);
            float mid = RailFold.On ? MidRoom(s.Col.layout.width) : 0f;
            if (mid > 0f) r.Name.style.fontSize = Letters(r.Name.text, mid);
            if (!ReferenceEquals(r.Shown, p.K))
            {
                r.Shown = p.K;
                r.Who.Clear();
                Il2CppSystem.Object who = null;
                try { who = p.K.Src?.Get(); } catch { }
                PlayerIcon.For(r.Who, who, () => new Tip.Info { Title = p.K.Name, Accent = Family(p.Tpl), Note = "FM's player card isn't available here." }, FaceSize.Small, Faces.Id(null, p.K.Name));
            }
            var (m, pct) = Best(p);
            r.Best.style.display = m >= 0 ? DisplayStyle.Flex : DisplayStyle.None;
            if (m >= 0)
            {
                var what = League.Measures[m];
                r.Measure.text = mid > 0f && Sheet.Wide(what.Label + " " + Tip.Ord(pct), 10f, false) + 3f > mid ? what.Short : what.Label;
                r.Pct.text = Tip.Ord(pct);
                r.Pct.style.color = Band(pct);
            }
            r.Score.text = p.Score.ToString(CultureInfo.InvariantCulture);
            r.Badge.style.backgroundColor = Band(p.Score);
        }
    }

    // The name as last read, worked out again only when FM's text changed.
    private static string Name(TextElement t, ref string lastRaw, ref string name, ref Color col, ref uint rgb)
    {
        string raw = t?.text ?? "";
        if (raw == lastRaw && name != null) return name;
        lastRaw = raw;
        name = TeamName(raw, out col, out rgb);
        return name;
    }

    // The team's name as FM's card shows it (tags off) and the colour FM gives it there (the human's team stands out);
    // a colour too dark for Outlier's box falls back to the text colour.
    private static string TeamName(string raw, out Color col, out uint used)
    {
        col = Text;
        used = 0;
        var m = Colour.Match(raw);
        if (m.Success && uint.TryParse(m.Groups[1].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var rgb))
        {
            var c = Hex(rgb);
            if (0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b >= 0.35f) { col = c; used = rgb | 0x1000000u; }
        }
        return Fm.Text(Tag.Replace(raw, "")).Trim();
    }

    // Units free in the tile below FM's own content: the switch's inside bottom less where FM's last part ends. Hidden
    // parts are laid out as 0 x 0 at the top, so they don't count; the panel comes after all of FM's parts.
    private static float Room()
    {
        var sl = _sw.layout;
        if (float.IsNaN(sl.height) || sl.height < 100f) return float.NaN;
        if (float.IsNaN(_inset))
        {
            var srs = _sw.resolvedStyle;
            var hrs = _has.resolvedStyle;
            _inset = srs.borderBottomWidth + srs.paddingBottom + hrs.paddingBottom + hrs.borderBottomWidth;
            _kidMargin = new float[Kids.Count];
            for (int i = 0; i < Kids.Count; i++) _kidMargin[i] = Kids[i].resolvedStyle.marginBottom;
        }
        float bottom = 0f;
        for (int i = 0; i < Kids.Count; i++)
        {
            var l = Kids[i].layout;
            float end = l.yMax + (l.height > 0f ? _kidMargin[i] : 0f);
            if (!float.IsNaN(end) && end > bottom) bottom = end;
        }
        return sl.height - _inset - (_has.layout.y + bottom);
    }

    // Rows a side: about 36 units each, 3 to 8, each at least 34 (a name over a measure).
    private static int RowsFor(float boxH)
    {
        float space = boxH - Fixed;
        if (space < MinRows * RowMin) return 0;
        int n = Mathf.Clamp(Mathf.RoundToInt(space / RowAim), MinRows, MaxRows);
        while (n > MinRows && space / n < RowMin) n--;
        return n;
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

    // The average data score of the team's 11 most-used players (of those FM's team news doesn't have out), if at least 8
    // of them are rated.
    private static int? Xi(List<League.Known> players, HashSet<string> outs)
    {
        int nm = League.Measures.Length;
        var used = players.Where(k => { float m = k.Values[nm + 1]; return !float.IsNaN(m) && !float.IsInfinity(m) && m > 0 && !outs.Contains(k.Name); })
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

    // The measure the player stands out in: the best percentile among those the position weighs (ties: the weightier).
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
}
