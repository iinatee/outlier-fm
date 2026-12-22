using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using SI.Bindable;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;
using static Outlier.KeyFindings;

namespace Outlier;

// 0.10.14 (Nathan 22 Dec 01:20 on 0.10.12: "I think the entire opposition overview screen needs work, not just the added
// tile"; 01:36 he picked "Build it as drawn": screens/opposition/v1-overview-before-and-after.png). FM's own page, tidied:
//  * the grid: Upcoming Match 18 columns wide, Manager Information and Notable Players 9 (opposition.py, the bundle);
//  * "Both sides in the league" in Upcoming Match's empty right, after a divider: each side's place, points, wins, draws
//    and losses from FM's league table, its last five results, and points, goals scored and conceded a game side by
//    side (OppLeague), ours on the left in our club's colour, theirs on the right in theirs;
//  * Upcoming Match's summary on one line under the rule (its heading on the left);
//  * Manager Information's two rows in the same four columns, the first 200 wide;
//  * Notable Players in three columns (200, 200, the rest), each caption, icon and figure on one line;
//  * Fixture Schedule's rows with the competition's badge only (no name), so the clubs' names are whole.
// "How they line up" in the bottom right is OppShape's. Everything here is inline on FM's own elements or Outlier's own;
// nothing is moved out of FM's hierarchy. Each part is tried for 10 s after the page opens and gives up with one line
// (FM's own look kept there); a part that throws is off for the session ("opppage:" in the log). [Views] NextOpposition.
internal static class OppPage
{
    private static VisualElement _anchor, _grid;   // the Manager Information tile (OppShape.Wants) and its grid
    private static float _since, _next, _fixAt;
    private static int _notes, _fixHidden, _fixRows;
    private static bool _mgr, _notable, _summary, _listed;
    private static readonly HashSet<string> Broken = new();

    private static void Note(string s) { if (_notes++ < 30) Out.Line("opppage: " + s); }

    public static void Notice(VisualElement tile)
    {
        if (_anchor != null && _anchor.Pointer == tile.Pointer && _anchor.panel != null) return;
        Drop();
        _anchor = tile;
        _since = Time.realtimeSinceStartup;
        _next = 0;
    }

    private static void Drop()
    {
        Both.Drop();
        _anchor = _grid = null;
        _mgr = _notable = _summary = _listed = false;
        _fixHidden = _fixRows = 0; _fixAt = 0;
    }

    public static void Tick(float now)
    {
        if (_anchor == null) return;
        if (_anchor.panel == null) { Drop(); return; }
        if (now < _next) return;
        _next = now + 0.25f;
        _grid ??= _anchor.hierarchy.parent;
        if (_grid == null) return;
        bool late = now - _since > 10f;
        if (!_listed)
        {
            _listed = true;
            var names = new List<string>();
            for (int i = 0; i < _grid.hierarchy.childCount; i++) names.Add(_grid.hierarchy[i].name);
            Note("page's tiles: " + string.Join(", ", names));
        }
        var up = Tile("UpcomingMatch", "Upcoming");
        if (!_mgr) _mgr = Part("manager", () => Manager(_anchor), late);
        if (!_notable) _notable = Part("notable", () => { var t = Tile("NotablePlayers", "Notable"); return t != null && Notable(t); }, late);
        if (!_summary) _summary = Part("summary", () => up != null && Summary(up), late);
        if (now >= _fixAt) { _fixAt = now + 1f; Part("fixtures", () => { var t = Tile("FixtureSchedule", "Fixture"); if (t != null) Fixtures(t); return true; }, false); }
        if (!Broken.Contains("both") && up != null)
            try { Both.Tick(now, up, late); }
            catch (Exception e) { Broken.Add("both"); Both.Drop(); Note("both sides: off for this session: " + Hover.FirstLine(e.Message)); }
    }

    // A part: done (true), not yet (false), or given up after 10 s (true, with a line). One that throws is off for the session.
    private static bool Part(string name, Func<bool> f, bool late)
    {
        if (Broken.Contains(name)) return true;
        try
        {
            if (f()) return true;
            if (late) { Note($"{name}: FM's elements not found in 10 s: FM's own look kept"); return true; }
            return false;
        }
        catch (Exception e)
        {
            Broken.Add(name);
            Note($"{name}: off for this session: " + Hover.FirstLine(e.Message));
            return true;
        }
    }

    // A tile of the page by its name in the layout (opposition.py), else the first whose name holds the hint.
    private static VisualElement Tile(string name, string hint)
    {
        VisualElement byHint = null;
        for (int i = 0; i < _grid.hierarchy.childCount; i++)
        {
            var c = _grid.hierarchy[i];
            string n = c.name ?? "";
            if (n == name) return c;
            if (byHint == null && n.IndexOf(hint, StringComparison.OrdinalIgnoreCase) >= 0) byHint = c;
        }
        return byHint;
    }

    // ---- Manager Information: both rows in the same four columns --------------------------------------------------
    // TeamReportManagerInformationBlock: #Frame (column) > [#Frame row: manager, Reputation, Days In Tenure, Win %],
    // #layout-divider-solid-horizontal-2, [#Frame row: Preferred Formation, Playing Mentality, Pressing Style, Marking Style].
    internal const float FirstCol = 200f, ColGap = 12f;

    private static bool Manager(VisualElement tile)
    {
        var div = tile.Q("layout-divider-solid-horizontal-2", (string)null);
        var col = div?.hierarchy.parent;
        if (col == null) return false;
        int at = col.hierarchy.IndexOf(div);
        if (at < 1 || at + 1 >= col.hierarchy.childCount) return false;
        VisualElement a = col.hierarchy[at - 1], b = col.hierarchy[at + 1];
        if (a.hierarchy.childCount != 4 || b.hierarchy.childCount != 4)
        {
            Note($"manager: rows of {a.hierarchy.childCount} and {b.hierarchy.childCount}, not 4 and 4: FM's own look kept");
            return true;
        }
        col.style.alignSelf = Align.Stretch;
        Columns(a, new[] { FirstCol }, ColGap);
        Columns(b, new[] { FirstCol }, ColGap);
        Note("manager: both rows in four columns");
        return true;
    }

    // A row's children in columns: the first ones at the given widths, the rest sharing what is left equally.
    private static void Columns(VisualElement row, float[] widths, float gap)
    {
        row.style.alignSelf = Align.Stretch;
        row.style.flexDirection = FlexDirection.Row;
        row.style.justifyContent = Justify.FlexStart;
        int n = row.hierarchy.childCount;
        for (int i = 0; i < n; i++)
        {
            var c = row.hierarchy[i];
            c.style.marginLeft = 0;
            c.style.marginRight = i < n - 1 ? gap : 0;
            if (i < widths.Length) { c.style.width = widths[i]; c.style.flexGrow = 0; c.style.flexShrink = 0; }
            else { c.style.flexGrow = 1; c.style.flexShrink = 1; c.style.flexBasis = 0; c.style.minWidth = 0; }
        }
    }

    // ---- Notable Players: three columns, each caption, icon and figure on one line ------------------------------------
    // TeamReportNotablePlayersBlock: #Frame row > three #Frame columns, each [#Frame (#PlayerN picture and name), caption,
    // #Frame (icon, figure)]. The column becomes a wrapping row: the picture and name take its first line, the caption,
    // icon and figure the second.
    private static bool Notable(VisualElement tile)
    {
        VisualElement p = tile.Q("Player1", (string)null) ?? tile.Q("Player2", (string)null) ?? tile.Q("Player3", (string)null);
        if (p == null) return false;
        VisualElement row = null;
        for (var a = p; a != null && a.Pointer != tile.Pointer; a = a.hierarchy.parent)
        {
            var r = a.hierarchy.parent;
            if (r == null || r.hierarchy.childCount != 3) continue;
            bool ok = true;
            for (int i = 0; i < 3 && ok; i++) ok = r.hierarchy[i].hierarchy.childCount == 3;
            if (ok) { row = r; break; }
        }
        if (row == null) { Note("notable: FM's three columns not found: FM's own look kept"); return true; }
        row.hierarchy.parent.style.alignSelf = Align.Stretch;
        Columns(row, new[] { FirstCol, FirstCol }, 10f);
        for (int i = 0; i < 3; i++)
        {
            var c = row.hierarchy[i];
            c.style.flexDirection = FlexDirection.Row;
            c.style.flexWrap = Wrap.Wrap;
            c.style.alignItems = Align.Center;
            c.style.alignContent = Align.FlexStart;
            c.hierarchy[0].style.width = Length.Percent(100);
            var cap = c.hierarchy[1];
            cap.style.marginRight = 8;
            cap.style.flexShrink = 0;
        }
        Note("notable: three columns, caption and figure on one line");
        return true;
    }

    // ---- Upcoming Match's summary: its heading on the left of the line ------------------------------------------------
    private static bool Summary(VisualElement up)
    {
        var sf = (up.Q("UpcommingMatch", (string)null) ?? up).Q("MatchSummaryFrame", (string)null);
        if (sf == null || sf.hierarchy.childCount < 1) return false;
        var f = sf.hierarchy[0];
        if (f.hierarchy.childCount != 2) { Note($"summary: {f.hierarchy.childCount} parts, not 2: FM's own look kept"); return true; }
        sf.style.alignItems = Align.Stretch;
        f.style.flexDirection = FlexDirection.Row;
        f.style.alignItems = Align.FlexStart;
        var head = f.hierarchy[0];
        head.style.marginRight = 14; head.style.flexShrink = 0;
        var text = f.hierarchy[1];
        text.style.flexGrow = 1; text.style.flexShrink = 1; text.style.minWidth = 0;
        Note("summary: on one line");
        return true;
    }

    // ---- Fixture Schedule: the competition's badge only -------------------------------------------------------------
    // FixtureRowWide: #Container > [#FixtureDate, #CompRemapper (CompCell: badge, #primary-text), #BindableSwitchElement_IsClub
    // (the club), #FixtureVenueShort, #ResultSwitch]. Rows are made again as the list scrolls: looked at each second.
    private static void Fixtures(VisualElement tile)
    {
        var comps = UQueryExtensions.Query(tile).Name("CompRemapper").ToList();
        int n = comps?.Count ?? 0, hid = 0;
        for (int i = 0; i < n; i++)
        {
            var r = comps[i];
            var t = r.Q("primary-text", (string)null);
            if (t == null) continue;
            if (t.resolvedStyle.display != DisplayStyle.None) { t.style.display = DisplayStyle.None; hid++; }
            var club = r.hierarchy.parent?.Q("BindableSwitchElement_IsClub", (string)null);
            if (club != null && club.style.flexGrow.value != 1f) { club.style.flexGrow = 1; club.style.flexShrink = 1; club.style.minWidth = 0; }
        }
        if (hid > 0)
        {
            _fixHidden += hid;
            if (_fixRows == 0) Note($"fixtures: the competition's badge only on {n} rows");
            _fixRows = n;
        }
    }

    // ---- Both sides in the league -----------------------------------------------------------------------------------
    private static class Both
    {
        private const string Ours = "game.GameCurrentManagerClubTeam.";
        private static VisualElement _info, _root, _divider;
        private static TypedValue _opp;
        private static int _state;   // 0 look for FM's frame, 1 asked, 2 table rows' names asked, 3 rows asked, 4 built, -1 nothing to show
        private static float _at;
        private static int _builtTint = -1;
        private static string _oppName = "", _ourName = "", _div = "";
        private static int _gotNames, _rowsAsked, _rowsIn, _ownTable, _gen;   // _ownTable: 0 theirs only, 1 ours asked, 2 ours in
        private static Il2CppSystem.Collections.IList _table, _ownList;
        private static bool _learned;
        private static readonly List<TypedValue> Rows = new();
        private static readonly List<string> RowNames = new();
        private static readonly OppLeague.Side Us = new(), Them = new();
        private static bool _sameTable = true, _listsIn, _oursFormIn, _theirFormIn, _logged;
        private static readonly List<(Bindings.Key, Bindings.ValueChangedCallback)> Handles = new();

        internal static void Drop()
        {
            Fm.Release(Handles);
            try { _root?.RemoveFromHierarchy(); _divider?.RemoveFromHierarchy(); } catch { }
            _info = _root = _divider = null; _opp = null; _table = _ownList = null; _learned = false;
            _state = 0; _at = 0; _builtTint = -1;
            _oppName = _ourName = _div = "";
            _gotNames = _rowsAsked = _rowsIn = _ownTable = 0;
            Rows.Clear(); RowNames.Clear();
            Reset(Us); Reset(Them);
            _sameTable = true; _listsIn = _oursFormIn = _theirFormIn = _logged = false;
        }

        private static void Reset(OppLeague.Side s)
        {
            s.Name = ""; s.Pos = s.Played = s.Won = s.Drawn = s.Lost = s.Points = -1; s.Gd = int.MinValue; s.For = s.Against = -1; s.Form.Clear();
        }

        internal static void Tick(float now, VisualElement up, bool late)
        {
            if (_state == -1) return;
            if (_root != null && _root.panel == null) { Drop(); return; }   // FM made the tile again: start over
            if (_state == 0)
            {
                // FM's next-opponent case only (teamrequestingreport.IsContextTeamNextOpponent): #UpcommingMatch, FM's spelling
                var um = up.Q("UpcommingMatch", (string)null);
                var info = um?.Q("MatchInfoFrame", (string)null);
                if (info == null || info.resolvedStyle.display == DisplayStyle.None || float.IsNaN(info.layout.width))
                {
                    if (late) { Note("both sides: FM's next-opponent frame not on this page: nothing shown"); _state = -1; }
                    return;
                }
                _opp = Fm.Context(up, "team", out var where, true);
                if (_opp == null)
                {
                    if (late) { Note("both sides: no team above the tile: nothing shown"); _state = -1; }
                    return;
                }
                _info = info;
                _state = 1; _at = now;
                Ask(now);
                Note($"both sides: team from {where}; asked");
                return;
            }
            // their club's colours, asked outside FM's answer (no new request from inside one)
            if (!_learned && _oppName != "" && _opp != null) { _learned = true; try { ClubTint.LearnTeam(_oppName, _opp); } catch { } }
            if (_state == 1)
            {
                // their name and table, our name, both forms (3 s at most)
                if (!(_table != null && _oppName != "" && _ourName != "") && now - _at < 3f) return;
                if (_table == null || _oppName == "" || _ourName == "")
                {
                    Note($"both sides: FM gave {(_table == null ? "no league table" : "")}{(_oppName == "" ? " no name for them" : "")}{(_ourName == "" ? " no name for us" : "")}: nothing shown");
                    _state = -1; return;
                }
                AskNames(_table, now);
                return;
            }
            if (_state == 2)
            {
                if (_ownList != null) { var own = _ownList; _ownList = null; AskNames(own, now); return; }   // our league's table came in
                if (_gotNames < _rowsAsked && now - _at < 3f) return;
                if (!Match(now)) return;
                return;
            }
            if (_state == 3)
            {
                if (_rowsIn < 16 && now - _at < 3f) return;   // 8 figures a side
                if (!Us.HasRow || !Them.HasRow)
                {
                    Note($"both sides: league rows without figures (ours {Us.HasRow}, theirs {Them.HasRow}): nothing shown");
                    _state = -1; return;
                }
                Build(now);
                return;
            }
            if (_state == 4)
            {
                // our club's and their club's colours come in later (ClubTint): built again once, when they change
                if (_builtTint != ClubTint.Version && now - _at > 0.5f) Build(now);
                Keep();
            }
        }

        private static void Ask(float now)
        {
            Handles.Add(Fm.Request(_opp, "Name", v =>
            {
                string n = Fm.Text(v?.AsString() ?? "").Trim();
                if (n == "") return;
                _oppName = n; Them.Name = n;
            }));
            Handles.Add(Fm.Request(_opp, "Division.Name", v => { string n = Fm.Text(v?.AsString() ?? "").Trim(); if (n != "") _div = n; }));
            bool tableDone = false;
            Handles.Add(Fm.Request(_opp, "Division.CurrentStage.LeagueTable", v =>
            {
                if (tableDone) return;
                var l = Fm.AsList(v);
                if (l == null) { _listsIn = true; return; }
                tableDone = true; _table = l; _listsIn = true;
            }));
            Handles.Add(Fm.Request(_opp, "RecentFormValues", v => { if (_theirFormIn || v == null) return; _theirFormIn = Form(v, Them); }));
            Fm.Once(Ours + "Name", v => { string n = Fm.Text(v?.AsString() ?? "").Trim(); if (n != "") { _ourName = n; Us.Name = n; } });
            Fm.Once(Ours + "RecentFormValues", v => { if (_oursFormIn || v == null) return; _oursFormIn = Form(v, Us); });
        }

        // FM's form items into W/D/L (OppLeague.Result); the first item is described once in the log for the record.
        private static bool Form(TypedValue v, OppLeague.Side s)
        {
            var l = Fm.AsList(v);
            if (l == null) return false;
            int n = Fm.N(l);
            s.Form.Clear();
            for (int i = 0; i < Math.Min(n, 10); i++)
            {
                var o = l[i];
                char r = '?';
                try { r = OppLeague.Result(o.ToString()); } catch { }
                if (r == '?') { try { var x = Fm.Num(Fm.AsTyped(o)); if (x != null) r = OppLeague.Result((int)Math.Round(x.Value)); } catch { } }
                if (r == '?') { try { r = OppLeague.Result(o.Unbox<int>()); } catch { } }
                s.Form.Add(r);
            }
            if (!_logged && n > 0) { _logged = true; try { Note($"both sides: form item {Fm.Describe(Fm.AsTyped(l[0]))} -> {s.Form[0]}"); } catch { } }
            return true;
        }

        private static void AskNames(Il2CppSystem.Collections.IList table, float now)
        {
            Rows.Clear(); RowNames.Clear();
            int gen = ++_gen;   // a late answer from a table asked before is not taken
            int n = Math.Min(Fm.N(table), 40);
            _gotNames = 0; _rowsAsked = 0;
            for (int i = 0; i < n; i++)
            {
                var row = Fm.AsTyped(table[i]);
                if (row == null) continue;
                int k = Rows.Count;
                Rows.Add(row); RowNames.Add("");
                _rowsAsked++;
                bool done = false;
                Handles.Add(Fm.Request(row, "Team.Name", v =>
                {
                    if (done || gen != _gen) return;
                    done = true; _gotNames++;
                    RowNames[k] = Fm.Text(v?.AsString() ?? "").Trim();
                }));
            }
            _state = 2; _at = now;
        }

        // Our row and theirs in their table; ours from our own league's table when we are not in theirs.
        private static bool Match(float now)
        {
            int us = RowNames.FindIndex(x => string.Equals(x, _ourName, StringComparison.OrdinalIgnoreCase));
            int them = _ownTable == 0 ? RowNames.FindIndex(x => string.Equals(x, _oppName, StringComparison.OrdinalIgnoreCase)) : -1;
            if (_ownTable == 0)
            {
                if (them < 0)
                {
                    Note($"both sides: '{_oppName}' not in their own league table ({_gotNames} of {_rowsAsked} names): nothing shown");
                    _state = -1; return false;
                }
                Figures(Rows[them], Them);
                if (us >= 0) { Figures(Rows[us], Us); _state = 3; _at = now; Note($"both sides: {_ourName} {Ordinal(us)} and {_oppName} {Ordinal(them)} in the same table of {_rowsAsked}"); return true; }
                // not in their league: ours
                _sameTable = false; _ownTable = 1;
                Fm.Once(Ours + "Division.CurrentStage.LeagueTable", v =>
                {
                    if (_ownTable != 1) return;
                    var l = Fm.AsList(v);
                    if (l == null) return;
                    _ownTable = 2;
                    _ownList = l;   // its rows asked on the next tick
                });
                _state = 2; _at = now; _gotNames = 0; _rowsAsked = 1;   // waits for our table (3 s)
                return false;
            }
            if (us < 0)
            {
                Note($"both sides: '{_ourName}' not in their league table nor ours: nothing shown");
                _state = -1; return false;
            }
            Figures(Rows[us], Us);
            _state = 3; _at = now;
            Note($"both sides: {_ourName} from our own league's table (theirs is another league)");
            return true;
        }

        private static string Ordinal(int i) => OppLeague.Ordinal(i + 1);

        private static void Figures(TypedValue row, OppLeague.Side s)
        {
            void Q(string path, Action<TypedValue> sink)
            {
                bool done = false;
                Handles.Add(Fm.Request(row, path, v => { if (done) return; done = true; _rowsIn++; if (v == null) return; try { sink(v); } catch { } }));
            }
            int I(TypedValue v) { var x = Fm.Num(v); return x == null ? -1 : (int)Math.Round(x.Value); }
            Q("TablePosition", v => s.Pos = I(v));
            Q("LeagueGamesPlayed", v => s.Played = I(v));
            Q("LeagueGamesWon", v => s.Won = I(v));
            Q("LeagueGamesDrawn", v => s.Drawn = I(v));
            Q("LeagueGamesLost", v => s.Lost = I(v));
            Q("LeaguePoints", v => s.Points = I(v));
            Q("LeagueGoalDifference", v => { var x = Fm.Num(v); if (x != null) s.Gd = (int)Math.Round(x.Value); });
            Q("LeagueGoalsForAgainst", v =>
            {
                string t = Fm.Text(v?.AsString() ?? "");
                var g = OppLeague.Goals(t);
                if (g != null) { s.For = g.Value.For; s.Against = g.Value.Against; }
                if (s == Us) Note($"both sides: FM's goals for and against read '{t}' -> {(g == null ? "not two numbers: the goal difference instead" : $"{g.Value.For} and {g.Value.Against}")}");
            });
        }

        // ---- drawing ------------------------------------------------------------------------------------------------
        private const float MinW = 300f;
        private static readonly Color Neutral = Hex(0x9DB9DA), Win = Hex(0x3FA35B), Draw = Hex(0x7D8898), Loss = Hex(0xD9534F), Chip = Hex(0x0E141B);

        private static Color Ink(ClubTint.Tint t) => t != null && t.Any ? t.Mark : Neutral;

        private static void Build(float now)
        {
            _builtTint = ClubTint.Version; _at = now;
            if (_root == null)
            {
                _divider = new VisualElement { name = "olr-opp-both-rule" };
                var d = _divider.style;
                d.width = 1; d.alignSelf = Align.Stretch; d.backgroundColor = Divide; d.marginLeft = 18; d.marginRight = 22; d.flexShrink = 0;
                _root = new VisualElement { name = "olr-opp-both" };
                var s = _root.style;
                s.flexGrow = 1; s.flexShrink = 1; s.flexBasis = 0; s.minWidth = 0;
                s.flexDirection = FlexDirection.Column;
                _info.Add(_divider);
                _info.Add(_root);
            }
            _root.Clear();
            Color ourInk = Ink(ClubTint.Ours), theirInk = Ink(ClubTint.Knows(_oppName) ? ClubTint.For(_oppName) : null);
            if (Close(ourInk, theirInk)) theirInk = Neutral;   // two clubs of one colour: theirs in Outlier's blue

            var cap = Row(_root);
            cap.style.justifyContent = Justify.SpaceBetween; cap.style.alignItems = Align.FlexEnd; cap.style.flexShrink = 0;
            Lbl(cap, "Both sides in the league", 16, Text, true);
            Lbl(cap, _sameTable ? (_div != "" ? _div + ", this season" : "This season") : "Each in its own league, this season", 12, Muted).style.marginLeft = 12;

            var sides = Row(_root);
            sides.style.justifyContent = Justify.SpaceBetween; sides.style.alignItems = Align.FlexStart; sides.style.marginTop = 12; sides.style.flexShrink = 0;
            SideBlock(sides, Us, ourInk, false);
            var vs = Lbl(sides, "v", 13, Muted); vs.style.marginTop = 2; vs.style.marginLeft = 10; vs.style.marginRight = 10;
            SideBlock(sides, Them, theirInk, true);

            var lines = _sameTable ? OppLeague.Game(Us, Them) : new List<OppLeague.Line>();
            if (lines.Count > 0)
            {
                var g = Lbl(_root, "A GAME", 11, Muted, true);
                g.style.letterSpacing = 0.8f; g.style.unityTextAlign = TextAnchor.MiddleCenter; g.style.marginTop = 14; g.style.marginBottom = 3;
                foreach (var l in lines) Compare(_root, l, ourInk, theirInk);
            }
            if (_state != 4)
            {
                _state = 4;
                Fade.Reveal(_root, 0.16f);
                Note($"both sides: built: {Us.Name} {OppLeague.Ordinal(Us.Pos)} {OppLeague.Pts(Us)} {OppLeague.Record(Us)} form {new string(Us.Form.ToArray())}; "
                     + $"{Them.Name} {OppLeague.Ordinal(Them.Pos)} {OppLeague.Pts(Them)} {OppLeague.Record(Them)} form {new string(Them.Form.ToArray())}; {lines.Count} lines a game; "
                     + $"frame {_info.layout.width:0} wide");
            }
        }

        // shown only where the frame leaves it room (MinW); looked at each tick, as FM lays the tile out again on a resize
        private static void Keep()
        {
            if (_root == null) return;
            float w = _root.layout.width;
            if (float.IsNaN(w)) return;
            bool show = _root.resolvedStyle.display == DisplayStyle.None ? FreeWidth() >= MinW : w >= MinW - 1f;
            var want = show ? DisplayStyle.Flex : DisplayStyle.None;
            if (_root.resolvedStyle.display != want)
            {
                _root.style.display = want; _divider.style.display = want;
                Note(show ? $"both sides: shown again ({w:0} wide)" : $"both sides: hidden, {w:0} wide is under {MinW:0}");
            }
        }

        // The frame's width less FM's own parts' (with their margins): what the block would get.
        private static float FreeWidth()
        {
            float used = 0;
            for (int i = 0; i < _info.hierarchy.childCount; i++)
            {
                var c = _info.hierarchy[i];
                if (c == _root || c == _divider || c.resolvedStyle.display == DisplayStyle.None) continue;
                used += c.layout.width + c.resolvedStyle.marginLeft + c.resolvedStyle.marginRight;
            }
            return _info.layout.width - used - 41f;
        }

        private static bool Close(Color a, Color b) => Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b) < 0.25f;

        private static void SideBlock(VisualElement parent, OppLeague.Side s, Color ink, bool right)
        {
            var b = new VisualElement();
            b.style.flexDirection = FlexDirection.Column;
            b.style.alignItems = right ? Align.FlexEnd : Align.FlexStart;
            b.style.flexShrink = 1; b.style.minWidth = 0; b.style.maxWidth = Length.Percent(46);
            b.pickingMode = PickingMode.Position;
            parent.Add(b);
            var nr = Row(b);
            nr.style.flexDirection = right ? FlexDirection.RowReverse : FlexDirection.Row;
            nr.style.alignItems = Align.Center; nr.style.maxWidth = Length.Percent(100);
            var bar = new VisualElement();
            bar.style.width = 4; bar.style.height = 18; bar.style.backgroundColor = ink; bar.style.flexShrink = 0;
            Radius(bar, 2);
            if (right) bar.style.marginLeft = 8; else bar.style.marginRight = 8;
            nr.Add(bar);
            var name = Lbl(nr, s.Name, 15, Text, true);
            name.style.flexShrink = 1; name.style.minWidth = 0;
            name.style.overflow = Overflow.Hidden; name.style.textOverflow = TextOverflow.Ellipsis; name.style.whiteSpace = WhiteSpace.NoWrap;

            var fr = Row(b);
            fr.style.marginTop = 4; fr.style.alignItems = Align.Center;
            Lbl(fr, OppLeague.Ordinal(s.Pos), 13, Text, true);
            string rest = string.Join(" \u00b7 ", new[] { OppLeague.Pts(s), OppLeague.Record(s) }.Where(x => x != ""));
            if (rest != "") Lbl(fr, " \u00b7 " + rest, 13, Soft);

            var chips = Row(b);
            chips.style.marginTop = 6;
            if (right) chips.style.justifyContent = Justify.FlexEnd;
            foreach (char c in s.Form.Take(5))
            {
                var ch = new VisualElement();
                ch.style.width = 17; ch.style.height = 17; ch.style.marginRight = 3;
                ch.style.backgroundColor = c == 'W' ? Win : c == 'D' ? Draw : c == 'L' ? Loss : Track;
                ch.style.alignItems = Align.Center; ch.style.justifyContent = Justify.Center;
                Radius(ch, 3);
                var t = Lbl(ch, c == '?' ? "-" : c.ToString(), 10.5f, Chip, true);
                t.style.unityTextAlign = TextAnchor.MiddleCenter;
                chips.Add(ch);
            }
            if (s.Form.Count == 0) Lbl(chips, "No results yet", 12, Muted);

            var side = s;
            Tip.Add(b, (_, __) =>
            {
                var i = new Tip.Info { Title = side.Name, Accent = ink };
                i.Row("League position", OppLeague.Ordinal(side.Pos));
                if (side.Played >= 0) i.Row("Played", side.Played.ToString(CultureInfo.InvariantCulture));
                if (side.Points >= 0) i.Row("Points", side.Points.ToString(CultureInfo.InvariantCulture));
                string rec = OppLeague.Record(side); if (rec != "") i.Row("Won, drawn, lost", rec);
                if (side.HasGoals) i.Row("Goals for and against", $"{side.For} - {side.Against}");
                else if (side.Gd != int.MinValue) i.Row("Goal difference", (side.Gd > 0 ? "+" : "") + side.Gd.ToString(CultureInfo.InvariantCulture));
                if (side.Form.Count > 0) i.Row("Last results (all competitions)", string.Join(" ", side.Form.Take(5)));
                return i;
            });
        }

        private static void Compare(VisualElement parent, OppLeague.Line l, Color ourInk, Color theirInk)
        {
            var r = Row(parent);
            r.style.height = 23; r.style.alignItems = Align.Center; r.style.flexShrink = 0;
            r.pickingMode = PickingMode.Position;
            var lv = Lbl(r, l.L, 14, l.Better < 0 ? Text : Soft, l.Better < 0);
            lv.style.width = 46; lv.style.flexShrink = 0;
            Track2(r, l.LeftShare, ourInk, true);
            var lab = Lbl(r, l.Label, 13, Soft);
            lab.style.width = 92; lab.style.flexShrink = 0; lab.style.unityTextAlign = TextAnchor.MiddleCenter;
            Track2(r, l.RightShare, theirInk, false);
            var rv = Lbl(r, l.R, 14, l.Better > 0 ? Text : Soft, l.Better > 0);
            rv.style.width = 46; rv.style.flexShrink = 0; rv.style.unityTextAlign = TextAnchor.MiddleRight;
            string us = Us.Name, them = Them.Name;
            Tip.Add(r, (_, __) => new Tip.Info { Title = l.Label + " a game", Accent = Neutral, Note = l.Tip }.Row(us, l.L).Row(them, l.R));
        }

        // a bar from the middle outwards: ours grows to the left, theirs to the right
        private static void Track2(VisualElement row, float share, Color ink, bool left)
        {
            var t = new VisualElement();
            t.style.flexGrow = 1; t.style.flexBasis = 0; t.style.minWidth = 20; t.style.height = 7;
            t.style.backgroundColor = Deep; t.style.flexDirection = FlexDirection.Row;
            t.style.justifyContent = left ? Justify.FlexEnd : Justify.FlexStart;
            Radius(t, 2);
            var f = new VisualElement();
            f.style.width = Length.Percent(Mathf.Clamp01(share) * 100f); f.style.height = 7; f.style.backgroundColor = ink; f.style.opacity = 0.9f;
            Radius(f, 2);
            t.Add(f);
            row.Add(t);
        }
    }
}
