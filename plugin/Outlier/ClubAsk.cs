using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using SI.Bindable;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// 0.10.16: one reading of a club for its page (ClubPage) or its history (ClubHistory): what is still to be asked of FM, what
// was, and when the page has all it waits for (Answers). Asks are queued and sent within a frame's budget; an answer is taken
// whenever it comes, and Version tells the page that something is new.
//
// FM answers many of a club's figures only where it finds the club, its team and a season by name (club, team, teamcontainer,
// year...), as its own pages give them. A Place is such a set, made of values Outlier holds for as long as it asks from it.
internal sealed class ClubAsk
{
    internal sealed class Place
    {
        public Bindings.Key Key;
        public readonly List<TypedValue> Held = new();
    }

    private readonly Answers _in;
    private readonly List<(Bindings.Key, Bindings.ValueChangedCallback)> _handles = new();
    private readonly Queue<Action> _todo = new();
    private readonly string _page;
    private static int _notes;
    private bool _over;
    public Place At;                       // where asks are made from, unless they say otherwise
    public int Version, Count;

    public ClubAsk(string page) { _page = page; _in = new Answers(page); }

    public bool Empty => _todo.Count == 0;
    public bool AllIn => Empty && _in.AllIn;
    public bool AllInOr(bool enough) => Empty && (enough || _in.AllIn);
    public string Missing => _in.Missing();
    public bool Settled(float now, bool enough, float cap) => Empty && _in.Settled(now, enough, cap);

    public void Pump(long until)
    {
        if (_todo.Count == 0) return;
        do _todo.Dequeue()(); while (_todo.Count > 0 && Stopwatch.GetTimestamp() < until);
    }

    public void End() { _over = true; _todo.Clear(); Fm.Release(_handles); }

    // counts: the page waits for it
    public void Ask(TypedValue from, string path, Action<TypedValue> sink, bool counts = true, Place at = null)
    {
        if (from == null || _over) return;
        at ??= At;
        if (counts) _in.Sent(path);
        _todo.Enqueue(() =>
        {
            bool first = true;
            void In() { if (first && counts) _in.In(path); first = false; }
            void Came(TypedValue v)
            {
                if (_over) return;
                In();
                if (v == null) return;
                Version++;
                try { sink(v); }
                catch (Exception e) { if (_notes++ < 8) Out.Line($"{_page}: {path}: {Hover.FirstLine(e.Message)}"); }
            }
            Count++;
            try { _handles.Add(Fm.Request(from, path, Came, at?.Key ?? default)); }
            catch (Exception e)
            {
                In();
                if (_notes++ < 8) Out.Line($"{_page}: {path} could not be asked: {Hover.FirstLine(e.Message)}");
            }
        });
    }

    public void Text(TypedValue from, string path, Action<string> sink, bool counts = true, Place at = null) =>
        Ask(from, path, v => sink(ClubRead.Said(Str(v))), counts, at);

    public void Num(TypedValue from, string path, Action<double> sink, bool counts = true, Place at = null) =>
        Ask(from, path, v => { double d = Number(v); if (!double.IsNaN(d)) sink(d); }, counts, at);

    // Someone or something with a name. path "": the thing itself.
    public void Named(TypedValue from, string path, Named n, byte kind = 0, bool counts = true, Place at = null, Action<TypedValue> also = null)
    {
        n.Kind = kind;
        if (path == "") { try { n.Ref = from.Get(); } catch { } }
        else Ask(from, path, v => { n.Ref = v.Get(); if (n.Ref != null) also?.Invoke(Fm.Rewrap(v)); }, counts, at);
        Ask(from, path == "" ? "Name" : path + ".Name", v =>
        {
            string raw = v.AsString() ?? "", name = ClubRead.Said(Fm.Text(raw));
            if (name == "") return;
            n.Raw = raw; n.Name = name;
        }, counts, at);
    }

    // FM's list, as things to ask from; never more than most
    public void List(TypedValue from, string path, Action<List<TypedValue>> sink, bool counts = true, Place at = null, int most = 200) =>
        Ask(from, path, v =>
        {
            var l = Fm.AsList(v);
            if (l == null) return;
            var o = new List<TypedValue>();
            for (int i = 0, n = Math.Min(Fm.N(l), most); i < n; i++) if (Fm.AsTyped(l[i]) is { } t) o.Add(t);
            sink(o);
        }, counts, at);

    internal static string Str(TypedValue v) { try { return (Fm.Text(v?.AsString() ?? "") ?? "").Trim(); } catch { return ""; } }
    internal static double Number(TypedValue v) { var x = Fm.Num(v); return x == null || double.IsInfinity(x.Value) ? double.NaN : x.Value; }
    internal static bool Yes(TypedValue v) { double x = Number(v); return !double.IsNaN(x) ? x != 0 : Str(v).Equals("true", StringComparison.OrdinalIgnoreCase); }
    internal static uint? Colour(TypedValue v)
    {
        if (Kits.Parse(v, out _) is not { } c || c.a < 0.05f) return null;
        uint B(float x) => (uint)Math.Clamp((int)Math.Round(x * 255), 0, 255);
        return B(c.r) << 16 | B(c.g) << 8 | B(c.b);
    }

    // "No club": FM's pages set the club compared with to nothing, but it has to be there
    private static TypedValue Nothing() { try { if (TypedValue.s_nullValue is { } n) return n; } catch { } return new ReferenceTypedValue(); }

    // The place one of FM's own elements asks from
    internal static Place PlaceIn(VisualElement e)
    {
        if (e == null) return null;
        var k = Fm.Scope(e, out _);
        return k.IsValid() ? new Place { Key = k } : null;
    }

    internal static Place PlaceOf(TypedValue club, TypedValue team, TypedValue year, bool? with = null, TypedValue other = null)
    {
        var p = new Place();
        var b = BindingUtils.BuildRequest(Fm.B, club);
        void Set(string name, TypedValue v) { if (v == null) return; p.Held.Add(v); b = b.AddContext(Fm.Span(name), v); }
        Set("club", club); Set("teamcontainer", club); Set("team", team); Set("year", year);
        // What else FM looks for by name before it sends an ask (tools/fm-names/reference-contexts.txt); the values are those of its own pages
        Set("human", ClubOurs.Human); Set("newscontextteam", team);
        Set("leaguetabletype", TypedValue.Create(0)); Set("transfertype", TypedValue.Create(0)); Set("gender", TypedValue.Create(2)); Set("number", TypedValue.Create(12));
        Set("previousamount", TypedValue.Create(5)); Set("futureamount", TypedValue.Create(5)); Set("fixturepadding", TypedValue.Create(false)); Set("yearindex", TypedValue.Create(0));
        Set("comparisonclub", other ?? Nothing());
        if (with is { } w) Set("inpossession", TypedValue.Create(w));
        p.Key = b.Root;
        return p;
    }

    // ---- read the same way by both pages ------------------------------------------------------------------------------------------

    internal static void Honours(ClubAsk a, TypedValue club, List<Trophy> into) =>
        a.List(club, "HistoryHonours.HistoryHonoursList", rows =>
        {
            into.Clear();
            foreach (var r in rows)
            {
                var t = new Trophy();
                into.Add(t);
                a.Named(r, "Competition", t.Comp, 2);
                a.Text(r, "StageName", s => t.Stage = s);
                a.Num(r, "Winners.Count", n => t.Won = (int)n);
                a.Num(r, "RunnersUp.Count", n => t.Second = (int)n);
                a.Num(r, "ThirdPlace.Count", n => t.Third = (int)n);
                a.Text(r, "Winners.Years", s => { t.WonText = s; t.WonIn = ClubRead.Years(s); });
                a.Text(r, "RunnersUp.Years", s => t.SecondIn = ClubRead.Years(s));
            }
        }, most: 40);

    // The league places of the last seasons (the pages draw twenty)
    internal static void Seasons(ClubAsk a, TypedValue club, List<LeagueYear> into, bool counts = true, Place at = null, Action known = null, string how = null) =>
        a.List(club, "LeagueHistory", rows =>
        {
            if (rows.Count == 0 || how != null && into.Count > 0) return;
            if (_ways++ < 4) Out.Line($"{a._page}: {rows.Count} league places, asked {how ?? "with no club to compare with"}");
            into.Clear();
            foreach (var r in rows.Skip(Math.Max(0, rows.Count - 26)))
            {
                var s = new LeagueYear();
                into.Add(s);
                a.Num(r, "Level", n => s.Level = (int)n, counts, at);
                a.Num(r, "LeaguePosition", n => s.Place = (int)n, counts, at);
                a.Num(r, "NumberOfTeams", n => s.Teams = (int)n, counts, at);
                a.Num(r, "LeagueFate", n => s.Fate = (int)n, counts, at);
                a.Text(r, "YearSeasonString", x => s.Year = x, counts, at);
                a.Text(r, "CompetitionShortName", x => s.CompShort = x, counts, at);
                a.Text(r, "CompetitionLongName", x => s.Comp = x, counts, at);
            }
            known?.Invoke();
        }, counts, at, 400);

    private static int _ways;

    internal static void Colours(ClubAsk a, TypedValue club, Action<uint?> sink)
    {
        var c = new uint?[3];
        void One(int i, string path) => a.Ask(club, path, v => { c[i] = Colour(v); sink(ClubInk.Pick(c)); });
        One(0, "TitlebarBackgroundColour"); One(1, "PrimaryColor"); One(2, "SecondaryColor");
    }
}

// The club you manage: known once the career has loaded, so its two pages can be read before they are opened.
internal static class ClubOurs
{
    private const string Path = "game.GameCurrentManagerClubTeam";
    internal static TypedValue Club, Human;
    private static bool _asked, _stale;
    private static float _at, _next;
    private static int _tries;

    internal static void NewSave() { Club = Human = null; _asked = _stale = false; _tries = 0; }
    internal static void Stale() { _stale = true; _tries = 0; }   // a new job comes with a Continue

    internal static bool Is(TypedValue club) { try { return Club != null && club != null && Club.Equals(club); } catch { return false; } }

    // True once the club is known and a quiet moment has come for reading about it.
    internal static bool Ready(float now, string who)
    {
        if (now < _next) return Club != null && !_stale && !_asked && !MatchMode.Live && Calm.MayRead(who);
        _next = now + 0.25f;
        if (League.BeforeCareer || !League.Ready || MatchMode.Live || !Calm.MayRead(who, 5f)) return false;
        if (_asked && now - _at > 6f) _asked = false;
        if ((Club == null || _stale) && !_asked && _tries < 3)
        {
            _asked = true; _at = now; _tries++;
            Fm.Once("game.GameCurrentManager", v => { if (v?.Get() != null) Human = Fm.Rewrap(v); });
            Fm.Once(Path + ".Club", v => { if (v?.Get() == null) return; Club = Fm.Rewrap(v); _asked = _stale = false; });
        }
        return Club != null && !_stale && !_asked;
    }
}
