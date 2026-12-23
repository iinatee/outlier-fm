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

// 0.12: the page that is open, as a bookmark of his own, and such a page opened again (Marks.cs; Nathan, 23 Dec 03:32: "custom
// bookmarks, ie a specific screen in the game").
//  * FM's Back button keeps every page that was open with what it was opened for (PanelHistoryManager), and opens one again with a
//    fresh place that holds those under their names. The same is done here, with what can be kept: a club, player, competition and
//    so on by its number in FM's database, our own by name (so it is always ours), and plain values. A page that needs something
//    that only lives while the game runs (a match, a tactic, an offer) is turned down.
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
    }

    private static Dictionary<uint, string> _where;      // a page's number -> where FM keeps it (tools/page-table)
    private static int _notes;
    private static void Note(string s) { if (_notes++ < 20) Out.Line("marks: " + s); }

    private static string Where(uint uid)
    {
        if (_where == null)
        {
            _where = new();
            using var s = typeof(MarkPages).Assembly.GetManifestResourceStream("Outlier.data.pages.txt");
            using var r = new StreamReader(s);
            for (string line; (line = r.ReadLine()) != null;)
            {
                int at = line.IndexOf(' ');
                if (at > 0 && uint.TryParse(line[..at], NumberStyles.None, CultureInfo.InvariantCulture, out uint u)) _where[u] = line[(at + 1)..].Trim();
            }
        }
        return _where.TryGetValue(uid, out var g) ? g : null;
    }

    // ---- our own -----------------------------------------------------------------------------------------------------------------

    private static readonly (string Name, string Path)[] Ours =
    {
        ("human", "game.GameCurrentManager"), ("team", "game.GameCurrentManager.Team"), ("club", "game.GameCurrentManager.Club"),
        ("container", "game.GameCurrentManager.Team.TeamContainer"), ("opponent", "game.GameCurrentManager.Team.NextMatchOpponent"),
    };
    private static readonly Dictionary<string, TypedValue> Mine = new();
    private static float _askedAt = -100f;
    internal static string Career = "";                 // when it was made, the game's own words; "" until it says
    private static int _careerTries;
    private static float _careerAt;

    internal static void NewSave() { Mine.Clear(); _askedAt = -100f; Career = ""; _careerTries = 0; _careerAt = 0f; _going = null; _late.Clear(); }

    // Asked again whenever it is about to matter: the club may have changed. The last answer stands until then.
    internal static void Refresh(float now)
    {
        if (now - _askedAt < 1f) return;
        _askedAt = now;
        foreach (var (name, path) in Ours) Fm.Once(path, v => { if (Kind(v) >= 0) Mine[name] = Fm.Rewrap(v); else if (name == "opponent") Mine.Remove(name); });
    }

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

    private static Found Read(PanelHistoryManager history, PanelHistoryNode node, string main)
    {
        uint uid = node.PanelID;
        var f = new Found();
        var p = new MarkBook.Page { Uid = uid, Guid = Where(uid) ?? "", Career = Career };
        if (p.Guid == "") { f.Why = "This page can't be a bookmark"; return f; }
        var panel = node.m_panelID;
        var needs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try { var l = panel?.m_panelDescription?.parameters; for (int i = 0; l != null && i < l.Count; i++) needs.Add(l[i]); } catch (Exception e) { Note("what a page needs could not be read: " + Settings.FirstLine(e.Message)); }
        Bindings.Key open = default; bool isOpen = false;
        try { if (panel != null && ManualSingleton<PanelManager>.Instance.TryGetOpenPanel(panel, out var up) && up != null) { open = up.Key; isOpen = open.IsValid(); } } catch { }
        bool next = false;
        var args = node.Arguments;
        for (int i = 0; args != null && i < args.Count; i++)
        {
            var a = args[i];
            if (a.Parent != 0xFFFF || string.IsNullOrEmpty(a.Name)) continue;       // a part of another value
            string name = a.Name;
            var v = Value(a, isOpen ? open : default);
            bool need = needs.Contains(name), none = v == null || v.IsNull;
            if (none || !need && !MarkBook.Tab(name)) continue;
            if (Kind(v) is var k && k >= 0)
            {
                if (!need) continue;
                string own = Mine.FirstOrDefault(m => m.Key != "opponent" && Same(m.Value, v)).Key;
                if (own != null) { p.Args.Add(new(name, 'm', own)); continue; }
                if (Make(k, Index(v)) == null) { f.Why = "FM can't open this from a bookmark"; return f; }
                if (Mine.TryGetValue("opponent", out var o) && Same(o, v)) next = true;
                f.Ask.Add((p.Args.Count, v));
                p.Args.Add(new(name, 'r', FormattableString.Invariant($"{k}:{Index(v)}:")));
                continue;
            }
            if (Plain(v) is { } s) p.Args.Add(new(name, s.Kind, s.Value));
            else if (need && !MarkBook.Loose(name)) { f.Why = "FM can't open this from a bookmark"; return f; }
        }
        string words = history.ComposeRowLabel(ref node) ?? "";
        p.Title = MarkBook.Title(Fm.Text(words) ?? "", !p.OfOne, main);
        if (p.Title == "") p.Title = "Bookmark";
        f.Page = p;
        if (next && p.Args.Count(a => a.Kind == 'r') == 1)
        {
            f.Next = new MarkBook.Page { Uid = uid, Guid = p.Guid };
            f.Next.Args.AddRange(p.Args.Select(a => a.Kind == 'r' ? new MarkBook.Arg(a.Name, 'm', "opponent") : a));
            f.Next.Title = MarkBook.Title("x: " + (p.Title.IndexOf(": ", StringComparison.Ordinal) is > 0 and var c ? p.Title[(c + 2)..] : p.Title), true, "Next opponent");
        }
        return f;
    }

    // As it stands on the page now (its tab may have been changed since), else as FM noted it
    private static TypedValue Value(PanelHistoryNode.Argument a, Bindings.Key open)
    {
        try
        {
            if (open.IsValid())
            {
                var span = Fm.Span(a.Name);
                var at = Fm.B.FindNodeWithName(ref open, ref span);
                if (at.IsValid() && Fm.B.Get(ref at) is { } v && !v.IsNull) return v;
            }
        }
        catch { }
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

    internal static void Tick(float now)
    {
        if (Career == "" && _careerTries < 6 && now >= _careerAt && !League.BeforeCareer && !MatchLoadFade.Loading)
        {
            _careerTries++; _careerAt = now + 2f;
            Fm.Once("game.DateCreated", v => { if (ClubAsk.Str(v) is { Length: > 0 } s) Career = s; });
            _askedAt = -100f; Refresh(now);
        }
        if (_going is not { } g) return;
        var p = g.Page;
        bool mine = p.Args.All(a => a.Kind != 'm' || Mine.ContainsKey(a.Value));
        bool all = mine && g.Of.Count == g.Unique.Count && now - g.From > 0.02f;
        if (!all && now - g.From < 1.5f) return;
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
        var key = BindingUtils.CreateUniqueChild(Fm.B, Bindings.RootKey, Fm.Span("olrbookmark"), Bindings.NodeFlags.None);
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

    // One of FM's own bookmarks, as a press on it in FM's list does it
    internal static void OpenFm(GameWorldTabsAndBookmarksModule m, BookmarkInfo b)
        => m.OnOpenBookmarkEvent(new OpenBookmarkEvent { BookmarkPanelID = b.PanelIDRef, MainTabPanelID = b.MainPanelIDRef });
}
