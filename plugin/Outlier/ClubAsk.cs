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
    //
    // One made by PlaceOf is taken away from FM when nobody has it any more (a reading of the recruitment pages makes dozens). An ask
    // has the place it was made from until it is released, so none is taken from under an ask. Hold the Place, not its Key alone.
    internal sealed class Place
    {
        public Bindings.Key Key;
        public readonly List<TypedValue> Held = new();
        public bool Ours;
        ~Place() { if (Ours) Fm.Leave(Key); }
    }

    private readonly Answers _in;
    private readonly List<(Bindings.Key, Bindings.ValueChangedCallback)> _handles = new();
    private readonly Queue<Action> _todo = new();
    private readonly string _page;
    private static int _notes;
    private bool _over;
    public Place At;                       // where asks are made from, unless they say otherwise
    public int Version, Count;
    public bool Stays;                     // says nothing any more: to 0.57.0 what had been answered was let go at a Continue unless this was set. An ask is over with its answer now (Probe.cs, Ear)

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
                GC.KeepAlive(at);   // (the place stays for as long as this can be called)
            }
            Count++;
            try { _handles.Add(Fm.Request(from, path, Came, at?.Key ?? default, at?.Ours == true)); }
            catch (Exception e)
            {
                In();
                if (_notes++ < 8) Out.Line($"{_page}: {path} could not be asked: {Hover.FirstLine(e.Message)}");
            }
        });
    }

    public void Text(TypedValue from, string path, Action<string> sink, bool counts = true, Place at = null) =>
        Ask(from, path, v => sink(ClubRead.Said(Str(v))), counts, at);

    public void Sentence(TypedValue from, string path, Action<string> sink, bool counts = true, Place at = null) => Ask(from, path, v => sink(ClubRead.Said(Sentence(v))), counts, at);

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

    // One of a team's CurrentInjuryList: the row is the player, not the injury (0.45.1: "Player" and "InjuryDuration" asked of it never
    // answered, so there was no picture and no time out). How long comes from the player's own CurrentInjury, short or in full.
    public void Injured(TypedValue row, Named who, Action<string> brief, Action<string> full = null, Place at = null)
    {
        Named(row, "", who, 0, false, at);
        if (brief != null) Text(row, "CurrentInjury.InjuryDurationShort", brief, false, at);
        if (full != null) Text(row, "CurrentInjury.InjuryDurationLong", full, false, at);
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

    // All the words of a text with links in it (Str gives the first link's alone: right for a name, not for a sentence)
    internal static string Whole(TypedValue v)
    {
        try { string s = v?.AsString() ?? ""; return ClubRead.Said(ManagerPlan.Prose(s.IndexOf('\x02') >= 0 ? s : Fm.Text(s)).Replace("\n", " ")); }
        catch { return ""; }
    }
    public void Words(TypedValue from, string path, Action<string> sink, bool counts = true, Place at = null) =>
        Ask(from, path, v => sink(Whole(v)), counts, at);

    // A whole sentence of FM's, with every name in it (NowRule.Linked)
    internal static string Sentence(TypedValue v) { try { string s = v?.AsString() ?? ""; return s.IndexOf('\x02') >= 0 ? NowRule.Linked(s).Trim() : (Fm.Text(s) ?? "").Trim(); } catch { return ""; } }
    internal static string Str(TypedValue v) { try { return (Fm.Text(v?.AsString() ?? "") ?? "").Trim(); } catch { return ""; } }
    internal static double Number(TypedValue v) { var x = Fm.Num(v); return x == null || double.IsInfinity(x.Value) ? double.NaN : x.Value; }
    internal static bool Yes(TypedValue v) { double x = Number(v); return !double.IsNaN(x) ? x != 0 : Str(v).Equals("true", StringComparison.OrdinalIgnoreCase); }
    internal static uint? Colour(TypedValue v)
    {
        if (Kits.Parse(v, out _) is not { } c || c.a < 0.05f) return null;
        uint B(float x) => (uint)Math.Clamp((int)Math.Round(x * 255), 0, 255);
        return B(c.r) << 16 | B(c.g) << 8 | B(c.b);
    }

    // The kind of record FM's value is (FM.UI.DatabaseTableType), or -1
    internal static int RecordKind(TypedValue v) { try { return v?.Get()?.TryCast<FM.UI.DatabaseRecordReference>() is { } r ? (int)r.Type : -1; } catch { return -1; } }

    // The kind, and FM's number of it within the kind: two values of FM's for one player or league have the same two. (-1, -1): no record
    internal static (int Kind, int No) Record(TypedValue v) { try { return v?.Get()?.TryCast<FM.UI.DatabaseRecordReference>() is { } r ? ((int)r.Type, r.Index) : (-1, -1); } catch { return (-1, -1); } }

    // Known to be two different ones; where FM's values don't say, they count as the same
    internal static bool Differ(TypedValue a, TypedValue b) => Record(a) is { Kind: >= 0 } x && Record(b) is { Kind: >= 0 } y && x != y;

    // "No club": FM's pages set the club compared with to nothing, but it has to be there
    internal static TypedValue Nothing() { try { if (TypedValue.s_nullValue is { } n) return n; } catch { } return new ReferenceTypedValue(); }

    // The place one of FM's own elements asks from
    internal static Place PlaceIn(VisualElement e)
    {
        if (e == null) return null;
        var k = Fm.Scope(e, out _);
        return k.IsValid() ? new Place { Key = k } : null;
    }

    // more: names only one page's asks need (the recruitment pages')
    internal static Place PlaceOf(TypedValue club, TypedValue team, TypedValue year, bool? with = null, TypedValue other = null, params (string Name, TypedValue Value)[] more)
    {
        var p = new Place();
        var names = new List<(string Name, TypedValue Value)>();
        // one of more's in place of the same here
        void Set(string name, TypedValue v, bool here = true) { if (v != null && !(here && more.Any(m => m.Name == name && m.Value != null))) { p.Held.Add(v); names.Add((name, v)); } }
        Set("club", club); Set("teamcontainer", club); Set("team", team); Set("year", year);
        // What else FM looks for by name before it sends an ask (tools/fm-names/reference-contexts.txt); the values are those of its own pages
        Set("human", ClubOurs.Human); Set("newscontextteam", team);
        Set("leaguetabletype", TypedValue.Create(0)); Set("transfertype", TypedValue.Create(0)); Set("gender", TypedValue.Create(2)); Set("number", TypedValue.Create(12));
        Set("previousamount", TypedValue.Create(5)); Set("futureamount", TypedValue.Create(5)); Set("fixturepadding", TypedValue.Create(false)); Set("yearindex", TypedValue.Create(0));
        Set("comparisonclub", other ?? Nothing());
        if (with is { } w) Set("inpossession", TypedValue.Create(w));
        foreach (var (name, value) in more) Set(name, value, false);
        // 0.10.20: another club's page was given up over what a listener of FM's threw
        p.Ours = true;
        p.Key = Fm.Place((name, e) => { if (_notes++ < 8) Out.Line($"clubask: '{name}' set, but: {Hover.FirstLine(e.Message)} {ClubPage.Where(e)}"); }, names.ToArray());
        return p;
    }

    // ---- read the same way by both pages ------------------------------------------------------------------------------------------

    // known: FM has answered, be it with none
    internal static void Honours(ClubAsk a, TypedValue club, List<Trophy> into, Action known) =>
        a.List(club, "HistoryHonours.HistoryHonoursList", rows =>
        {
            known();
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
            // FM's list is one of clubs (this one, then the one compared with), each a list of its seasons
            int clubs = 0;
            foreach (var one in rows) if (Fm.AsList(one) is { } l)
            {
                if (clubs++ == 0) { rows = new(); for (int i = 0, n = Fm.N(l); i < n; i++) if (Fm.AsTyped(l[i]) is { } t) rows.Add(t); }
            }
            if (rows.Count == 0 || how != null && into.Count > 0) return;
            if (_ways++ < 4) Out.Line($"{a._page}: {rows.Count} league places of {clubs} clubs, asked {how ?? "with no club to compare with"}");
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
    internal static TypedValue Club, Human, Team, Comp;   // Team: the one you manage; Comp: its division
    private static bool _asked, _stale;
    private static float _at, _next;
    private static int _tries, _voids;

    internal static void NewSave() { Club = Human = Team = Comp = null; _asked = _stale = false; _tries = _voids = 0; _whoAt = -1f; _whoNext = 0f; }
    internal static void Stale() { _stale = true; _tries = 0; _whoAt = -1f; }   // a new job comes with a Continue

    // Who is looking: you, your team and its division, which FM's own parts ask for by name. Asked for as soon as one is wanted
    // (0.10.21: a player's picture), without waiting for a moment to read the club in. True once they are known, or have been
    // asked for long enough: between jobs you have no team, and not every team is in a division.
    private static float _whoAt = -1f, _whoNext;
    internal static bool Who(float now)
    {
        if (Human != null && Team != null && Comp != null) return true;
        if (League.BeforeCareer) return false;
        if (_whoAt < 0f) _whoAt = now;
        if (now >= _whoNext && now - _whoAt < 12f) { _whoNext = now + 2f; Person(); }
        return now - _whoAt > 1.5f;
    }

    private static void Person()
    {
        Fm.Once("game.GameCurrentManager", v => { if (v?.Get() != null) Human = Fm.Rewrap(v); });
        Fm.Once(Path, v => { if (v?.Get() != null) Team = Fm.Rewrap(v); });
        Fm.Once(Path + ".Club.DomesticDivision", v => { if (v?.Get() != null) Comp = Fm.Rewrap(v); });
    }

    // FM said nothing about the club as it was read ahead (a few seconds after a save was loaded over another): asked for afresh
    internal static void Void(float now)
    {
        if (_voids++ > 6) return;
        Club = null; _asked = false; _tries = 0; _next = now + 3f;
    }

    // The club behind what FM calls a page's teamcontainer when it is your own team
    internal static bool IsTeam(TypedValue team) { try { return Club != null && Team != null && team != null && Team.Equals(team); } catch { return false; } }

    internal static bool Is(TypedValue club) { try { return Club != null && club != null && Club.Equals(club); } catch { return false; } }

    internal static bool IsYou(TypedValue person) { try { return Human != null && person != null && Human.Equals(person); } catch { return false; } }

    // True once the club is known and a quiet moment has come for reading about it.
    internal static bool Ready(float now, string who)
    {
        if (now < _next) return Club != null && !_stale && !_asked && !MatchMode.Live && Calm.MayRead(who);
        _next = now + 0.25f;
        if (League.BeforeCareer || !League.Ready || MatchMode.Live || !Calm.MayRead(who, 5f)) return false;
        if (_asked && now - _at > 6f) _asked = false;
        Look(now);
        return Club != null && !_stale && !_asked;
    }

    private static void Look(float now)
    {
        if (Club != null && !_stale || _asked || _tries >= 3) return;
        _asked = true; _at = now; _tries++;
        Person();
        Fm.Once(Path + ".Club", v => { if (v?.Get() == null) return; Club = Fm.Rewrap(v); _asked = _stale = false; });
    }

    // The same for a page that is open and waits for it (0.10.22): asked at once, whatever FM is doing
    internal static bool Now(float now)
    {
        if (League.BeforeCareer || MatchMode.Live) return false;
        if (_asked && now - _at > 1f) _asked = false;
        Look(now);
        if (Team == null || Human == null) Who(now);
        return Club != null && Team != null && Human != null && !_stale;
    }
}
