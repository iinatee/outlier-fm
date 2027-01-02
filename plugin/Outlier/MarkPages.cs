using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using FM.UI;
using SI.Bindable;
using SI.Core;
using UnityEngine;
using UnityEngine.AddressableAssets;

namespace Outlier;

// 0.12: the page that is open, as a bookmark of his own, and such a page opened again (Marks.cs; the owner, 23 Dec 03:32: "custom
// bookmarks, ie a specific screen in the game").
//  * FM's Back button keeps every page that was open with what it was opened for (PanelHistoryManager), and opens one again with a
//    fresh place that holds those under their names. The same is done here, with what can be kept: a club, player, competition and
//    so on by its number in FM's database, our own by name (so it is always ours), and plain values. A page that needs something
//    that only lives while the game runs (a match, a tactic, an offer) is turned down.
//  * 0.13: what a page needs is in a table made from FM's own files (PageTable.cs), and a page that can't be read whole isn't kept.
//  * A number of FM's database only means the same thing in the career it was made in, and may be given to someone else there. So
//    such a page is only shown in its own career, and the game is asked for the unique number before it is opened.
internal static class MarkPages
{
    internal sealed class Found
    {
        public MarkBook.Page Page;                       // null: it can't be a bookmark
        public string Why = "";                          // then why
        public MarkBook.Page Next;                       // about the next opponent now: the same page, for whoever that is then
        public readonly List<(int Arg, TypedValue Of)> Ask = new();
        public string Said = "";                         // what was read, for the log
    }

    private static Dictionary<uint, PageTable.Row> _table;
    private static int _notes;
    private static void Note(string s) { if (_notes++ < 40) Out.Line("marks: " + s); }

    private static PageTable.Row Where(uint uid)
    {
        if (_table == null)
        {
            using var s = typeof(MarkPages).Assembly.GetManifestResourceStream("Outlier.data.pages.txt");
            using var r = new StreamReader(s);
            _table = PageTable.Read(r);
        }
        return _table.TryGetValue(uid, out var row) ? row : null;
    }
    internal static PageTable.Need[] Needs(uint uid) => Where(uid)?.Needs;
    internal static string Guid(uint uid) => Where(uid)?.Guid;      // FM's name of its file

    // ---- what a page is about (PagePicture, after 0.40) ----------------------------------------------------------------------------

    private static Dictionary<string, uint> _numbers;
    // FM's number of a full page, by where FM keeps it. 0: a card, a menu or a page that isn't known
    internal static uint Uid(string guid)
    {
        if (string.IsNullOrEmpty(guid)) return 0;
        Where(0);
        _numbers ??= _table.GroupBy(x => x.Value.Guid).ToDictionary(g => g.Key, g => g.First().Key);
        return _numbers.TryGetValue(guid, out uint uid) ? uid : 0;
    }

    // One value in words that are the same for the same one: null for what only lives while the game runs, "" for nothing
    private static string Said(TypedValue v)
    {
        if (v == null || v.IsNull) return "";
        if (ClubAsk.Record(v) is { Kind: >= 0 } r) return r.No < 0 ? null : FormattableString.Invariant($"{r.Kind}:{r.No}");
        return Plain(v) is { } p ? p.Value == "" ? "" : p.Kind + p.Value : null;
    }

    // As FM is asked to open it (PanelManager.OpenPanel): a value is copied from its place or stands in for it, or a name is only another one for a value given beside it
    internal static string Asks(uint uid, Il2CppSystem.Collections.Generic.List<SI.Bindable.Events.IOpenPanelEvent.Argument> args)
    {
        if (Where(uid) is not { } row) return null;
        var given = new Dictionary<string, string>(); var other = new List<(string Name, string Path)>();
        for (int i = 0; args != null && i < args.Count; i++)
        {
            if (args[i] is not { } a || a.name is not { Length: > 0 } name) continue;
            if (a.method == BindMethod.Remap) { other.Add((name.ToLowerInvariant(), a.path ?? "")); continue; }
            var key = a.key; string s = "";
            if (key.IsValid()) s = Said(Fm.B.Get(ref key));
            given[name.ToLowerInvariant()] = s;
        }
        foreach (var (name, path) in other) given[name] = given.TryGetValue(path.ToLowerInvariant(), out string s) ? s : null;
        return PagePictureRule.Id(uid, row.Needs.Select(n => (n.Name, n.Must)), given);
    }

    // PageKeep, after 0.51.0: each of those by itself. Null in one: it can't be told, or the page needs it and it isn't there
    internal static List<PageKeepRule.Given> Given(uint uid, Il2CppSystem.Collections.Generic.List<SI.Bindable.Events.IOpenPanelEvent.Argument> args)
    {
        if (Where(uid) is not { } row) return null;
        var o = new List<PageKeepRule.Given>();
        for (int i = 0; args != null && i < args.Count; i++)
        {
            if (args[i] is not { } a) continue;
            string name = a.name ?? "";
            if (a.method == BindMethod.Remap) { o.Add(new(name, true, a.path is { Length: > 0 } path ? path : null)); continue; }
            var key = a.key; var v = key.IsValid() ? Fm.B.Get(ref key) : null; string s = Told(v);
            if (s == null) Note($"page {uid} is asked for with a {name} that can't be told: {Type(v)}");
            o.Add(new(name, false, s == "" && row.Needs.Any(n => n.Must && n.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) ? null : s));
        }
        foreach (var n in row.Needs) if (n.Must && !o.Exists(g => n.Name.Equals(g.Name, StringComparison.OrdinalIgnoreCase))) o.Add(new(n.Name, false, null));
        return o;
    }
    // and what an open page has under such a name by now
    internal static string Now(Bindings.Key open, string name)
    {
        var span = Fm.Span(name); if (!Fm.B.Exists(ref open, ref span)) return "";
        var at = Bindings.MakeKey(ref open, ref span); return Told(Fm.B.Get(ref at));
    }
    // After 0.53.0: FM has numbers of other sizes than a bookmark keeps. Player Database is asked for with FM's own const.One, and in every log so far that "can't be told"
    private static string Told(TypedValue v)
    {
        if (Said(v) is { } s) return s;
        try { if (v.TryCast<NumericTypedValue>() != null && ClubAsk.Number(v) is var d && !double.IsNaN(d)) return "n" + d.ToString("R", CultureInfo.InvariantCulture); } catch { }
        return null;
    }
    private static string Type(TypedValue v) { try { return $"{v.DataType?.FullName} {v.AsString()}"; } catch { return "?"; } }

    // An open page has what it was asked for beside it, by the same names: is that this? Of two asked for right after each other the wrong one could be taken for it
    internal static bool Agrees(Bindings.Key open, uint uid, string key)
    {
        if (Where(uid) is not { } row || !open.IsValid()) return true;
        foreach (var need in row.Needs)
        {
            var span = Fm.Span(need.Name);
            if (!Fm.B.Exists(ref open, ref span)) continue;
            var at = Bindings.MakeKey(ref open, ref span);
            if (PagePictureRule.Denies(key, need.Name, Said(Fm.B.Get(ref at)))) return false;
        }
        return true;
    }

    // As FM noted it for its Back button: of the page that is open now, if its history is there
    internal static string Held(PanelHistoryManager history, int at, uint uid, uint identifier)
    {
        var list = history?.m_history; int n = list?.Count ?? 0;
        if (Where(uid) is not { } row || at < 0 || at >= n) return null;
        var node = list[at]; if (node.PanelID != uid || node.Identifier != identifier) return null;
        var given = new Dictionary<string, string>(); var args = node.Arguments;
        for (int i = 0; args != null && i < args.Count; i++)
            if (args[i] is { Parent: 0xFFFF } a && a.Name is { Length: > 0 } name && !MarkBook.Tab(name)) given[name.ToLowerInvariant()] = Said(a.Value);
        return PagePictureRule.Id(uid, row.Needs.Select(x => (x.Name, x.Must)), given, false);
    }

    // The page an entry of FM's history is, if it is a full one: its numbers, and whether it stands open still (then nothing is made for it)
    internal static (uint Uid, uint Identifier, bool Open) Entry(PanelHistoryManager history, int at)
    {
        var list = history?.m_history;
        if (list == null || at < 0 || at >= list.Count) return default;
        var node = list[at]; if (!Pages.Contains(node.Layer?.Name ?? "")) return default;
        uint uid = node.PanelID;
        return (uid, node.Identifier, ManualSingleton<PanelManager>.Instance.TryGetPanel(uid, out var up) && up != null && up.Identifier == node.Identifier);
    }

    // ---- our own -----------------------------------------------------------------------------------------------------------------

    private static readonly (string Name, string Path)[] Ours =
    {
        ("human", "game.GameCurrentManager"), ("team", "game.GameCurrentManager.Team"), ("club", "game.GameCurrentManager.Club"),
        ("container", "game.GameCurrentManager.Team.TeamContainer"), ("opponent", "game.GameCurrentManager.Team.NextMatchOpponent"),
    };
    private static readonly Dictionary<string, TypedValue> Mine = new();
    private static float _askedAt = -100f;
    internal static string Career = "";                 // which one this is (CareerName); "" until the game has said
    private static int _careerTries, _gen;
    private static float _careerAt, _jobsFrom = -1f, _jobsAt;
    private static string _day = "", _start = "";
    private static ClubAsk _asks; private static List<Post> _posts = new();
    private sealed class Post { public string Club = "", No = ""; public int From; }
    private const float JobsBy = 5f;

    // The manager, team, club and team's squad that are ours, as Asks says them
    private static HashSet<string> _own;
    internal static ICollection<string> Own
    {
        get
        {
            if (_own != null) return _own;
            var o = new HashSet<string>(); foreach (var (name, _) in Ours) if (name != "opponent" && Mine.TryGetValue(name, out var v) && Said(v) is { Length: > 0 } s) o.Add(s);
            return _own = o;
        }
    }

    internal static void NewSave() { Mine.Clear(); _own = null; _askedAt = -100f; Career = _day = _start = ""; _careerTries = 0; _careerAt = _jobsAt = 0f; _jobsFrom = -1f; _gen++; _asks?.End(); _asks = null; _going = null; _late.Clear(); }

    // Asked again whenever it is about to matter: the club may have changed. The last answer stands until then.
    internal static void Refresh(float now)
    {
        if (now - _askedAt < 1f) return;
        _askedAt = now;
        foreach (var (name, path) in Ours) Fm.Once(path, v => { if (Kind(v) >= 0) { Mine[name] = Fm.Rewrap(v); _own = null; if (name is "human" or "team") SaveLoad.Who(name == "human" ? "manager" : name, $"{Kind(v)}:{Index(v)}"); } else if (name == "opponent") Mine.Remove(name); });
    }

    // One of ours, as FM handed it over, and in the words of a kept page (Said). Null: FM hasn't said
    internal static (TypedValue Value, string Words)? Ours_(string name) => Mine.TryGetValue(name, out var v) && Said(v) is { Length: > 0 } s ? (v, s) : null;

    private static int Kind(TypedValue v) => ClubAsk.RecordKind(v);
    private static int Index(TypedValue v) { try { return v?.Get()?.TryCast<DatabaseRecordReference>()?.Index ?? -1; } catch { return -1; } }
    private static bool Same(TypedValue a, TypedValue b) => Kind(a) is var k && k >= 0 && k == Kind(b) && Index(a) == Index(b);

    // ---- the page that is open ---------------------------------------------------------------------------------------------------

    private static readonly HashSet<string> Pages = new() { "ReportBody", "MenuBody", "Report" };

    // at: where FM's history stands. main: the page's name in the bar. Null: no page there
    internal static Found Now(PanelHistoryManager history, int at, string main)
    {
        var list = history?.m_history;
        int n = list?.Count ?? 0;
        if (at < 0 || at >= n) at = n - 1;
        for (int i = at; i >= 0 && i > at - 12; i--)
        {
            var node = list[i];
            if (!Pages.Contains(node.Layer?.Name ?? "")) continue;      // a pop-up over the page
            return Read(history, node, main);
        }
        return null;
    }

    // 0.19: the number of the page that FM has just begun to open, and whether the number alone says which page it is (it is about no
    // club, player... of its own). What it is about is only there once the page is. 0: no page there
    internal static (uint Uid, bool Whole) Next(PanelHistoryManager history, int at)
    {
        var list = history?.m_history;
        int n = list?.Count ?? 0;
        if (at < 0 || at >= n) at = n - 1;
        for (int i = at; i >= 0 && i > at - 12; i--)
        {
            var node = list[i];
            if (!Pages.Contains(node.Layer?.Name ?? "")) continue;
            uint uid = node.PanelID;
            return (uid, Where(uid) is { } row && row.Needs.All(x => MarkBook.Word(x.Name) == null));
        }
        return default;
    }

    private static Found Read(PanelHistoryManager history, PanelHistoryNode node, string main)
    {
        uint uid = node.PanelID;
        var f = new Found();
        if (Where(uid) is not { } row) { f.Why = "This page can't be a bookmark"; return f; }
        var p = new MarkBook.Page { Uid = uid, Guid = row.Guid, Career = Career };
        var open = KeyOf(node, uid);
        var args = node.Arguments;
        PanelHistoryNode.Argument Noted(string name)
        {
            for (int i = 0; args != null && i < args.Count; i++)
                if (args[i] is { } a && a.Parent == 0xFFFF && name.Equals(a.Name, StringComparison.OrdinalIgnoreCase)) return a;      // the others are parts of another value
            return null;
        }
        var of = new Dictionary<string, TypedValue>();
        bool next = false;
        MarkBook.Got On(string name)
        {
            bool there = false;
            var v = Value(name, open, Noted(name), ref there);
            if (v == null || v.IsNull) return new(there ? MarkBook.State.Nothing : MarkBook.State.Absent);
            if (Kind(v) is var k && k >= 0)
            {
                string own = Mine.FirstOrDefault(m => m.Key != "opponent" && Same(m.Value, v)).Key;
                if (own != null) return new(MarkBook.State.Kept, 'm', own);
                if (Make(k, Index(v)) == null) return new(MarkBook.State.Live);
                if (Mine.TryGetValue("opponent", out var o) && Same(o, v)) next = true;
                of[name] = v;
                return new(MarkBook.State.Kept, 'r', FormattableString.Invariant($"{k}:{Index(v)}:"));
            }
            return Plain(v) is { } s ? new(MarkBook.State.Kept, s.Kind, s.Value) : new(MarkBook.State.Live);
        }
        var got = MarkBook.Take(row.Needs, On);
        f.Said = got.Said + (open.IsValid() ? "" : " (from FM's history only)");
        if (got.Why != "") { f.Why = got.Why; return f; }
        p.Args.AddRange(got.Args);
        for (int i = 0; i < p.Args.Count; i++) if (p.Args[i].Kind == 'r') f.Ask.Add((i, of[p.Args[i].Name]));
        // which tab is open, where the page notes that without needing it
        for (int i = 0; args != null && i < args.Count; i++)
        {
            string name = args[i].Name; bool there = false;
            if (args[i].Parent != 0xFFFF || !MarkBook.Tab(name) || row.Needs.Any(n => n.Name.Equals(name, StringComparison.OrdinalIgnoreCase))) continue;
            if (Value(name, open, args[i], ref there) is { IsNull: false } v && Plain(v) is { } s) p.Args.Add(new(name, s.Kind, s.Value));
        }
        string words = history.ComposeRowLabel(ref node) ?? "";
        p.Title = MarkBook.Title(Fm.Text(words) ?? "", !p.OfOne, main);
        if (p.Title == "") p.Title = "Bookmark";
        f.Page = p;
        if (next && p.Args.Count(a => a.Kind == 'r') == 1)
        {
            f.Next = new MarkBook.Page { Uid = uid, Guid = p.Guid };
            f.Next.Args.AddRange(p.Args.Select(a => a.Kind == 'r' ? new MarkBook.Arg(a.Name, 'm', "opponent") : a));
            f.Next.Title = MarkBook.Clean("Next opponent: " + (p.Title.IndexOf(": ", StringComparison.Ordinal) is > 0 and var c ? p.Title[(c + 2)..] : p.Title));
        }
        return f;
    }

    // The page itself, by its number: FM's history has no more than a reference to it (its m_panelID is empty, see PageTable). Another
    // opening of the same page isn't it.
    private static Bindings.Key KeyOf(PanelHistoryNode node, uint uid)
    {
        try
        {
            if (!ManualSingleton<PanelManager>.Instance.TryGetPanel(uid, out var up) || up == null) Note($"page {uid} is not among FM's open pages");
            else if (up.Identifier != node.Identifier) Note($"page {uid} is open as {up.Identifier}, in the history as {node.Identifier}");
            else return up.Key;
        }
        catch (Exception e) { Note($"the open page {uid} could not be looked up: " + Settings.FirstLine(e.Message)); }
        return default;
    }

    // As it stands on the page now (its tab may have been changed since), else as FM noted it. there: the page has the name, if
    // with nothing in it
    private static TypedValue Value(string name, Bindings.Key open, PanelHistoryNode.Argument a, ref bool there)
    {
        try
        {
            if (open.IsValid())
            {
                var span = Fm.Span(name);
                var at = Fm.B.FindNodeWithName(ref open, ref span);
                if (at.IsValid()) { there = true; if (Fm.B.Get(ref at) is { } v && !v.IsNull) return v; }
            }
        }
        catch { }
        if (a == null) return null;
        there = true;
        try { var alias = a.AbsoluteAlias; if (alias.IsValid() && Fm.B.Get(ref alias) is { } v && !v.IsNull) return v; } catch { }
        try { return a.Value; } catch { return null; }
    }

    private static (char Kind, string Value)? Plain(TypedValue v)
    {
        string type, s;
        try { type = v.DataType?.FullName; s = v.AsString() ?? ""; } catch { return null; }
        switch (type)
        {
            case "System.String": return ('s', s);
            case "System.Boolean": return ('b', ClubAsk.Yes(v) ? "1" : "0");
            case "System.Int32": case "System.UInt32": case "System.Single":
                double d = ClubAsk.Number(v);
                return double.IsNaN(d) ? null : (type == "System.Int32" ? 'i' : type == "System.UInt32" ? 'u' : 'f', d.ToString("R", CultureInfo.InvariantCulture));
            default: return null;
        }
    }

    // ---- its unique numbers, for the check when it is opened ----------------------------------------------------------------------

    private static readonly List<(MarkBook.Page Page, int Arg, string Unique)> _late = new();

    internal static void Number(Found f)
    {
        var p = f.Page;
        Note($"kept page {p.Uid}: {f.Said}");
        foreach (var (arg, of) in f.Ask) Fm.Request(Fm.Rewrap(of), "UniqueId", v => { if (ClubAsk.Str(v) is { Length: > 0 } s) _late.Add((p, arg, s)); });
    }

    // True: a kept page got its numbers, so the file is to be written
    internal static bool Numbered()
    {
        if (_late.Count == 0) return false;
        foreach (var (p, i, s) in _late)
        {
            var r = p.Args[i].Record;
            p.Args[i] = new(p.Args[i].Name, 'r', FormattableString.Invariant($"{r.Kind}:{r.Index}:{s}"));
        }
        _late.Clear();
        return true;
    }

    // ---- opening one ---------------------------------------------------------------------------------------------------------------

    private sealed class Going
    {
        public MarkBook.Page Page; public Action<string> Done; public float From;
        public readonly Dictionary<int, TypedValue> Of = new();
        public readonly Dictionary<int, string> Unique = new();
        public readonly List<(Bindings.Key, Bindings.ValueChangedCallback)> Asks = new();
    }
    private static Going _going;

    private static Il2CppSystem.Object Make(int kind, int index) => index < 0 ? null : kind switch
    {
        1 => new PersonReference(index), 3 => new ClubReference(index), 5 => new ContinentReference(index), 9 => new NationalTeamContainerReference(index),
        10 => new NationReference(index), 24 => new TeamReference(index), 25 => new CompReference(index), _ => null,
    };

    // done: "" once FM was told to open it, else why it wasn't
    internal static void Open(MarkBook.Page p, Action<string> done, float now)
    {
        if (_going != null) Fm.Release(_going.Asks);
        var g = _going = new Going { Page = p, Done = done, From = now };
        _askedAt = -100f; Refresh(now);
        for (int i = 0; i < p.Args.Count; i++)
        {
            if (p.Args[i].Kind != 'r') continue;
            int at = i; var r = p.Args[i].Record;
            if (Make(r.Kind, r.Index) is not { } o) { _going = null; done("That page is no longer there"); return; }
            var v = Fm.AsTyped(o);
            g.Of[i] = v;
            g.Asks.Add(Fm.Request(v, "UniqueId", x => { if (ClubAsk.Str(x) is { Length: > 0 } s) g.Unique[at] = s; }));
        }
    }

    // Which career this is: the day it was made, and the jobs its manager has had (CareerName says why). Once after a load. Where FM doesn't tell the jobs in time, the day has to do
    private static void Which(float now)
    {
        if (_day == "")
        {
            if (_careerTries >= 6 || now < _careerAt) return;
            _careerTries++; _careerAt = now + 2f; int gen = _gen;
            Fm.Once("game.DateCreated", v => { if (gen == _gen && ClubAsk.Str(v) is { Length: > 0 } s) _day = s; });
            Fm.Once("game.GameStartDate", v => { if (gen == _gen && ClubAsk.Str(v) is { Length: > 0 } s) _start = s; });
            _askedAt = -100f; Refresh(now);
            if (_day == "") return;
        }
        if (_jobsFrom < 0f) _jobsFrom = now;
        bool late = now - _jobsFrom >= JobsBy;
        if (_asks == null && !late)
        {
            if (now < _jobsAt) return;
            if (!Mine.TryGetValue("human", out var me)) { Refresh(now); return; }
            var a = _asks = new ClubAsk("marks"); var posts = _posts = new();
            a.List(me, "StaffHistory", rows =>
            {
                foreach (var r in rows)
                {
                    var p = new Post(); posts.Add(p);
                    a.Text(r, "Team.Name", s => p.Club = s);
                    a.Ask(r, "Team", v => { if (ClubAsk.Record(v) is { Kind: >= 0 } t) p.No = FormattableString.Invariant($"{t.Kind}:{t.No}"); });
                    a.Ask(r, "StartDate", v => { var (y, m, d) = TransferPlan.DateOf(ClubAsk.Str(v)); p.From = y * 10000 + m * 100 + d; });
                }
            }, most: 60);
        }
        _asks?.Pump(System.Diagnostics.Stopwatch.GetTimestamp() + System.Diagnostics.Stopwatch.Frequency / 2000);
        if (!late && _asks is not { AllIn: true }) return;
        _asks?.End(); _asks = null;
        if (!late && !_posts.Exists(p => p.Club != "")) { _jobsAt = now + 1f; return; }      // just after a load FM may have nothing to say yet
        Career = CareerName.Of(_day, _start, _posts.Select(p => new CareerName.Job(p.Club, p.No, p.From)));
        Note($"this career is {Career}{(Career == _day ? $": made that day; of {_posts.Count} jobs FM doesn't say which was the first, so it is told by the day alone" : $", {_posts.Count} jobs")}");
    }

    internal static void Tick(float now)
    {
        if (Career == "" && !League.BeforeCareer && !MatchLoadFade.Loading) Which(now);
        if (_going is not { } g) return;
        var p = g.Page;
        bool mine = p.Args.All(a => a.Kind != 'm' || Mine.ContainsKey(a.Value));
        bool all = mine && g.Of.Count == g.Unique.Count && now - g.From > 0.02f;
        if (!all && now - g.From < 1.5f || now - g.From < GlideRule.Wait && !Glide.There) return;      // after 0.51.0: the mark is there first (Glide)
        _going = null;
        Fm.Release(g.Asks);
        if (!mine) { g.Done("FM didn't say who that is now"); return; }
        foreach (int i in g.Of.Keys)
            if (p.Args[i].Record.Unique is { Length: > 0 } was && (!g.Unique.TryGetValue(i, out var u) || was != u)) { g.Done("No longer in this game"); return; }
        try { Go(p, g.Of); }
        catch (Exception e) { Note($"page {p.Uid} could not be opened: " + Settings.FirstLine(e.Message)); g.Done("FM couldn't open that page"); return; }
        g.Done("");
    }

    // As FM's Back does it (PanelHistoryNode.CopyArgumentsTo and Open)
    private static void Go(MarkBook.Page p, Dictionary<int, TypedValue> of)
    {
        Note($"opening page {p.Uid}: {string.Join(" ", p.Args.Select(a => $"{a.Name}={a.Kind}{a.Value}"))}");
        var key = Fm.Child(Bindings.RootKey, "olrbookmark");
        for (int i = 0; i < p.Args.Count; i++)
        {
            var a = p.Args[i];
            var v = a.Kind switch
            {
                'm' => Mine[a.Value], 'r' => of[i], 's' => TypedValue.Create(a.Value), 'b' => TypedValue.Create(a.Value == "1"),
                'i' => TypedValue.Create(int.Parse(a.Value, CultureInfo.InvariantCulture)), 'u' => TypedValue.Create(uint.Parse(a.Value, CultureInfo.InvariantCulture)),
                _ => TypedValue.Create(float.Parse(a.Value, CultureInfo.InvariantCulture)),
            };
            var span = Fm.Span(a.Name);
            Fm.B.Set(ref key, ref span, v, Bindings.NodeFlags.None, Bindings.SetFlags.Default);
        }
        ManualSingleton<PanelManager>.Instance.Build(new AssetReferenceT<PanelID>(p.Guid), key, null, null, null, RebindMethod.None).OpenAsync();
    }

    // Home's button: the report on a team (TeamReportSite), the page every tile of FM's about one leads to
    private const uint Report = 242408448;
    internal static bool TeamReport(TypedValue team)
    {
        if (Kind(team) != 24 && Mine.TryGetValue("opponent", out var o)) team = o;
        if (Where(Report) is not { } row || Kind(team) != 24) { Note($"no report on a thing of kind {Kind(team)}"); return false; }
        var p = new MarkBook.Page { Uid = Report, Guid = row.Guid }; p.Args.Add(new("team", 'r', FormattableString.Invariant($"24:{Index(team)}:")));
        Go(p, new() { [0] = team });
        return true;
    }

    // Any page of FM's by its number, with what it is about under FM's names for it (0.49: a player's progress report, from Training > Development)
    internal static void Show(uint uid, string guid, params (string Name, TypedValue Value)[] about)
    {
        var p = new MarkBook.Page { Uid = uid, Guid = guid }; var of = new Dictionary<int, TypedValue>(); foreach (var (name, v) in about) if (v != null) { of[p.Args.Count] = v; p.Args.Add(new(name, 'r', "")); } Go(p, of);
    }

    // One of FM's own bookmarks, as a press on it in FM's list does it
    internal static void OpenFm(GameWorldTabsAndBookmarksModule m, BookmarkInfo b)
        => m.OnOpenBookmarkEvent(new OpenBookmarkEvent { BookmarkPanelID = b.PanelIDRef, MainTabPanelID = b.MainPanelIDRef });
}
