using System;
using System.Collections.Generic;
using System.Linq;
using SI.Bindable;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;
using static Outlier.CompStatsRule;

namespace Outlier;

// For the build after 0.16 (Nathan 23 Dec 16:02 and 16:44, "Build all as drawn": Fm Skin/screens/competitions/stats-v1): a competition's Stats pages
// as Outlier's own three: Teams, Players, All figures. CompStatsPlan says what goes where, ClubView draws it, ClubStage puts it in FM's page's place.
// Here: what is asked of FM, and when.
//
//  * FM's Stats has a page of players and one of teams; either opens Outlier's, on the side it is about. FM's stays for a competition that has not
//    begun (it has no such part then), on a small screen, where FM names no figures, and on a fault.
//  * FM lists its figures by number under comp.PlayerStatsType and comp.TeamStatsType, a group (statcategory) at a time, and says each one's name with
//    its first player or team, as its own list of them asks. Read once a session (the books). Only numbers FM has listed are ever asked for.
//  * A figure is one list of FM's: comp.PlayerStats or comp.TeamStats with that number and the stage's, of this competition alone. Only what the
//    page on show needs is read, then kept until a Continue; the rest when its tab is pressed.
//  * Minutes are not among FM's figures: they follow from one it has both as a total and a 90 (CompStatsRule.Minutes).
// Read only. [Views] CompetitionStats. Log: "compstats:".
internal static class CompStats
{
    private const string Part = "compstats", TeamPart = "frame-states-stats_team", ManPart = "frame-states-stats_player", Switch = "HasStartedSwitch";
    private const float HoldCap = 1.6f, FirstAt = 0.6f, BookBy = 1.5f, Quiet = 0.7f, Cap = 20f, Gone = 20f, Every = 0.3f, Pause = 0.6f;
    private const int Kept = 4, MostMen = 1600, MostTeams = 128;

    // One figure being read: a list of FM's
    private sealed class List_
    {
        public string Key; public bool Teams, Per90, Clock; public int Type, Rows = -1, Open, Go; public bool Done;
        public readonly List<(TypedValue Who, double V)> Got = new();
        public readonly List<(string Text, int At)> Said = new(); public readonly Dictionary<int, double> At = new();
        public ClubAsk.Place From;
    }

    private sealed class Reading
    {
        public readonly CsFacts F = new();
        public ClubAsk A = new(Part);                   // of the batch under way
        public TypedValue Comp; public ClubAsk.Place At; public int Index = -2;      // FM's number of the stage; -2: not known yet
        public float From, BatchAt, StillAt, SaidAt; public int Was = -1, Bump, Asks, Batches; public bool Old, Chosen, Busy, StagesIn, Tried;
        public readonly Dictionary<(int, int), CsTeam> Teams = new(); public readonly Dictionary<(int, int), CsPlayer> Men = new();
        public readonly List<List_> Lists = new();     // of this batch
        public readonly HashSet<string> Asked = new();
        public readonly Dictionary<(int, int), double[]> Clocks = new();     // total and per 90, twice
        public string StageName = ""; public readonly List<(string Name, int Index, TypedValue Row)> Stages = new();
        public readonly List<CompRow> Table = new(), Table2 = new();
        public bool Same(TypedValue comp, int index) => CompStats.Same(Comp, comp) && Index == index;
        public void End() => A.End();
    }

    // What FM calls its figures, of players and of teams
    private sealed class Listing
    {
        public bool Teams; public ClubAsk A; public TypedValue Comp; public float From; public bool Done; public int Tries; public readonly Still Still = new();
        public readonly HashSet<int> Types = new(); public readonly Dictionary<int, string> Names = new(); public readonly List<ClubAsk.Place> At = new(); public string Groups = "";
        public CsBook Book = new();
    }
    private static readonly Listing[] Books = { new(), new() { Teams = true } };
    // FM's numbers as they were in 27.2.1, for where it lists none (0.14's log: each came with its name)
    private static readonly (int, string)[] ManTypes = { (2, "Goals"), (5, "Assists"), (12, "Player of the Match"), (20, "Clean Sheets"), (27, "Average Rating") },
        TeamTypes = { (15, "Goals"), (16, "Conceded"), (24, "Yellow Cards"), (25, "Red Cards"), (28, "Average Possession"), (41, "Clean Sheets"), (54, "Expected Goals For"), (55, "Expected Goals Against") };

    private static readonly ClubWatch Watch = new("BindingRoot", "comp", Switch, s => Frame(s) != null);
    private static readonly ClubStage Stage = new("olr-stats", "compstats", Clicked) { Home = true };
    private static readonly CsPick Pick = new();
    private static readonly List<Reading> Seen = new();
    private static Reading _r, _next;
    private static VisualElement _found, _left;
    private static bool _broken, _held, _ours, _shown, _said, _text;     // _text: FM's figures have no plain number, only words
    private static float _openedAt, _look, _goneAt = -1f, _drawnAt;
    private static int _built = -1, _faults, _notes, _pages, _press, _pressed;

    private static void Note(string s) { if (_notes++ < 40) Out.Line($"{Part}: {s}"); }
    private static bool Wanted => !_broken && Settings.On("CompetitionStats") && !Settings.PartOff(Part) && !MatchMode.Live;
    internal static bool Wants(string name) => name is TeamPart or ManPart;

    private static VisualElement Frame(VisualElement s) => s.Q(TeamPart, (string)null) ?? s.Q(ManPart, (string)null);

    public static bool Opened(VisualElement element)
    {
        if (element == null || !Wanted) return false;
        _held = _ours = false;
        if (Watch.Opened(element, el => { _shown = false; _held = Fade.Hold(el, Ready, HoldCap, 0.14f); }) is { } p) { _ours = true; Notice(Frame(p)); }
        return _held;
    }
    private static bool Ready() => _broken || _shown || (_ours ? !Stage.On && _found == null : !Watch.Waiting);

    public static void Notice(VisualElement frame)
    {
        if (frame == null || !Wanted || ClubStage.CardOf(frame) == null) return;
        if (_left != null && _left.Pointer == frame.Pointer && _left.panel != null) return;
        if (Stage.On && Stage.Found.Pointer == frame.Pointer || _found != null && _found.Pointer == frame.Pointer) return;
        Drop();
        _found = frame; _left = null; _openedAt = Time.realtimeSinceStartup; _shown = false;
    }

    private static void Drop()
    {
        Stage.Leave();
        _next?.End(); _next = null;
        if (_r != null) { Halt(_r); _r = null; }
        _found = null; _goneAt = -1f; _built = -1; _shown = false; Pick.Menu = "";
    }
    // A reading left in the middle: what is whole stays, the rest is asked again
    private static void Halt(Reading r)
    {
        r.End();
        foreach (var l in r.Lists) if (!l.Done) r.Asked.Remove(Name(l));
        r.Lists.Clear(); r.Busy = false; r.A = new ClubAsk(Part);
    }
    private static string Name(List_ l) => (l.Clock ? "clock:" : l.Teams ? "team:" : "man:") + l.Key + (l.Per90 ? "/90" : "");

    private static void LeaveToFm(string why)
    {
        var f = _found ?? Stage.Found;
        Drop();
        _left = f;
        Note(why);
    }

    public static void NewSave()
    {
        Drop(); Watch.Drop(); Seen.Clear(); _left = null; _text = false;
        for (int i = 0; i < 2; i++) { Books[i].A?.End(); Books[i] = new Listing { Teams = i == 1 }; }
    }
    public static void Stale() { foreach (var r in Seen) r.Old = true; if (_r != null) _r.Old = true; }

    public static void Tick(float now)
    {
        if (_broken) return;
        try
        {
            if (Watch.Look(now) is { } p) { _ours = true; Notice(Frame(p)); }
            if (_found != null) Page(now);
            else if (Stage.On) Live(now);
        }
        catch (Exception e)
        {
            _broken = ++_faults >= ClubStage.MaxFaults;
            string said = $"{(_broken ? "off for this session" : "this page left to FM")}: {Hover.FirstLine(e.Message)} {ClubPage.Where(e)}";
            if (_r != null) Seen.Remove(_r);
            try { LeaveToFm(said); } catch { }
        }
    }

    private static void Page(float now)
    {
        if (_found.panel == null) { if (now - _openedAt > 2f) Drop(); return; }
        var card = ClubStage.CardOf(_found);
        if (card == null) { Drop(); return; }
        if (!ClubStage.Size(card, out float w, out float h)) { if (now - _openedAt > 3f) LeaveToFm("FM's page has no size: left as it is"); return; }
        if (!CompStatsPlan.Fits(w, h)) { if (now - _openedAt > 0.1f) LeaveToFm($"the page is {w:0} x {h:0}, Outlier's needs {CompStatsPlan.MinW:0} x {CompStatsPlan.MinH:0}: FM's shown"); return; }
        var comp = Fm.Context(_found, "comp", out _, true);
        if (comp?.Get() == null) { if (now - _openedAt > 1f) LeaveToFm("no competition behind the page: FM's shown"); return; }
        if (!ClubOurs.Who(now)) return;
        var found = _found; int page = found.name == TeamPart ? 0 : 1;
        if (!Stage.Mount(found, card, w, h)) { LeaveToFm("FM's page is not made as expected: left as it is"); return; }
        _found = null; Pick.Page = page; Pick.Menu = "";
        Begin(Fm.Rewrap(comp), now);
        Live(now);
    }

    private static bool Same(TypedValue a, TypedValue b)
    {
        var (kind, no) = ClubAsk.Record(a);
        if (kind >= 0 && ClubAsk.Record(b) is { Kind: >= 0 } other) return other == (kind, no);
        try { return a.Equals(b); } catch { return false; }
    }

    private static void Begin(TypedValue comp, float now, int index = -2)
    {
        _next?.End(); _next = null;
        if (_r != null) Halt(_r);
        _built = -1;
        _r = Seen.LastOrDefault(q => index == -2 ? Same(q.Comp, comp) && !q.Chosen : q.Same(comp, index));
        if (_r == null) _r = Start(comp, now, index);
        else { _r.From = now; if (_r.Old) _next = Start(comp, now, _r.Index); }
        _r.Bump++;
        for (int i = 0; i < 2; i++)
        {
            // a time FM named none is not the last word: asked again with the next pages, twice
            if (Books[i] is { Done: true, Tries: < 2 } none && none.Names.Count == 0) Books[i] = new Listing { Teams = i == 1, Tries = none.Tries + 1 };
            if (Books[i].A == null) List(Books[i], comp, now);
        }
    }
    private static void Keep(Reading r)
    {
        Seen.RemoveAll(x => x == r || x.Same(r.Comp, r.Index)); Seen.Add(r);
        while (Seen.Count > Kept) Seen.RemoveAt(0);
    }

    private static void Live(float now)
    {
        if (Stage.Card.panel == null)
        {
            if (_goneAt < 0) _goneAt = now; else if (now - _goneAt > Gone) Drop();
            return;
        }
        if (Stage.Found.panel == null) { Drop(); return; }
        if (_goneAt >= 0) { _goneAt = -1f; _look = 0; _openedAt = now; }
        if (now >= _look)
        {
            _look = now + Every;
            var comp = Fm.Context(Stage.Found, "comp", out _, true);
            if (comp?.Get() != null && _r != null && !Same(comp, _r.Comp)) { _openedAt = now; Begin(Fm.Rewrap(comp), now); }
            if (ClubStage.Size(Stage.Card, out float w, out float h) && (Math.Abs(w - Stage.W) > 0.5f || Math.Abs(h - Stage.H) > 0.5f))
            {
                if (!CompStatsPlan.Fits(w, h)) { LeaveToFm($"the page became {w:0} x {h:0}: FM's shown"); return; }
                Stage.W = w; Stage.H = h; _built = -1;
            }
            // a Continue went by while the page was open
            if (_r is { Old: true, Busy: false } && _next == null && ClubStage.Showing(Stage.Card)) _next = Start(_r.Comp, now, _r.Index);
        }
        if (_r == null) return;
        long until = Idle.ForPage(4);
        foreach (var b in Books) Follow(b, now, until);
        // a page known from before is drawn first, then read again
        if (_next == null || !_shown) Follow(_r, now, until);
        else
        {
            Follow(_next, now, until);
            if (_next.F.Settled)
            {
                if (_next.F.Teams.Count > 0 || _next.F.Players.Count > 0) { _next.Chosen = _r.Chosen; Halt(_r); _r = _next; Keep(_r); _built = -1; }
                else { _next.End(); _r.Old = false; }      // no answers this time: what is drawn stays
                _next = null;
            }
        }
        if (Books[0].Done && Books[1].Done && _r.F.Settled && _r.F.Teams.Count == 0 && _r.F.Players.Count == 0) { Seen.Remove(_r); LeaveToFm($"{_r.F.Comp.Name}, stage {_r.Index}: FM gave no figures: its page shown"); return; }
        Paint(now);
    }

    // ---- the names of FM's figures ----------------------------------------------------------------------------------------------------------------------------------------------

    private static ClubAsk.Place PlaceOf(TypedValue comp, params (string, TypedValue)[] more) =>
        ClubAsk.PlaceOf(null, ClubOurs.Team, null, null, null, more.Append(("comp", comp)).Append(("competition", comp)).ToArray());

    private static void List(Listing b, TypedValue comp, float now)
    {
        b.Comp = comp; b.From = now;
        var a = b.A = new ClubAsk(Part); string side = b.Teams ? "TeamStats" : "PlayerStats", first = b.Teams ? "TopTeamStat" : "PlayerTopStats";
        var plain = PlaceOf(comp); b.At.Add(plain); a.At = plain;
        void One(double n)
        {
            int type = (int)n;
            if (double.IsNaN(n) || type < 0 || type > 2000 || !b.Types.Add(type)) return;
            var at = PlaceOf(comp, ("type", TypedValue.Create(type)), ("stage", TypedValue.Create(-1))); b.At.Add(at);
            a.Text(comp, first + ".ShortString", s => { if (s != "") b.Names[type] = s; }, true, at);
        }
        void Group(TypedValue group)
        {
            // FM's row of a group asks with the group itself, its page with the group's number: whichever answers
            var at = PlaceOf(comp, ("statcategory", group)); b.At.Add(at);
            a.List(comp, side + "Type", rows =>
            {
                foreach (var row in rows)
                {
                    double n = ClubAsk.Number(row);
                    if (!double.IsNaN(n)) One(n); else a.Num(row, "PropertyValue", One);
                }
            }, false, at);
        }
        a.List(comp, side + "DropdownCategories", rows =>
        {
            foreach (var row in rows)
            {
                double n = ClubAsk.Number(row);
                Group(row);
                if (!double.IsNaN(n)) { Group(TypedValue.Create((int)n)); continue; }
                a.Text(row, "DisplayValue", s => b.Groups += (b.Groups == "" ? "" : ", ") + s, false);
                a.Num(row, "PropertyValue", v => Group(TypedValue.Create((int)v)));
            }
        }, most: 20);
    }

    private static void Follow(Listing b, float now, long until)
    {
        if (b.Done || b.A == null) return;
        b.A.Pump(until);
        if (!b.A.Empty) return;
        // half the ways it is asked are never answered: it is all in when nothing more has come for a while
        bool still = b.Still.Look(b.A.Version * 10000L + b.A.Count, now, 0.2f);
        if (!b.A.AllIn && !(still && b.Names.Count > 0) && now - b.From < BookBy * (b.Names.Count > 0 ? 3 : 1)) return;
        b.Done = true;
        foreach (var (type, name) in b.Names.OrderBy(q => q.Key)) b.Book.Add(type, name);
        foreach (var (type, name) in b.Teams ? TeamTypes : ManTypes) if (!b.Names.ContainsKey(type) && Know(name).Fig is { } g && !b.Book.Total.ContainsKey(g.Key)) b.Book.Add(type, name);
        string who = b.Teams ? "teams" : "players";
        Note($"FM's figures of {who}: {b.Types.Count} listed in {(now - b.From) * 1000:0} ms (groups: {(b.Groups == "" ? "not named" : b.Groups)}): {(b.Names.Count == 0 ? $"none named, the known ones used (not answered: {b.A.Missing})" : string.Join(", ", b.Names.OrderBy(q => q.Key).Select(q => q.Key + " " + q.Value)))}");
        if (b.Book.Strange.Count > 0) Note($"shown under FM's own names, of {who}: {string.Join(", ", b.Book.Strange)}");
        b.A.End(); b.At.Clear();
        if (b.Names.Count == 0) _said = true;
    }

    // ---- what is asked of a competition -----------------------------------------------------------------------------------------------------------------------------------------------

    private static Reading Start(TypedValue comp, float now, int index)
    {
        var r = new Reading { Comp = comp, From = now, BatchAt = now, Index = index, Chosen = false, Busy = true };
        var a = r.A; var f = r.F; f.Comp.Ref = comp.Get();
        a.At = r.At = PlaceOf(comp);
        a.Named(comp, "", f.Comp, 2);
        a.List(comp, "CreatedStagesWithStats", rows =>
        {
            r.StagesIn = true; r.Stages.Clear();
            for (int i = 0; i < rows.Count; i++)
            {
                int k = i; r.Stages.Add(("", -9, rows[i]));
                a.Text(rows[k], "Name", s => r.Stages[k] = (s, r.Stages[k].Index, r.Stages[k].Row)); a.Num(rows[k], "StageIndex", n => r.Stages[k] = (r.Stages[k].Name, (int)n, r.Stages[k].Row));
            }
        }, most: 40);
        bool once = false;
        a.Ask(comp, "CurrentStageAllowGroupStage", v =>
        {
            if (once || v.Get() == null) return;
            once = true;
            var stage = Fm.Rewrap(v);
            a.Text(stage, "Name", s => r.StageName = s);
            a.Num(stage, "StageType", n => { if ((int)n == 2) Rows(a, stage, "LeagueTable", r.Table); });
        });
        return r;
    }
    private static void Rows(ClubAsk a, TypedValue from, string path, List<CompRow> into, bool counts = true) =>
        a.List(from, path, rows => { into.Clear(); foreach (var row in rows) into.Add(CompSite.Row(a, row)); }, counts, most: 64);

    // Which stage the figures are of: the one with the table, the only one, or all of a cup's rounds together
    private static void Choose(Reading r)
    {
        var f = r.F; var l = r.Stages.Where(s => s.Name != "" && s.Index > -9).ToList();
        f.Stages.Clear();
        foreach (var s in l) f.Stages.Add((s.Name, s.Index));
        if (l.Count > 1) f.Stages.Add(("All stages", -1));
        if (r.Index == -2) r.Index = CompStatsPlan.StageOf(f.Stages, r.StageName, r.Table.Count > 0);
        f.Stage = Math.Max(0, f.Stages.FindIndex(s => s.Index == r.Index));
        if (l.FirstOrDefault(s => s.Index == r.Index) is { Row: { } row } && l.Count > 1 && !(r.Table.Count > 0 && f.Stages[f.Stage].Name == r.StageName))
        {
            // the table of another stage than the present one, where FM has it
            Rows(r.A, row, "LeagueTable", r.Table2, false); Rows(r.A, row, "Stage.LeagueTable", r.Table2, false);
        }
    }

    private static void Follow(Reading r, float now, long until)
    {
        r.A.Pump(until);
        var f = r.F;
        if (!Books[0].Done || !Books[1].Done) return;
        f.ManBook = Books[0].Book; f.TeamBook = Books[1].Book;
        if (r.Index == -2 || !r.Tried)
        {
            // the stages and the table come first
            bool named = r.StagesIn && r.Stages.All(s => s.Name != "" && s.Index > -9);
            if (!r.A.Empty || !(r.A.AllIn || now - r.From > 0.35f && named || now - r.From > 1.2f)) return;
            r.Tried = true;
            Choose(r);
        }
        Want(r, now);
        if (!r.Busy) { if (!f.Settled) { f.Settled = true; r.Bump++; } return; }
        foreach (var l in r.Lists.ToList()) if (!l.Done && l.Rows > 0 && l.Open <= 0) Take(r, l);
        // drawn as it comes in, once it is known who has played how much
        if (now - r.SaidAt >= Pause && r.Lists.Any(l => l.Done) && r.Lists.All(l => l.Done || !l.Clock)) { r.SaidAt = now; Whole(r); r.Bump++; }
        // over when all is in, or when nothing more comes: never while answers are still coming, half a list would mislead
        int mark = r.A.Version + r.A.Count;
        if (mark != r.Was || !r.A.Empty) { r.Was = mark; r.StillAt = now; }
        if (!r.A.Empty || !r.A.AllIn && now - r.StillAt < (r.Lists.All(l => l.Done) ? 0.12f : Quiet) && now - r.BatchAt < Cap) return;
        foreach (var l in r.Lists.ToList()) if (!l.Done) Take(r, l);
        if (r.Lists.Any(l => !l.Done)) return;           // read again another way (Take)
        Whole(r);
        r.Asks += r.A.Count; r.Batches++;
        if (_pages < 14) Note($"{f.Comp.Name}, stage {r.Index}: {r.Lists.Count} lists in after {(now - r.BatchAt) * 1000:0} ms ({r.A.Count} asks): {string.Join(", ", r.Lists.Select(l => Name(l) + " " + l.Got.Count))}; {f.Teams.Count} teams, {f.Players.Count} players, {f.Players.Count(p => p.Minutes > 0)} with minutes, table {(f.Table ? "yes" : "no")}; not answered: {r.A.Missing}");
        r.A.End(); r.A = new ClubAsk(Part) { At = r.At }; r.Lists.Clear();
        r.Busy = false;
        Want(r, now);                                    // a tab pressed meanwhile, or what follows from what came
        if (r.Busy) return;
        f.Settled = true; r.Bump++;
        if (r == _r) Keep(r);
    }

    // Every figure the page on show needs and that was not asked for yet
    private static void Want(Reading r, float now)
    {
        var f = r.F; int before = r.Lists.Count;
        void Ask_(string key, bool teams, bool per90, bool clock = false)
        {
            var b = f.Book(teams);
            if (!(per90 ? b.Per90 : b.Total).TryGetValue(key, out int type)) return;
            var l = new List_ { Key = key, Teams = teams, Per90 = per90, Clock = clock, Type = type };
            if (!r.Asked.Add(Name(l))) return;
            r.Lists.Add(l);
            Read(r, l);
        }
        void Man(string key)
        {
            var b = f.ManBook; bool timed = ClocksIn(b).Length > 0;
            if (b.Total.ContainsKey(key)) { Ask_(key, false, false); if (!timed) Ask_(key, false, true); } else Ask_(key, false, true);
        }
        var men = CompStatsPlan.Needs(f, Pick, false); var teams = CompStatsPlan.Needs(f, Pick, true);
        var sums = teams.Where(k => !f.TeamBook.Has(k) && Sums(k)).ToList();
        bool games = !f.Table && (Pick.Page == 0 || Pick.Page == 2 && Pick.FigTeams) && (f.TeamGot.Count > 0 || r.Table.Count == 0);
        if (men.Count > 0 || sums.Count > 0 || games) foreach (string k in ClocksIn(f.ManBook)) { Ask_(k, false, false, true); Ask_(k, false, true, true); }
        foreach (string k in teams) if (f.TeamBook.Total.ContainsKey(k)) Ask_(k, true, false); else if (f.TeamBook.Per90.ContainsKey(k)) Ask_(k, true, true); else if (Sums(k)) Man(k);
        foreach (string k in men) Man(k);
        if (men.Count > 0 && ClocksIn(f.ManBook).Length == 0) Man("apps");
        if (r.Lists.Count == before) return;
        if (!r.Busy || before == 0) { r.Busy = true; r.BatchAt = r.StillAt = now; }
        f.Settled = false;
    }

    // What came along with FM's row is taken from it, anything else is asked for
    private static void Get(ClubAsk a, TypedValue row, string name, Action<TypedValue> sink, ClubAsk.Place at)
    {
        try { if (row.Get()?.TryCast<Record>() is { } rec && Charts.Id(name) is var id && rec.ContainsKey(id) && rec[id] is { } v && v.Get() != null) { sink(v); return; } }
        catch { }
        a.Ask(row, name, sink, true, at);
    }

    private static void Read(Reading r, List_ l)
    {
        var a = r.A;
        l.From = PlaceOf(r.Comp, ("type", TypedValue.Create(l.Type)), ("stage", TypedValue.Create(r.Index)));
        string list = l.Teams ? "TeamStats.Teams" : "PlayerStats.Players", who = l.Teams ? "Team" : "Player";
        bool text = l.Teams || _text;
        a.List(r.Comp, list, rows =>
        {
            // FM may give an empty list first, or a longer one after it
            if (l.Done || rows.Count <= l.Rows) return;
            int go = ++l.Go; l.Got.Clear(); l.At.Clear(); l.Said.Clear();
            l.Rows = rows.Count; l.Open = rows.Count * 2 + (text ? 0 : Math.Min(3, rows.Count));
            for (int i = 0; i < rows.Count; i++)
            {
                TypedValue row = rows[i], man = null; double v = double.NaN; int k = i; bool put = false, one = false, two = false, three = false;
                void Both()
                {
                    if (put || man == null || double.IsNaN(v) || go != l.Go) return;
                    put = true; l.Got.Add((man, v)); l.At[k] = v;
                }
                Get(a, row, who, x => { if (one || go != l.Go) return; one = true; l.Open--; man = Fm.Rewrap(x); Both(); if (man != null) Know_(r, l.Teams, man, row, l.From); }, l.From);
                if (text) a.Text(row, l.Teams ? "StatValue.DisplayValue" : "StatValue", s => { if (two || go != l.Go) return; two = true; l.Open--; v = CompStatsPlan.Number(s); Both(); }, true, l.From);
                else
                {
                    a.Num(row, "StatValueFloat", n => { if (two || go != l.Go) return; two = true; l.Open--; v = n; Both(); }, true, l.From);
                    if (i < 3) a.Text(row, "StatValue", s => { if (three || go != l.Go) return; three = true; l.Open--; l.Said.Add((s, k)); }, true, l.From);      // what FM writes for the same: whether they agree
                }
            }
        }, true, l.From, l.Teams ? MostTeams : MostMen);
    }

    // A player or team seen for the first time: who it is
    private static void Know_(Reading r, bool team, TypedValue who, TypedValue row, ClubAsk.Place at)
    {
        var id = ClubAsk.Record(who);
        if (id.Kind < 0) return;
        if (team) { Team(r, who, id).Item2 = true; return; }
        if (r.Men.ContainsKey(id)) return;
        var p = r.Men[id] = new CsPlayer();
        r.A.Named(who, "", p.Who);
        r.A.Num(who, League.PositionField, n => { int b = RecruitRule.Base((int)n); p.Pos = b == 0 ? "" : League.For(b & -b)?.Short ?? ""; });
        Get(r.A, row, "Team", x => { if (p.Team != null || Fm.Rewrap(x) is not { } t || ClubAsk.Record(t) is not { Kind: >= 0 } k) return; p.Team = Team(r, t, k).Item1; }, at);
    }
    private sealed class Pair_ { public CsTeam Item1; public bool Item2; }
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<CsTeam, Pair_> InList = new();
    private static Pair_ Team(Reading r, TypedValue who, (int, int) id)
    {
        if (!r.Teams.TryGetValue(id, out var t))
        {
            t = r.Teams[id] = new CsTeam();
            r.A.Named(who, "", t.Who); r.A.Text(who, "ShortName", s => t.Who.Brief = s, false);
            t.Ours = ClubOurs.Team != null && Same(ClubOurs.Team, who);
            InList.Add(t, new Pair_ { Item1 = t });
        }
        return InList.TryGetValue(t, out var q) ? q : new Pair_ { Item1 = t };
    }

    // A list that is whole: into the players' or teams' figures
    private static void Take(Reading r, List_ l)
    {
        double k = 1;
        if (!l.Teams && !_text)
        {
            var pairs = l.Said.Where(s => l.At.ContainsKey(s.At)).Select(s => (Text: CompStatsPlan.Number(s.Text), Plain: l.At[s.At])).ToList();
            k = CompStatsPlan.Unit(pairs);
            if (double.IsNaN(k) || l.Got.Count == 0 && l.Rows > 0 && l.Said.Any(s => !double.IsNaN(CompStatsPlan.Number(s.Text))))
            {
                Note($"{Name(l)}: FM's plain numbers are not what it writes ({string.Join(", ", pairs.Take(3).Select(p => p.Text + " and " + p.Plain))}): what it writes is read");
                _text = true;
                foreach (var x in r.Lists) if (!x.Done && !x.Teams) { x.Rows = -1; x.Open = 0; x.Got.Clear(); x.At.Clear(); x.Said.Clear(); Read(r, x); }
                return;
            }
        }
        l.Done = true;
        foreach (var (who, v) in l.Got)
        {
            var id = ClubAsk.Record(who); double x = v * k;
            if (l.Teams) { if (r.Teams.TryGetValue(id, out var t)) (l.Per90 ? t.P : t.V)[l.Key] = x; continue; }
            if (!r.Men.TryGetValue(id, out var p)) continue;
            if (l.Clock)
            {
                if (!r.Clocks.TryGetValue(id, out var c)) r.Clocks[id] = c = new[] { double.NaN, double.NaN, double.NaN, double.NaN };
                int at = Math.Max(0, Array.IndexOf(ClocksIn(r.F.ManBook), l.Key)) * 2 + (l.Per90 ? 1 : 0);
                if (at < 4) c[at] = x;
                if (l.Per90) continue;
            }
            (l.Per90 ? p.P : p.V)[l.Key] = x;
        }
        if (l.Clock && l.Per90) return;
        (l.Teams ? r.F.TeamGot : r.F.ManGot).Add(l.Key);
        if (l.Clock) r.Asked.Add("man:" + l.Key);        // the same list: not read twice
    }

    // From the answers to what the pages say
    private static void Whole(Reading r)
    {
        var f = r.F;
        foreach (var (id, c) in r.Clocks) if (r.Men.TryGetValue(id, out var p)) { double m = Minutes(c[0], c[1]); p.Minutes = double.IsNaN(m) ? Minutes(c[2], c[3]) : m; }
        // a team FM gives in two ways (its players' and its own list's) is one
        var named = r.Teams.Values.Where(t => t.Who.Is && InList.TryGetValue(t, out var q) && q.Item2).GroupBy(t => t.Who.Name).ToDictionary(g => g.Key, g => g.First());
        foreach (var p in r.Men.Values) if (p.Team != null && named.TryGetValue(p.Team.Who.Name, out var one) && one != p.Team) { one.Ours |= p.Team.Ours; p.Team = one; }
        f.Players.Clear(); f.Players.AddRange(r.Men.Values.Where(p => p.Who.Is));
        if (f.Players.Count > 0) f.PlayersIn = true;
        var listed = r.Teams.Values.Where(t => t.Who.Is && InList.TryGetValue(t, out var q) && q.Item2).ToList();
        f.Teams.Clear(); f.Teams.AddRange(listed.Count > 0 ? listed : r.Teams.Values.Where(t => t.Who.Is));
        if (f.Teams.Count > 0) f.TeamsIn = true;
        // the table, if it is these teams' and this stage's
        var table = r.Table2.Count > 0 ? r.Table2 : f.Stages.Count <= 1 || f.Stages[f.Stage].Name == r.StageName ? r.Table : new List<CompRow>();
        f.Table = CompStatsPlan.Join(f, table);
        if (!f.Table)
        {
            var by = f.Players.Where(p => p.Team != null).GroupBy(p => p.Team).ToDictionary(g => g.Key, g => Games(g.Select(p => p.Minutes)));
            foreach (var t in f.Teams) if (by.TryGetValue(t, out double g)) t.Games = g;
        }
        CompStatsPlan.Sum(f);
    }

    // ---- on screen ------------------------------------------------------------------------------------------------------------------------------------------------------------------------

    private static void Clicked(string what)
    {
        if (_r == null || !Stage.On) return;
        try
        {
            if (what.StartsWith("stage:"))
            {
                Pick.Menu = ""; _built = -1; _pressed = ++_press;
                if (int.TryParse(what.Substring(6), out int i) && i >= 0 && i < _r.F.Stages.Count && i != _r.F.Stage)
                {
                    var was = _r; bool own = !was.Chosen;
                    Begin(was.Comp, Time.realtimeSinceStartup, was.F.Stages[i].Index);
                    if (own || _r != was) _r.Chosen = !Seen.Any(q => q == _r && !q.Chosen);
                    foreach (var s in was.F.Stages) if (_r.F.Stages.Count < was.F.Stages.Count) _r.F.Stages.Add(s);
                    _r.F.Stage = i; _r.F.Comp = was.F.Comp;
                }
                return;
            }
            if (!CompStatsPlan.Press(_r.F, Pick, what)) return;
            if (_next != null) _r.F.Settled = false;         // being read again: what is new on the page comes with that
            _built = -1; _pressed = ++_press;
        }
        catch (Exception e) { Note($"{what}: {Hover.FirstLine(e.Message)}"); }
    }

    private static void Paint(float now)
    {
        var f = _r.F;
        // the first drawing once the figures of the page are in, or it is time to show that they are being read; then with each click and as more is in
        if (!_shown && !f.Settled && !(Pick.Page == 0 && f.TeamGot.Contains("xg") && f.TeamGot.Contains("xga") && f.TeamsIn) && now - _openedAt < FirstAt) return;
        bool due = _built < 0 || _built != _r.Bump && now - _drawnAt >= 0.05f;
        if (due && !(_built >= 0 && Stage.View.Busy))
        {
            _built = _r.Bump; _drawnAt = now;
            Stage.View.Show(CompStatsPlan.Build(f, Pick, Stage.W, Stage.H));
        }
        bool pressed = _pressed > 0;
        if (!Stage.View.Pump(!_shown ? 6 : pressed ? 5 : 2)) return;
        if (f.Settled) _pressed = 0;
        if (_shown) return;
        _shown = true; _faults = 0;
        if (_pages++ < 14) Note($"{f.Comp.Name}: shown {(now - _openedAt) * 1000:0} ms after FM's page, {Stage.W:0} x {Stage.H:0}, {Stage.View.Made} elements{(_held ? "" : ", in view")} ({(f.Settled ? "all in" : "still reading")}{(_said ? ", FM listed no figures" : "")})");
    }
}
