using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using SI.Bindable;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;
using static Outlier.KeyFindings;
using static Outlier.ManagerPlan;

namespace Outlier;

// A manager's profile, your own and every other manager's (owner 22 Dec 2026 19:01: "Just completely overhaul the screen to
// display everything about a manager that I could want to know"; 19:08: "There's so much empty space in the club-coloured
// header. I want that used."; 19:11: "Rearrange the existing information - box it off maybe - and then use the additional
// space to expand on there."). He approved the drawing v3 at 19:13.
//
// Two parts, both from one reading of the manager (Man):
//  * the header, on every tab of a manager: FM's portrait, club colour and Actions button stay; its words are out of sight
//    and four boxes stand in their place;
//  * the overview (NonPlayerAttributes, or MyProfileAttributesBlock on your own): FM's tiles stay in the page, unseen, and
//    four panels cover them.
// FM shows the same pages for scouts, coaches and physios: whether the person is a manager is asked first, and theirs are
// left alone. Under 1,850 units wide (16:9) FM's page is left alone as well.
//
// The figures an opening page waits for are asked at once (Core), what FM works out over a whole career after them (More);
// a column is drawn again only when what it shows has changed. A manager read once is kept until the next Continue, and your
// own is read ahead. The names FM asks by, and the values each needs beside it (contexts), are from its own code (27.2.1).
//
// After a Continue FM once left nearly everything unanswered that is asked with names beside it (23 Dec 2026, 0.12.0). A reading
// like that is not kept (ManagerPlan.Hollow, Lost): the one from before stays on show and the manager is read again after 20 s,
// three times at most, and the log says so. Where there is none from before, what did come is shown until then.
//
// The attributes are looked at for a role, as on FM's own staff page: their job, or one picked in the list over them (owner 1 Jan 2027,
// on 0.54.0: "Manager screens should show attributes, and be able to change roles"). FM is asked which attributes a role needs once a
// save, when the list is first opened (Man.Learn).
//
// Read only. On a fault FM's own page is shown. [Views] ManagerProfile.
internal static class ManagerPage
{
    private const string HeadName = "report-non-player-full-header-max-type-player", OtherTile = "NonPlayerAttributes", OwnTile = "MyProfileAttributesBlock";
    private const float Least = 0.85f;         // on a narrower screen (16:9) the page and its header are drawn whole and smaller, no less than this
    private static float Small(float w) => w >= Wide - 2 * ManagerDraw.Edges ? 1 : w / Wide;
    private static void Sized(VisualElement e, float k) { if (k != 1) ClubView.Sized(e, k); }
    private const float Wide = 1850, HoldCap = 0.6f, CoreCap = 0.6f, MoreCap = 3f, AskWho = 0.4f;
    private const string Us = "game.GameCurrentManager";

    private static bool _broken;
    private static int _notes, _told;
    private static void Note(string s) { if (_notes++ < 30) Out.Line("managerpage: " + s); }
    private static int _says;   // of readings FM left unanswered: not to be lost behind the others
    private static void Say(string s) { if (_says++ < 24) Out.Line("managerpage: " + s); }

    public static bool Wants(string nm) => nm is HeadName or OtherTile or OwnTile;

    public static void Notice(VisualElement e)
    {
        if (_broken || MatchMode.Live) return;
        try
        {
            if (e.name == HeadName) { if (_head?.El.Pointer != e.Pointer) { DropHead(); _head = new Head { El = e, At = Time.realtimeSinceStartup }; } }
            else if (_page?.Tile.Pointer != e.Pointer)
            {
                // a tile of the same name elsewhere (the portal can hold one): only the one in a page's grid is taken
                VisualElement grid = null;
                for (var a = e.hierarchy.parent; a != null && grid == null; a = a.hierarchy.parent) if (a.name == "GridLayoutElementContent") grid = a;
                if (grid?.hierarchy.parent == null) return;
                if (_page != null && _page.Tile.panel != null && _page.Tile.areAncestorsAndSelfDisplayed) return;
                DropPage();
                _page = new Page { Tile = e, Grid = grid, Own = e.name == OwnTile, At = Time.realtimeSinceStartup, Eleven = _eleven };
            }
        }
        catch (Exception x) { Fail(x); }
    }

    private static void Fail(Exception e)
    {
        _broken = true;
        try { DropPage(); } catch { }
        try { DropHead(); } catch { }
        try { foreach (var m in Men) m.Close(); Men.Clear(); } catch { }
        Out.Line("managerpage: off for this session, FM's pages shown: " + Hover.FirstLine(e.Message));
    }

    public static void NewSave()
    {
        try { DropPage(); DropHead(); } catch { }
        foreach (var m in Men) m.Close();
        Men.Clear(); _says = 0;
        RoleJobs.Clear(); RoleNeeds.Clear(); _roleNotes = _picks = 0;
        AheadAnew();
    }

    // A Continue: games were played and money spent.
    public static void Stale() { foreach (var m in Men) m.Old = true; AheadAnew(); }

    private static void AheadAnew()
    {
        _ahead?.Close(); _ahead = null; _aheadDone = false; _aheadTries = 0; _aheadNext = 0;
        _human = _humanTeam = null; _askedHuman = -100f;
    }

    public static void Tick(float now)
    {
        if (_broken) return;
        try
        {
            if (Over.Count > 0) { foreach (var x in Over) x.Drop(); Over.Clear(); }
            if (_page == null && _head == null)
            {
                try { Ahead(now); } catch (Exception e) { _aheadDone = true; Note("not read ahead: " + Hover.FirstLine(e.Message)); }
                return;
            }
            _until = Stopwatch.GetTimestamp() + (long)(Budget * Stopwatch.Frequency); _drew = false;
            if (_human == null) AskHuman(now);
            if (_head != null) Look(_head, now);
            if (_page != null) Look(_page, now);
            Man a = _head?.Who, b = _page?.Who;
            a?.Tick(now, true);
            if (b != null && b != a) b.Tick(now, true);
            if (_head != null) Show(_head, now);
            if (_page != null) Show(_page, now);
            while (!_drew && Rest.Count > 0 && _page?.Drawn != null)
            {
                var (at, make) = Rest.Dequeue();
                try { if (at.panel != null) make(); } catch (Exception e) { Note("rows: " + Hover.FirstLine(e.Message)); }
                if (Late) break;
            }
        }
        catch (Exception e) { Fail(e); }
    }

    // A page is made in pieces, one or more a frame: the header, each panel, then the rows further down its lists. All of it at once
    // took 23 ms (0.10.22), over a frame at 60 a second. It is held out of sight until its panels are there.
    private const double Budget = 0.004;
    private static long _until;
    private static bool _drew;   // this frame
    private static bool Late => Stopwatch.GetTimestamp() > _until;
    private static readonly Queue<(VisualElement At, Action Make)> Rest = new();

    // ---- who it is ---------------------------------------------------------------------------------------------------------------

    private static TypedValue _human, _humanTeam;
    private static float _askedHuman = -100f;

    // You, and your club's first team: several of a manager's figures are FM's "to you", asked with these two beside them.
    private static void AskHuman(float now)
    {
        if (now - _askedHuman < 1f) return;
        _askedHuman = now;
        Fm.Once(Us + ".Club.MainTeam", v => { if (v?.Get() != null) _humanTeam = Fm.Rewrap(v); });
        Fm.Once(Us, v => { if (v?.Get() != null) _human = Fm.Rewrap(v); });
    }

    private abstract class Part
    {
        public float At, NextWho;
        public IntPtr Seen;
        public Man Who;
        public Il2CppSystem.Object Next;
        public readonly List<(Bindings.Key, Bindings.ValueChangedCallback)> Asks = new();
        public float GoneAt = -1f;
        public abstract void Someone(float now);   // another person: what is drawn is not theirs
        public abstract VisualElement From { get; }
    }

    // The person FM shows here now: read from the page's own bindings five times a second, as its arrows go to the next one.
    // FM may hand the same person over in another object: only someone else is read anew.
    private static void Person(Part p, float now)
    {
        if (p.Next != null) { var next = p.Next; p.Next = null; Open(p, next, now); return; }
        // games were played since this was read, or FM had left most of it unanswered: read again, what is on screen stays until then
        if (p.Who is { CoreAt: >= 0 } w && (w.Old || w.AgainAt > 0 && now >= w.AgainAt) && Calm.MayRead("managerpage")) { Open(p, w.Obj, now, true); return; }
        if (now < p.NextWho) return;
        p.NextWho = p.Who == null ? now : now + 0.2f;
        var o = Fm.Context(p.From, "person", out _, true)?.Get();
        if (o == null || o.Pointer == p.Seen) return;
        p.Seen = o.Pointer;
        string id = p.Who?.F.Text("UniqueId") ?? "";
        if (id == "") { Open(p, o, now); return; }
        Fm.Release(p.Asks);
        p.Asks.Add(Fm.Request(Fm.AsTyped(o), "UniqueId", v =>
        {
            string s = v == null ? "" : Fm.Text(v.AsString() ?? "");
            if (s != "" && s != id && p.Seen == o.Pointer) p.Next = o;
        }));
    }

    private static void Open(Part p, Il2CppSystem.Object who, float now, bool same = false)
    {
        var was = same ? p.Who : null;
        var other = p == _head ? _page?.Who : _head?.Who;
        if (other is { Old: false, Closed: false } && other != was && other.Ptr == who.Pointer) p.Who = other;
        else
        {
            p.Who = Man.Open(who, now, false);
            if (was != null) { p.Who.Before = was.Shown; p.Who.IsManager = was.IsManager; p.Who.F.Own = was.F.Own; p.Who.Tries = was.Old ? 0 : was.Tries + 1; }
        }
        if (!same) p.Someone(now);
    }

    // ---- one manager -------------------------------------------------------------------------------------------------------------

    private static readonly List<Man> Men = new();   // read this session, the last ones; your own among them

    private sealed class Man
    {
        public IntPtr Ptr;
        public Il2CppSystem.Object Obj;
        public TypedValue Src;
        public Facts F = new();
        public Man Before;             // the same manager read before, shown until this reading is in, and after it if this one is Blank
        public bool Blank;             // FM left most of it unanswered
        public float AgainAt = -1f;    // when it is read again for that; Tries: how often it has been
        public int Tries;
        public bool Old, Closed, Early;
        public bool? IsManager;
        public int Version;
        public float OpenedAt, CoreAt = -1f, MoreAt = -1f;
        public string Raw = "", ClubRaw = "";
        public Il2CppSystem.Object Club;
        public TypedValue ClubSrc, Nation;
        public double Place = double.NaN, Points = double.NaN, Diff = double.NaN, Played = double.NaN;

        private readonly List<(Bindings.Key, Bindings.ValueChangedCallback)> _handles = new();
        private readonly Queue<Action> _ask = new();
        private readonly Queue<Action> _slow = new();   // the many asks for the eleven's assists: only once nothing else waits
        private readonly Answers _core = new("managerpage"), _more = new("managerpage.more");
        private readonly List<object> _keep = new();
        private readonly Dictionary<string, int> _lists = new();
        private Bindings.Key _scope;
        private bool _started, _moreAsked, _attrs;
        private float _askedAt;
        private TypedValue _job, _you, _yourTeam;
        private bool _jobless;         // the attributes were asked without the job
        private bool _thin;            // blank as far as the first figures go
        private float _lookAt, _gotAt;
        private int _gotWas;

        public static Man Open(Il2CppSystem.Object who, float now, bool early)
        {
            var m = new Man { Ptr = who.Pointer, Obj = who, Src = Fm.AsTyped(who), OpenedAt = now, Early = early };
            static bool Up(Man x) => x == _head?.Who || x == _page?.Who;
            Men.RemoveAll(x => x.Closed && (x.CoreAt < 0 || x.Blank && !Up(x)));
            Men.Add(m);
            if (Men.Count > 8)
            {
                var yours = Men.LastOrDefault(x => x.F.Own && x.Full);   // what is shown if FM answers next to nothing after a Continue
                var gone = Men.FirstOrDefault(x => x != m && x != yours && !Up(x));
                if (gone != null) { gone.Close(); Men.Remove(gone); }
            }
            return m;
        }

        // What it says stays; FM is no longer listened to.
        public void Close() { Closed = true; Fm.Release(_handles); _ask.Clear(); _slow.Clear(); Unlearn(); }

        // The facts to draw from: this reading's once it is in, else an earlier one's.
        public Man Shown => Before != null && (MoreAt < 0 || Blank) ? Before : CoreAt >= 0 ? this : null;
        public bool Full => MoreAt >= 0 && !Blank;
        // Someone looks at a page with nothing on it yet. Else FM gets the time it needs: this is read ahead, or an earlier reading is on show.
        private bool Hurry => !Early && Before == null;

        // The last full reading of the same manager, also from before a Continue
        private Man LastFull()
        {
            if (Before is { Full: true }) return Before;
            string id = F.Text("UniqueId");
            return Men.LastOrDefault(m => m != this && m.Full && (id != "" ? m.F.Text("UniqueId") == id : F.Own && m.F.Own));
        }

        // FM left most of what it answers only with names beside the ask unanswered: this reading is not kept.
        private void Reject(float now)
        {
            Blank = true;
            Before = LastFull() ?? Before;
            _core.Unlearn(); _more.Unlearn();
            AgainAt = Tries < AgainMost ? now + AgainAfter : -1f;
            // nothing better will come: what is missing from what is on show is said to be
            if (AgainAt < 0 && Shown is { Blank: true } all) { all.F.Settled = all.F.AllIn = true; all.Version++; }
            var (a, b) = (_core.Of(NeedNames), _more.Of(NeedNames));
            Say($"{(F.Own ? "you" : "a manager")}: FM left {a.Open + b.Open} of {a.Asked + b.Asked} asks that need names beside them open; {Reached()}; {(Before is { Full: true } ? $"the reading before it is kept ({now - Before.OpenedAt:0} s old)" : "none from before, what came is shown")}, {(AgainAt > 0 ? $"read again in {AgainAfter:0} s ({Tries + 1} of {AgainMost})" : "not read again until the next Continue or visit")}");
            _human = _humanTeam = null; _askedHuman = -100f;   // asked for anew: they may be what FM didn't know
        }

        // Its answers can still come, all of them: then it is a reading like any other.
        private void Late(float now)
        {
            if (now < _lookAt) return;
            _lookAt = now + 0.5f;
            int got = _core.Got + _more.Got;
            if (got != _gotWas) { _gotWas = got; _gotAt = now; }
            if (_ask.Count > 0 || !(_core.AllIn && _more.AllIn) && now - _gotAt < 5f || _core.Of(NeedNames).Open + _more.Of(NeedNames).Open > 0 || LastFull() is { } had && Lost(had.F, F)) return;
            Kept();
            Say($"{(F.Own ? "you" : "a manager")}: FM answered after all, {now - OpenedAt:0.0} s after the first ask: this reading is kept");
        }

        private void Kept() { Blank = false; AgainAt = -1f; Before = null; F.Settled = F.AllIn = true; Version++; }

        // Which of the names beside the asks FM finds from there, for the log
        private string Reached()
        {
            var has = new List<string>(); var not = new List<string>();
            if (!_scope.IsValid()) return "the place they were asked from is gone";
            try
            {
                foreach (var name in new[] { "person", "human", "team", "gender", "milestoneid", "type", "jobtype", "club" })
                {
                    var key = _scope; var span = Fm.Span(name);
                    (Fm.B.FindContext(ref key, ref span).IsValid() ? has : not).Add(name);
                }
            }
            catch (Exception e) { return "names not looked up: " + Hover.FirstLine(e.Message); }
            return $"names there: {(has.Count == 0 ? "none" : string.Join(", ", has))}; not there: {(not.Count == 0 ? "none" : string.Join(", ", not))}";
        }

        private void Req(TypedValue from, string path, Action<TypedValue> sink, Answers count, bool scoped = true) => Ask(from, path, sink, count, () => scoped ? _scope : default);
        private void Req(TypedValue from, string path, Action<TypedValue> sink, Answers count, Bindings.Key scope) => Ask(from, path, sink, count, () => scope);
        private void Slow(TypedValue from, string path, Action<TypedValue> sink, Answers count) => Ask(from, path, sink, count, () => default, _slow);
        private void Ask(TypedValue from, string path, Action<TypedValue> sink, Answers count, Func<Bindings.Key> scope, Queue<Action> queue = null, List<(Bindings.Key, Bindings.ValueChangedCallback)> handles = null)
        {
            string kind = path;
            count?.Sent(kind);
            bool first = true;
            void Came(TypedValue v)
            {
                if (first) { first = false; count?.In(kind); }
                if (v == null || Closed) return;
                try { sink(v); } catch (Exception e) { Note($"{path}: {Hover.FirstLine(e.Message)}"); }
                if (queue == null) Version++;   // the slow ones are looked at when they are all there (Pasts, Learning)
            }
            (queue ?? _ask).Enqueue(() =>
            {
                try { (handles ?? _handles).Add(Fm.Request(from, path, Came, scope())); }
                catch (Exception e) { if (first) { first = false; count?.In(kind); } Note($"{path} not asked: {Hover.FirstLine(e.Message)}"); }
            });
        }

        private void Both(string path, Answers count) => Req(Src, path, v =>
        {
            F.T[path] = Str(v);
            var n = Fm.Num(v);
            if (n != null && !double.IsNaN(n.Value) && !double.IsInfinity(n.Value)) F.N[path] = n.Value; else F.N.Remove(path);
        }, count);

        private void List(string path, Action<Il2CppSystem.Collections.IList> sink, Answers count) => Req(Src, path, v =>
        {
            var l = Fm.AsList(v);
            if (l == null) return;
            int n = Fm.N(l);
            if (_lists.TryGetValue(path, out int was) && was == n) return;   // the same list again
            _lists[path] = n;
            sink(l);
        }, count);

        private static string Str(TypedValue v)
        {
            try { string s = Fm.Text(Prose(v?.AsString() ?? "")) ?? ""; return s.StartsWith("{") || s.StartsWith("SI.") || s.StartsWith("Il2Cpp") ? "" : s; } catch { return ""; }
        }

        public void Tick(float now, bool waited)
        {
            if (Closed) return;
            if (!_started)
            {
                if (_human == null) return;
                _started = true;
                Start();
            }
            if (_ask.Count > 0)
            {
                _askedAt = now;
                long until = 0;
                if (waited && CoreAt < 0 && Shown == null) until = Idle.ForPage();
                else if (!Idle.Take(now, out until)) return;
                do _ask.Dequeue()(); while (_ask.Count > 0 && Stopwatch.GetTimestamp() < until);
            }
            // FM says a national team's scout or physio manages it too (0.49.0): what their job is decides
            if (_nationOnly && !_judged && Flags.All(F.N.ContainsKey))
            {
                if (Manages(F) is { } sure) { _judged = true; IsManager = sure; }
                else if (IsManager == null && now - OpenedAt > JobWait) IsManager = true;
            }
            // the job itself, else the role of the same name in their list, else the list's first
            if (!_attrs && _job == null && _ask.Count == 0 && _roleJobs.Count > 0 && now - OpenedAt > 0.06f)
                _job = _roleJobs.OrderBy(x => x.Of.Name != "" && x.Of.Name == F.Text("JobString") ? 0 : 1).First().Job;
            // FM never answers the attributes without the job. Read ahead, the asks themselves take longer than this wait (0.10.22 gave
            // up on the job before FM had said it), so it counts from the last of them.
            if (!_attrs ? _job != null || _ask.Count == 0 && now - _askedAt > (Hurry ? 0.3f : 2f) : _jobless && _job != null) Abilities();
            if (_ask.Count > 0 || !_attrs) return;
            Learning(now);
            if (_slow.Count > 0 && Idle.Take(now, out long stop)) do _slow.Dequeue()(); while (_slow.Count > 0 && Stopwatch.GetTimestamp() < stop);
            if (CoreAt < 0)
            {
                bool enough = F.Text("Name") != "" && (F.Coaching.Count > 0 && F.Coaching.All(a => a.Name != "") || now - OpenedAt > 0.4f);
                if (!_core.Settled(now, enough && Hurry, Hurry ? CoreCap : MoreCap)) return;
                _thin = (F.Own || IsManager == true) && Hollow(_core);
                if (_thin) Before = LastFull() ?? Before;
                CoreAt = now; F.Settled = !_thin; Version++;
                if (_told < 6) { _told++; Note($"{(F.Own ? "you" : "a manager")} read{(Early ? " ahead" : "")} in {(now - OpenedAt) * 1000:0} ms; not answered: {_core.Missing()}"); }
                return;
            }
            if (!_rolesSeen) { _rolesSeen = true; if (F.Roles.All(x => x.Name == "")) OtherRoles(); }
            if (!_moreAsked) { _moreAsked = true; More(); return; }
            if (_bestAgain > 0 && now >= _bestAgain) Team(now);
            if (_best != null && F.Eleven == null && _men == null && _best.Settled(now, false, 6f)) TeamDone(now);
            else if (_men != null && _past == null) Histories(now);   // in a frame of its own
            Pasts(now);
            if (MoreAt < 0 && _more.Settled(now, Hurry && now - CoreAt > 0.25f, MoreCap))
            {
                bool blank = _thin || (F.Own || IsManager == true) && (Hollow(_more) || LastFull() is { } had && Lost(had.F, F));
                MoreAt = now; Version++;
                if (_told < 12)
                {
                    _told++;
                    Note($"the rest in {(now - CoreAt) * 1000:0} ms: {F.Feats.Count} milestones, {F.Ties.Count} people, {F.Career.Count} jobs, {F.Seasons.Count} seasons, {F.Known.Count} known for; club {(double.IsNaN(Points) ? "not in its table" : "in its table")}; games {F.Num("CurrentClubTotalGamesPlayed")} at this club, {F.Num("TotalGamesPlayed")} in all; attributes {F.Coaching.Count}+{F.Mental.Count}+{F.Knowledge.Count}; not answered: {_more.Missing()}");
                }
                if (blank) Reject(now);
                else { Kept(); if (Tries > 0) Say($"{(F.Own ? "you" : "a manager")}: full this time ({Tries} of {AgainMost})"); }
            }
            else if (Blank) Late(now);
        }

        // The values FM's own pages set beside the person (their UXML): you, your team, both genders, every kind.
        private Bindings.Key ScopeWith(TypedValue job)
        {
            TypedValue Num(int v) { var t = TypedValue.Create(v); _keep.Add(t); return t; }
            return Fm.Place((name, e) => Note($"'{name}' set, but: {Hover.FirstLine(e.Message)}"),
                ("person", Src), ("human", _you), ("team", _yourTeam), ("gender", Num(2)), ("milestoneid", Num(-1)), ("type", Num(-1)), ("jobtype", job),
                ("club", Src));   // as FM's own profile page sets it: a person's JobType is asked with it
        }

        private void Start()
        {
            SaveCheck.Manager(Src);
            _you = _human; _yourTeam = _humanTeam;
            try { _scope = ScopeWith(null); } catch (Exception e) { Note("asked without FM's contexts: " + Hover.FirstLine(e.Message)); _scope = default; }
            Req(Src, "UniqueId", v =>
            {
                string id = Str(v);
                if (id == "" || F.Text("UniqueId") == id) return;
                F.T["UniqueId"] = id;
                Before = Men.LastOrDefault(m => m != this && !m.Old && m.Full && m.F.Text("UniqueId") == id) ?? Before;
                if (Before is { Old: false, F: { Eleven: not null, ElevenOpen: false } }) Eleven(Before.F);
            }, _core);
            foreach (var flag in Flags)
                Req(Src, flag, v =>
                {
                    bool on = Fm.Num(v) is { } n && !double.IsNaN(n) ? n != 0 : Str(v).Equals("true", StringComparison.OrdinalIgnoreCase);
                    F.N[flag] = on ? 1 : 0;
                    F.Nation = F.Num("IsManagingNationalTeam") > 0 && !(F.Num("IsManagingClub") > 0) && !(F.Num("IsClubManager") > 0) && !(F.Num("IsCurrentHuman") > 0 && F.Text("FullContract.MainTeam.Name") != "");
                    if (flag == "IsCurrentHuman" && on) F.Own = true;
                    _nationOnly = F.Num("IsManagingNationalTeam") > 0 && Flags.All(f => f == "IsManagingNationalTeam" || !(F.Num(f) > 0));
                    if (on && !_nationOnly) { IsManager = true; _judged = true; }
                    else if (Flags.All(f => F.N.TryGetValue(f, out var x) && x == 0)) IsManager = false;
                }, _core);
            Req(Src, "JobType", v => { if (_job == null && v.Get() != null) { _job = Fm.Rewrap(v); _keep.Add(_job); } }, _core);
            Req(Src, "Name", v => { Raw = v.AsString() ?? ""; F.T["Name"] = Fm.Text(Raw); if (F.Text("Name") != "") Out.AddPrivate(new[] { F.Text("Name") }); }, _core);
            foreach (var path in Core) Both(path, _core);
            Req(Src, "DateOfBirth", v => F.Born = TransferPlan.DateOf(Str(v)), _core);
            Req(Src, "Nation", v => { if (v.Get() != null) Nation = Fm.Rewrap(v); }, _core);
            foreach (bool nation in new[] { false, true })
            {
                string c = nation ? "NationalTeamContract." : "FullContract.";
                Req(Src, c + "MainTeam", v =>
                {
                    if (v.Get() == null || nation != F.Nation && Club != null) return;
                    Club = v.Get(); ClubSrc = Fm.Rewrap(v);
                }, nation ? null : _core);
                Req(Src, c + "MainTeam.Name", v => { string raw = v.AsString() ?? ""; F.T[c + "MainTeam.Name"] = Fm.Text(raw); if (!nation || F.Nation) ClubRaw = raw; }, nation ? null : _core);
                foreach (var path in Terms) Both(c + path, nation ? null : _core);
            }
            Fm.Once("game.GameStartDate", v => F.Began = TransferPlan.DateOf(Str(v)));
            Fm.Once("game.CurrentGameDate", v => { F.Today = ContractPlan.GameDate(v?.AsString()); Version++; });
            Tendencies("TendenciesTendsTo", F.Tends); Tendencies("TendenciesTendsNotTo", F.TendsNot);
            foreach (var kind in Kinds)
                List($"StaffRoles.{kind}StaffRoles", l => Rows(l, 12, row =>
                {
                    var a = new Attr { Kind = kind }; F.Roles.Add(a);
                    Req(row, "JobString", v => { a.Name = Str(v); if (kind != "Managerial" && a.Name != "" && JobFor(a.Name) == null) Req(row, "JobType", x => Met(a, x), null); }, _core);
                    Req(row, "PropertyValue", v => a.Value = Fm.Num(v) ?? double.NaN, _core);
                    // the attributes are asked for a job, as FM's page asks with the role chosen in its list
                    if (kind == "Managerial") Req(row, "JobType", v => { if (v.Get() == null || _roleJobs.Any(x => x.Of == a)) return; var t = Fm.Rewrap(v); _keep.Add(t); _roleJobs.Add((a, t)); Met(a, v); }, _core);
                }), _core);
            List("StaffHistory", l =>
            {
                F.Career.Clear();
                Rows(l, 40, row =>
                {
                    var j = new Job(); var t = new Link(); j.Tag = t; F.Career.Add(j);
                    int from = 0, to = 0; string fm = "", start = "";
                    void Told() { j.Years = Years(fm, from, to); if (from > 0) j.From = TransferPlan.DateOf(start); if (_current == j && F.Text("StaffStart") != "") F.JobFrom = TransferPlan.DateOf(F.Text("StaffStart")); }
                    Req(row, "DateYearsRangeShort", v => { fm = Str(v); if (_current == null && fm.EndsWith("-")) _current = j; Told(); }, _core);
                    Req(row, "StartDate", v => { start = Str(v); from = TransferPlan.DateOf(start).Year; if (_current == null && fm.EndsWith("-")) _current = j; if (_current == j) F.T["StaffStart"] = start; Told(); }, _core);
                    Req(row, "EndDate", v => { j.To = TransferPlan.DateOf(Str(v)); to = j.To.Year; Told(); }, null);
                    Req(row, "Team", v => t.Obj = v.Get(), _core);
                    Req(row, "Team.Name", v => { t.Raw = v.AsString() ?? ""; j.Club = t.Name = Fm.Text(t.Raw); }, _core);
                    // FM's column writes the job itself or a record of it
                    Req(row, "ContextJob", v => { string s = Str(v); if (s != "" && s.Any(char.IsLetter)) j.Role = s; }, _core);
                    Req(row, "ContextJob.JobString", v => { string s = Str(v); if (s != "") j.Role = s; }, null);
                    Req(row, "ContextJob.DisplayValue", v => { string s = Str(v); if (s != "") j.Role = s; }, null);
                });
            }, _core);
            List("ManagerKnownFor", l => { F.Known.Clear(); for (int i = 0, n = Math.Min(Fm.N(l), 60); i < n; i++) if (l[i] != null) F.Known.Add(l[i]); }, _core);
            List("JobHistory", l =>
            {
                F.Seasons.Clear();
                Rows(l, 60, row =>
                {
                    var s = new Season(); F.Seasons.Add(s);
                    void T(string path, Action<string> into) => Req(row, path, v => into(Str(v)), _core);
                    T("ManagerHistoryYear", x => s.Year = x); T("ManagerHistoryPosition", x => s.Place = x); T("ManagerHistoryTrophies", x => s.Trophies = x); T("ManagerHistoryAwards", x => s.Awards = x);
                    Named(row, "ManagerHistoryTeam", x => s.Club = x); Named(row, "ManagerHistoryLeague", x => s.League = x);
                });
            }, _core);
        }

        // A club or competition: its name, or the text FM gives for it
        private void Named(TypedValue row, string path, Action<string> into)
        {
            bool named = false;
            Req(row, path, v => { string s = Str(v); if (!named && s != "" && s.Any(char.IsLetter) && !s.Contains("Reference")) into(s); }, _core);
            Req(row, path + ".Name", v => { string s = Str(v); if (s != "") { named = true; into(s); } }, null);
        }

        private void Rows(Il2CppSystem.Collections.IList l, int most, Action<TypedValue> each)
        {
            for (int i = 0, n = Math.Min(Fm.N(l), most); i < n; i++) { var row = Fm.AsTyped(l[i]); if (row != null) { _keep.Add(row); each(row); } }
        }

        private void Tendencies(string path, List<Attr> into) => List(path, l =>
        {
            into.Clear();
            Rows(l, 40, row => { var a = new Attr(); into.Add(a); Req(row, "DisplayString", v => a.Text = Str(v), _core); });
        }, _core);

        // The attributes are asked with the job they are looked at for: FM marks the ones it needs.
        private void Abilities()
        {
            _attrs = true; _jobless = _job == null;
            if (_job != null) try { _scope = ScopeWith(_job); } catch { }
            foreach (var (path, into) in new[] { (AttrLists[0], F.Coaching), (AttrLists[1], F.Mental), (AttrLists[2], F.Knowledge), (AttrLists[3], F.Analysis), (AttrLists[4], F.Medical) })
                List(path, l =>
                {
                    into.Clear();
                    Rows(l, 12, row =>
                    {
                        var a = new Attr(); into.Add(a);
                        Req(row, "Name", v => a.Name = Str(v), _core);
                        Req(row, "PropertyValue", v => a.Value = Fm.Num(v) ?? double.NaN, _core);
                        Req(row, "DisplayString", v => a.Text = Str(v), _core);
                        bool marked = false;
                        Req(row, "AttributeHighlightCategory", v =>
                        {
                            bool counts = Fm.Num(v) == 2;
                            if (!_learns || !marked) { a.Key = counts; marked = true; }
                            else if (a.Key != counts && _mixed++ == 0) Note("role: FM changed what it marks for the job while another role was asked about: not taken");
                        }, _core);
                    });
                }, _core);
        }

        // ---- what a role needs ------------------------------------------------------------------------------------------------------

        // FM gives the attributes for a job (the name jobtype beside the ask) and marks those that count for it. Which those are is the same
        // for everybody: asked once a save for each role, one role after the other, when the list is first opened; the one picked goes first.
        private sealed class Study { public string Role; public Answers In; public float At; public int Rows, Told; public readonly HashSet<string> Needs = new(); public readonly List<(Bindings.Key, Bindings.ValueChangedCallback)> Handles = new(); }
        private readonly Queue<Action> _study = new();
        private readonly List<string> _next = new();
        private readonly HashSet<string> _never = new();   // FM didn't say: not asked again in this reading
        private Study _on;
        private bool _learns, _waited, _rolesSeen, _nationOnly, _judged;
        private int _mixed;
        private const float StudyCap = 3f, JobWait = 0.35f;

        private void Unlearn() { if (_on != null) Fm.Release(_on.Handles); _on = null; _next.Clear(); _study.Clear(); }

        private void Met(Attr role, TypedValue job)
        {
            if (job?.Get() == null) return;
            if (role.Name == "") _unnamed.Add((role, Fm.Rewrap(job)));
            else if (JobFor(role.Name) == null) RoleJobs.Add((role.Kind, role.Name, Fm.Rewrap(job)));
        }
        private readonly List<(Attr Of, TypedValue Job)> _unnamed = new();   // FM gave the job before its name

        // first: it is picked and waited for
        public void Learn(string role, bool first)
        {
            foreach (var (of, job) in _unnamed.Where(x => x.Of.Name != "")) if (JobFor(of.Name) == null) RoleJobs.Add((of.Kind, of.Name, job));
            _unnamed.RemoveAll(x => x.Of.Name != "");
            if (Closed || RoleNeeds.ContainsKey(role) || _never.Contains(role) || JobFor(role) == null) return;
            if (first) _waited = true;
            if (_on?.Role == role) return;
            _next.Remove(role);
            if (first) _next.Insert(0, role); else _next.Add(role);
        }

        private void Learning(float now)
        {
            if (_on == null)
            {
                _next.RemoveAll(RoleNeeds.ContainsKey);
                if (_next.Count == 0) { _waited = false; return; }
                string role = _next[0]; _next.RemoveAt(0);
                Bindings.Key place;
                try { place = ScopeWith(JobFor(role)); } catch (Exception e) { Note($"role {role}: {Hover.FirstLine(e.Message)}"); return; }
                _learns = true;
                var s = _on = new Study { Role = role, In = new Answers("managerpage.roles"), At = now };
                void Of(TypedValue from, string path, Action<TypedValue> sink) => Ask(from, path, v => { if (_on == s) sink(v); }, s.In, () => place, _study, s.Handles);
                foreach (var path in AttrLists)
                {
                    bool have = false;
                    Of(Src, path, v =>
                    {
                        var l = Fm.AsList(v);
                        if (l == null || have) return;
                        have = true;
                        Rows(l, 12, row =>
                        {
                            string name = ""; double mark = double.NaN; s.Rows++;
                            void Both() { if (name == "" || double.IsNaN(mark)) return; if (mark == 2) s.Needs.Add(name); s.Told++; mark = double.NaN; }
                            Of(row, "Name", x => { if (name == "") { name = Str(x); Both(); } });
                            bool marked = false;
                            Of(row, "AttributeHighlightCategory", x => { if (marked || Fm.Num(x) is not { } n || double.IsNaN(n)) return; marked = true; mark = n; Both(); });
                        });
                    });
                }
            }
            long until = 0;
            if (_study.Count > 0 && (_waited ? (until = Idle.ForPage()) != 0 : Idle.Take(now, out until))) do _study.Dequeue()(); while (_study.Count > 0 && Stopwatch.GetTimestamp() < until);
            bool all = _study.Count == 0 && _on.In.AllIn;
            if (!all && now - _on.At < StudyCap) return;
            var d = _on; _on = null;
            _study.Clear(); Fm.Release(d.Handles);
            bool known = d.Told > 0 && (all || d.Told == d.Rows);
            if (known) RoleNeeds[d.Role] = d.Needs; else _never.Add(d.Role);
            if (_roleNotes++ < 24) Out.Line($"managerpage: role {d.Role}: {(known ? $"needs {(d.Needs.Count == 0 ? "nothing" : string.Join(", ", d.Needs))}" : "FM doesn't say what it needs")}; {d.Told} of {d.Rows} attributes, {(now - d.At) * 1000:0} ms{(all ? "" : ", not answered: " + d.In.Missing())}");
            // the same as FM marks for the job they have, or the list is wrong
            if (known && _jobNotes < 4 && JobOf(F)?.Name == d.Role && AllOf(F).Where(a => a.Key).Select(a => a.Name).ToHashSet() is { Count: > 0 } marks && !marks.SetEquals(d.Needs)) { _jobNotes++; Out.Line($"managerpage: role {d.Role}: but FM marks {string.Join(", ", marks)} for the job"); }
        }

        // FM had no roles for them (never seen for you, whom FM's own page shows without the list): those of anyone read before, else of your
        // assistant or best coach. How well each suits them isn't known then.
        private void OtherRoles()
        {
            if (RoleJobs.Count >= 4) { F.Roles = RoleJobs.Select(x => new Attr { Kind = x.Kind, Name = x.Name }).ToList(); Version++; Note($"role: FM has none for {(F.Own ? "you" : "a manager")}, {F.Roles.Count} from someone read before"); return; }
            if (_yourTeam == null) return;
            bool said = false;
            foreach (var kind in Kinds)
                Req(_yourTeam, $"AssistantManagerOrBestCoach.StaffRoles.{kind}StaffRoles", v =>
                {
                    var l = Fm.AsList(v);
                    if (l == null || Fm.N(l) == 0 || F.Roles.Any(x => x.Kind == kind && x.Name != "")) return;
                    if (!said) { said = true; Note($"role: FM has none for {(F.Own ? "you" : "a manager")}, those of a coach of yours are asked for"); }
                    F.Roles.RemoveAll(x => x.Kind == kind);
                    Rows(l, 12, row =>
                    {
                        var a = new Attr { Kind = kind }; F.Roles.Add(a);
                        Req(row, "JobString", x => { a.Name = Str(x); if (JobFor(a.Name) == null) Req(row, "JobType", y => Met(a, y), null); }, null);
                    });
                }, null);
        }

        private void More()
        {
            foreach (var path in Later) Both(path, _more);
            List("CareerMilestones.MilestoneList", l =>
            {
                F.Feats.Clear();
                Rows(l, 150, row =>
                {
                    var x = new Feat { Category = -1 }; F.Feats.Add(x);
                    Req(row, "MilestoneString", v => x.Text = Str(v).Replace('\n', ' '), _more);
                    Req(row, "MilestoneCategory", v => x.Category = (int)(Fm.Num(v) ?? -1), _more);
                    Req(row, "MilestoneDate", v => x.Year = TransferPlan.DateOf(Str(v)).Year, _more);
                });
            }, _more);
            if (F.Own) List("HumanRelationshipPeopleCombinedList", l =>
            {
                _ties.Clear();
                Rows(l, 60, row =>
                {
                    var t = new Tie(); var at = new Link { Person = true }; t.Tag = at; _ties.Add(t);
                    try { at.Obj = row.Get(); } catch { }
                    Req(row, "Name", v => { at.Raw = v.AsString() ?? ""; t.Name = at.Name = Fm.Text(at.Raw); if (t.Name != "") Out.AddPrivate(new[] { t.Name }); Sort(); }, _more);
                    Req(row, "RelationshipWithHuman.RelationshipString", v => { t.Text = Str(v); Sort(); }, _more);
                    Req(row, "RelationshipWithHuman.RelationshipValue", v => { t.Value = Fm.Num(v) ?? double.NaN; Sort(); }, _more);
                });
            }, _more);
            if (ClubSrc == null) return;
            Req(ClubSrc, "Division.Name", v => F.T["League"] = Str(v), _more, false);
            Req(ClubSrc, "RecentFormValuesAllComps", v =>
            {
                var l = Fm.AsList(v);
                if (l == null) return;
                F.Form = Results(l);
            }, _more, false);
            // FM's code (Fm Skin/tools/fm-names/reference-contexts.txt): CurrentStage is asked with a team, LeagueTable with a type, and an
            // ask without them is never sent. That was the empty league box of 0.10.16.
            Req(ClubSrc, "LeaguePosition", v => { var n = Fm.Num(v); if (n > 0 && double.IsNaN(Place)) Place = n.Value; }, _more, false);
            bool have = false, mine = false;
            Req(ClubSrc, "Division.CurrentStage.LeagueTable", v =>
            {
                var l = Fm.AsList(v);
                if (l == null || have || Fm.N(l) == 0) return;
                have = true;
                Rows(l, 40, row => Req(row, "Team.Name", n =>
                {
                    // its place is often in by itself already: that says nothing about the row (0.10.20: no points for it)
                    if (mine || !string.Equals(Str(n), F.Team, StringComparison.OrdinalIgnoreCase)) return;
                    mine = true;
                    Req(row, "TablePosition", x => Place = Fm.Num(x) ?? double.NaN, _more, false);
                    Req(row, "LeaguePoints", x => Points = Fm.Num(x) ?? double.NaN, _more, false);
                    Req(row, "LeagueGoalDifference", x => Diff = Fm.Num(x) ?? double.NaN, _more, false);
                    Req(row, "LeagueGamesPlayed", x => Played = Fm.Num(x) ?? double.NaN, _more, false);
                }, _more, false));
            }, _more, TableScope());
        }

        // ---- the best eleven of their players: asked for only when it is opened ----------------------------------------------------

        // Asked as FM's own Club History page is by ClubHistory (seen working for Arsenal in 0.10.20): of the club, with the team
        // and the year beside it. Year 0 is all FM has on record. Where they had the club for all of that, it is their best eleven
        // as FM itself has it; else it is put together from their seasons.
        private Answers _best;
        private float _bestAt;
        private readonly List<Pick> _picks = new();
        private readonly List<Action> _seasons = new();
        private bool _whole;
        private float _bestAgain = -1f;
        private int _bestTries;

        private void Eleven(Facts of) { F.Eleven = of.Eleven; F.Led = of.Led; F.LeagueAssists = of.LeagueAssists; F.ElevenOpen = false; }

        public void Team(float now)
        {
            if (_best != null || Closed || now < _bestAgain) return;
            _bestAgain = -1f;
            _best = new Answers("managerpage.eleven"); _bestAt = now;
            string manager = _current?.Role ?? "";
            var led = F.Career.Where(j => j == _current || manager != "" && j.Role == manager).ToList();
            _whole = led.Count == 1 && led[0] == _current && Began(led[0].From, F.Began);
            foreach (var j in led)
            {
                if (j.Tag is not Link { Obj: not null } t || Fm.AsTyped(t.Obj) is not { } team) continue;
                _keep.Add(team);
                if (j.Club != "") _clubs.Add(j.Club);
                bool found = false;
                Req(team, "Club", c =>
                {
                    if (found || c.Get() == null) return;
                    found = true;
                    var club = Fm.Rewrap(c); _keep.Add(club);
                    Req(club, "Name", x => { string s = Str(x); if (s != "") _clubs.Add(s); }, null, false);
                    Req(team, "Name", x => { string s = Str(x); if (s != "") _clubs.Add(s); }, null, false);
                    var all = YearScope(club, team, TypedValue.Create(0));
                    if (led.Count == 1) Season(club, "", all);
                    void Each() => SeasonsOf(club, team, j, led.Count > 1, all);
                    if (_whole) _seasons.Add(Each); else Each();
                }, _best, false);
            }
            if (led.Count == 0) F.Eleven = new();
            Version++;
        }

        private void SeasonsOf(TypedValue club, TypedValue team, Job j, bool more, Bindings.Key all)
        {
            bool have = false; int tries = _bestTries;
            Req(club, "AllTimeBestXI.AllTimeBestXISeasonList", v =>
            {
                var l = Fm.AsList(v);
                if (l == null || have || tries != _bestTries || Fm.N(l) == 0) return;
                have = true;
                Rows(l, 120, row =>
                {
                    string season = ""; TypedValue year = null; bool asked = false;
                    void Go()
                    {
                        if (asked || season == "" || year == null || !InCharge(season, j.From, j.To)) return;
                        asked = true;
                        Season(club, season + (more ? "|" + j.Club : ""), YearScope(club, team, year));
                    }
                    Req(row, "DisplayValue", x => { season = Str(x); Go(); }, _best);
                    Req(row, "PropertyValue", x => { year = Fm.Rewrap(x); _keep.Add(year); Go(); }, _best);
                });
            }, _best, all);
        }

        private void Season(TypedValue club, string season, Bindings.Key scope)
        {
            bool have = false; int tries = _bestTries;
            Req(club, "AllTimeBestXI.AllTimeBestXITeam", v =>
            {
                var l = Fm.AsList(v);
                if (l == null || have || tries != _bestTries || Fm.N(l) == 0) return;   // too late, and asked for again: not twice
                have = true;
                Rows(l, 11, row =>
                {
                    var p = new Pick { Season = season }; var t = new Link { Person = true }; p.Tag = t; _picks.Add(p);
                    Req(row, "BestPlayer", x => t.Obj = x.Get(), _best, scope);
                    Req(row, "BestPlayer.Name", x => { t.Raw = x.AsString() ?? ""; p.Name = t.Name = Fm.Text(t.Raw); p.Key = Faces.Id(t.Raw, t.Name) ?? ""; if (p.Name != "") Out.AddPrivate(new[] { p.Name }); }, _best, scope);
                    Req(row, "Position", x => p.Spot = Fm.Num(x) is { } n && !double.IsNaN(n) ? (int)n : Spots.Mask(Str(x)), _best, scope);
                    Req(row, "BestPlayer.BestXIRating", x => p.Rating = Fm.Num(x) ?? double.NaN, _best, scope);
                    Req(row, "BestPlayer.BestXIAppearances", x => p.Games = Fm.Num(x) ?? double.NaN, _best, scope);
                    Req(row, "BestPlayer.BestXIGoals", x => p.Goals = Fm.Num(x) ?? double.NaN, _best, scope);
                });
            }, _best, scope);
        }

        private Bindings.Key YearScope(TypedValue club, TypedValue team, TypedValue year)
        {
            var place = ClubAsk.PlaceOf(club, team, year);
            _keep.Add(place);
            return place.Key;
        }

        private void TeamDone(float now)
        {
            var (men, led) = Chosen(_picks, _whole, F.Began.Year);
            if (men.Count == 0 && _seasons.Count > 0)
            {
                // nothing for all time after all: season by season
                _best = new Answers("managerpage.eleven"); _whole = false;
                foreach (var ask in _seasons) ask();
                _seasons.Clear();
                return;
            }
            if (men.Count == 0 && !_best.AllIn && _bestTries < AgainMost)
            {
                // no answer is not "none": the one read before stays, or it is asked for again
                bool had = LastFull() is { F: { Eleven: { Count: > 0 } } } was;
                Say($"best eleven: FM didn't answer in {now - _bestAt:0.0} s ({_best.Missing()}): {(had ? "the one read before is kept" : $"asked again in {AgainAfter:0} s ({_bestTries + 1} of {AgainMost})")}");
                if (had) Eleven(LastFull().F);
                else { F.ElevenOpen = true; _best = null; _bestTries++; _bestAgain = now + AgainAfter; _picks.Clear(); }
                Version++;
                return;
            }
            F.ElevenOpen = men.Count == 0 && !_best.AllIn;
            _men = men; F.Led = led;
            Note($"best eleven: {men.Count} men {string.Join(" ", led)}, of {_picks.Count} picks{(_whole ? ", FM's own for the club" : "")}, {(now - _bestAt) * 1000:0} ms; not answered: {_best.Missing()}");
        }

        // Their assists, which FM's best elevens don't have: from each man's own career, the seasons on FM's Career Stats page (they
        // need nothing beside the player). Its lines count league games, the table under them every kind of competition, so both are
        // read, of the seasons at these clubs only. (0.10.23 read the profile's short list, which has league games alone, and gave up
        // before FM had answered: nobody got any.)
        private sealed class Past { public Star Man; public double Games, Goals; public readonly List<Spell> Lines = new(); public readonly Spell Now = new(); public readonly List<Stay> Stays = new(); public string Club = ""; public int All; }
        private sealed class Stay { public string Years = ""; public double Games = double.NaN, Assists = double.NaN; }
        private readonly HashSet<string> _clubs = new(StringComparer.OrdinalIgnoreCase);   // the clubs the eleven is of, by their names and their teams'
        private readonly List<Past> _pasts = new();
        private List<Star> _men;
        private Answers _past;
        private float _pastAt, _pastLast, _pastStill, _pastNext;
        private int _pastGot, _pastSeen, _pastTold;
        private const float ElevenWait = 0.8f, PastQuiet = 0.6f, PastCap = 10f;

        private void Histories(float now)
        {
            _past = new Answers("managerpage.assists"); _pastAt = _pastLast = now; _pastStill = 0; _pastGot = 0; _pastSeen = -1; _pasts.Clear();
            int season = F.Today.Month >= 7 ? F.Today.Year : F.Today.Year - 1;
            foreach (var man in _men)
            {
                if (man.Tag is not Link { Obj: not null } t || Fm.AsTyped(t.Obj) is not { } who) continue;
                _keep.Add(who);
                var p = new Past { Man = man, Games = man.Games, Goals = man.Goals }; _pasts.Add(p);
                p.Now.Year = season;
                bool have = false;
                Slow(who, "CareerStatsPerSeason", v =>
                {
                    var l = Fm.AsList(v);
                    if (l == null || have || Fm.N(l) == 0) return;
                    have = true;
                    p.All = Fm.N(l);
                    Rows(l, 60, row =>
                    {
                        var s = new Spell(); bool ours = false, asked = false;
                        void Go()
                        {
                            if (asked || !ours || s.Year < F.Began.Year) return;
                            asked = true;
                            p.Lines.Add(s);
                            Slow(row, "Appearances", x => s.LeagueGames = Count(x), _past);
                            Slow(row, "Goals", x => s.LeagueGoals = Count(x), _past);
                            Slow(row, "SeasonStatLeagueOnly.Assists", x => s.LeagueAssists = Count(x), _past);
                            bool rows = false;
                            Slow(row, "SeasonStats", x =>
                            {
                                var kinds = Fm.AsList(x);
                                if (kinds == null || rows || Fm.N(kinds) == 0) return;
                                rows = true;
                                Rows(kinds, 12, kind =>
                                {
                                    var c = new Comp(); s.Rows.Add(c);
                                    Slow(kind, "Type", y => c.Kind = Str(y), _past);
                                    // starts and games from the bench, as FM's own cell has them: "12 (7)"
                                    Slow(kind, "OverallAppearances.PropertyValue", y => c.Starts = Count(y), _past);
                                    Slow(kind, "OverallAppearances.Count", y => c.Subs = Count(y), _past);
                                    Slow(kind, "Goals", y => c.Goals = Count(y), _past);
                                    Slow(kind, "Assists", y => c.Assists = Count(y), _past);
                                });
                            }, _past);
                        }
                        Slow(row, "SeasonYearLong", x => { string y = Str(x); s.Year = SeasonStart(y); s.Sure = y.Contains('/') || y.Contains('-'); Go(); }, _past);
                        Slow(row, "Team.Name", x => { ours |= _clubs.Contains(Str(x)); Go(); }, _past);
                        Slow(row, "Name", x => { ours |= _clubs.Contains(Str(x)); Go(); }, null);
                    });
                }, _past);
                // the profile's short list too: it was seen to answer (0.10.23), and is there for a man whose seasons aren't
                bool stays = false;
                Slow(who, "HistorySummaryByTeam", v =>
                {
                    var l = Fm.AsList(v);
                    if (l == null || stays || Fm.N(l) == 0) return;
                    stays = true;
                    Rows(l, 30, row =>
                    {
                        bool asked = false;
                        void Is(string name)
                        {
                            if (asked || !_clubs.Contains(name)) return;
                            asked = true;
                            var s = new Stay(); p.Stays.Add(s);
                            Slow(row, "SeasonYear", x => s.Years = Str(x), _past);
                            Slow(row, "Appearances", x => s.Games = Count(x), _past);
                            Slow(row, "Assists", x => s.Assists = Count(x), _past);
                        }
                        Slow(row, "Team.Name", x => Is(Str(x)), _past);
                        Slow(row, "Name", x => Is(Str(x)), null);
                    });
                }, _past);
                Slow(who, "Club.Name", x => p.Club = Str(x), null);
                Slow(who, "ClubAppearancesThisSeason", x => p.Now.Games = Count(x), null);
                Slow(who, "ClubGoalsThisSeason", x => p.Now.Goals = Count(x), null);
                Slow(who, "ClubAssistsThisSeason", x => p.Now.Assists = Count(x), null);
            }
        }

        // "31 (4)": 35
        private static double Count(TypedValue v)
        {
            if (Fm.Num(v) is { } n && !double.IsNaN(n)) return n;
            var m = System.Text.RegularExpressions.Regex.Matches(Str(v), @"\d+");
            return m.Count == 0 ? double.NaN : m.Sum(x => double.Parse(x.Value, System.Globalization.CultureInfo.InvariantCulture));
        }

        // Read ahead, the eleven waits for all of it. On a page that is open it waits a moment at most, is shown as FM has it, and
        // gets its assists once, when they are all there.
        private void Pasts(float now)
        {
            if (_men == null || _past == null) return;
            // a frame FM was busy in counts as one frame: answers come between frames, not during them
            _pastStill = _past.Got != _pastGot || _slow.Count > 0 ? 0 : _pastStill + Math.Min(now - _pastLast, Answers.Frame);
            _pastGot = _past.Got; _pastLast = now;
            bool done = _slow.Count == 0 && (_past.AllIn || _pastStill > PastQuiet) || now - _pastAt > PastCap;
            if (!done)
            {
                if (F.Eleven == null && !Early && now - _pastAt > ElevenWait) { F.Eleven = _men; Version++; }
                return;
            }
            if (_pastSeen == _past.Got || now < _pastNext) return;
            _pastSeen = _past.Got; _pastNext = now + 0.3f;
            var said = new List<string>();
            Add(_pasts.SelectMany(p => p.Lines).ToList());
            foreach (var p in _pasts)
            {
                p.Man.Games = p.Games; p.Man.Goals = p.Goals;
                string found = Assist(p.Man, p.Lines, _clubs.Contains(p.Club) ? p.Now : null, F.Began.Year);
                if (double.IsNaN(p.Man.League) && p.Man.Seasons.All(s => SeasonStart(s) == 0)) p.Man.League = Stays(p.Stays.Select(s => (s.Years, s.Assists)).ToList(), F.Began.Year);
                said.Add(found + (p.Stays.Count > 0 ? $" [short list {string.Join(" ", p.Stays.Select(s => $"{s.Years}: {s.Games:0}, {s.Assists:0}"))}]" : ""));
            }
            F.LeagueAssists = LeagueOnly(_men, m => _pasts.FirstOrDefault(p => p.Man == m) is { } p ? (p.Games, p.Goals) : (m.Games, m.Goals));
            F.Eleven = _men;
            Version++;
            if (_pastTold++ >= 2) return;
            Note($"assists for {_men.Count(m => m.Assists >= 0)} of {_men.Count}{(F.LeagueAssists ? ", in the league only" : "")}, {(now - _pastAt) * 1000:0} ms, {_past.Asked} asks; games by FM's eleven/his seasons: {string.Join("; ", said)}; seasons there of all {string.Join(" ", _pasts.Select(p => $"{p.Lines.Count}of{p.All}"))}; not answered: {_past.Missing()}");
            if (_pasts.OrderByDescending(p => p.Lines.Count(s => s.Rows.Count > 0)).FirstOrDefault() is { } one)
                foreach (var s in one.Lines.OrderBy(s => s.Year).TakeLast(3))
                    Note($"assists: a season as FM has it: {s.Year}, league {s.LeagueGames:0} games {s.LeagueGoals:0} goals {s.LeagueAssists:0} assists; {string.Join(", ", s.Rows.Select(r => $"'{r.Kind}' {r.Starts:0}+{r.Subs:0} {r.Goals:0} {r.Assists:0}"))}; together {s.Games:0} {s.Goals:0} {s.Assists:0}");
        }

        private Bindings.Key TableScope()
        {
            var type = TypedValue.Create(0); _keep.Add(type);
            return Fm.Place(null, ("team", ClubSrc), ("leaguetabletype", type));
        }

        private readonly List<Tie> _ties = new();
        private readonly List<(Attr Of, TypedValue Job)> _roleJobs = new();
        private Job _current;   // the job with no end yet, in their history
        private void Sort() => F.Ties = _ties.Where(t => t.Name != "" && t.Text != "").OrderByDescending(t => double.IsNaN(t.Value) ? double.MinValue : t.Value).ToList();

        // The last five, oldest first as FM's own row has them
        private static List<char> Results(Il2CppSystem.Collections.IList l)
        {
            var all = new List<char>();
            for (int i = 0, n = Math.Min(Fm.N(l), 5); i < n; i++)
            {
                char r = '?';
                try { r = OppLeague.Result(l[i].ToString()); } catch { }
                if (r == '?') try { var x = Fm.Num(Fm.AsTyped(l[i])); if (x != null) r = OppLeague.Result((int)Math.Round(x.Value)); } catch { }
                if (r == '?') try { r = OppLeague.Result(l[i].Unbox<int>()); } catch { }
                if (r != '?') all.Add(r);
            }
            return all;
        }
    }

    private sealed class Link { public Il2CppSystem.Object Obj; public string Raw = "", Name = ""; public bool Person; }

    // Every role FM has for staff, with its own value for it, and which attributes each needs: of this save, from whoever was read
    private static readonly List<(string Kind, string Name, TypedValue Job)> RoleJobs = new();
    private static readonly Dictionary<string, HashSet<string>> RoleNeeds = new();
    private static readonly HashSet<string> NotKnown = new();
    private static TypedValue JobFor(string role) => role == "" ? null : RoleJobs.FirstOrDefault(x => x.Name == role).Job;
    private static int _roleNotes, _jobNotes;
    private static readonly string[] AttrLists = { "AttributesCoaching", "AttributesCoachingMental", "AttributesCoachingKnowledge", "AttributesScouting", "AttributesMedical" };

    private static readonly string[] Flags = { "IsClubManager", "IsManagingClub", "IsManagingNationalTeam", "IsCurrentHuman" };
    private static readonly string[] Terms = { "Wage", "Wage.DisplayValue", "EndDateShortText", "ContractTimeRemainingDecription", "PrimaryJob.DisplayValue" };

    private static readonly string[] Core =
    {
        "Age", "Nation.ThreeLetterName", "JobString", "InternationalCapsAndGoalsString", "Personality", "MediaHandling", "LanguagesSpokenText", "CityOfBirth.Name", "NationOfBirth.Name",
        "CoachingBadges.CoachingQualificationBadgeString", "CoachingBadges.CoachingQualificationBadgeID", "CoachingBadges.CoachingQualificationStudyString", "CoachingBadges.IsTakingCoachingCourse",
        "FavouredClubs.FavouredClubsListString", "ShortTermPlanListCount", "LongTermPlanListCount",
        "PreferredFormationString", "PreferredOutOfPossessionFormationString", "MostLikelyTacticalStyle", "PreferredMentality", "PreferredPressing", "PreferredMarking",
        "CurrentClubDaysInCharge", "CurrentClubTotalGamesPlayed", "CurrentClubTotalGamesWon", "CurrentClubTotalGamesDrawn", "CurrentClubTotalGamesLost", "CurrentClubTotalGoalsFor", "CurrentClubTotalGoalsAgainst",
        "CurrentClubTotalLeagueWins", "CurrentClubTotalCupWins", "CurrentClubTotalNoPromotions", "CurrentClubTotalNoRelegations",
        "CurrentNationTotalGamesPlayed", "CurrentNationTotalGamesWon", "CurrentNationTotalGamesDrawn", "CurrentNationTotalGamesLost", "CurrentNationTotalGoalsFor", "CurrentNationTotalGoalsAgainst", "CurrentNationTotalCupWins",
        "NumberOfPlayersBought", "NumberOfPlayersSold", "NumberOfPlayersReleased", "HasSetPiecePreferences", "SetPieceDeliveryPreferenceString", "SetPieceAimForPreferenceString", "SetPieceAttackingNumbersPreferenceString",
        "SetPieceDefensiveLinePreferenceString", "SetPieceMarkingPreferenceString", "SetPiecePostDefencePreferenceString", "SetPieceDefensiveNumbersPreferenceString",
        "RelationshipWithHuman.RelationshipString", "RelationshipWithHuman.OpinionOfHuman",
        "CareerMilestonesSummary.MilestoneAwardCount", "CareerMilestonesSummary.MilestoneHonoursCount", "CareerMilestonesSummary.MilestoneLandmarksCount",
    };

    // Over the whole career, or long texts: asked once the page has the rest
    private static readonly string[] Later =
    {
        "TotalTransferFeesIn", "TotalTransferFeesOut", "HighestFeeSpent", "HighestFeeReceived", "TotalAgentFees",
        "HighestNationalityRanking", "HighestNationRanking", "HighestContinentRanking", "HighestWorldRanking", "NumberOfClubsManaged", "NumberOfNationsManaged",
        "TotalGamesPlayed", "TotalGamesWon", "TotalGamesDrawn", "TotalGamesLost", "TotalGoalsFor", "TotalGoalsAgainst", "ClubTotalLeagueWins", "TotalCupsWins", "ClubTotalNoPromotions", "ClubTotalNoRelegations",
        "LongestTimeAtClub", "ClubManagedLongestPeriod", "HumanTotalCareerEarnings", "HumanTotalGameDays", "PlayerBiographyDescriptionHeader", "PlayerBiographyDescriptionBody",
    };

    // ---- your own, before you open it -------------------------------------------------------------------------------------------

    private static bool _aheadDone;
    private static int _aheadTries;
    private static float _aheadNext;
    private static Man _ahead;

    private static void Ahead(float now)
    {
        if (_aheadDone || now < _aheadNext || !Settings.On("ManagerProfile")) return;
        if (_ahead == null || _ahead.Closed)
        {
            _aheadNext = now + 0.25f;
            if (League.BeforeCareer || !League.Ready || MatchMode.Live || !Calm.MayRead("managerpage", 6f)) return;
            if (_human == null) { AskHuman(now); return; }
            _ahead = Man.Open(_human.Get(), now, true);
            _ahead.F.Own = true; _ahead.Tries = _aheadTries;
            return;
        }
        if (!Calm.MayRead("managerpage")) return;
        _ahead.Tick(now, false);
        if (_ahead.Blank)
        {
            // the one read before stays for when the page is opened; this one goes on listening until it is read again
            if (_ahead.AgainAt > 0 ? now < _ahead.AgainAt : now - _ahead.OpenedAt < 30f) return;
            _aheadDone = _ahead.AgainAt < 0; _aheadTries = _ahead.Tries + 1;
            _ahead.Close(); _ahead = null;
            return;
        }
        if (_ahead.MoreAt >= 0) _ahead.Team(now);   // the best eleven too: it is there when it is opened
        if ((_ahead.MoreAt < 0 || _ahead.F.Eleven == null) && now - _ahead.OpenedAt < 30f) return;
        _ahead.Close();
        _ahead = null; _aheadDone = true;
    }

    // ---- the page ---------------------------------------------------------------------------------------------------------------

    private sealed class Page : Part
    {
        public VisualElement Tile, Grid, Layer;
        public bool Own, Left, Held;
        public bool Eleven;               // the second panel shows the best eleven
        public float W, H, PlaceAt;
        public Rect Area;
        public Man Drawn; public int DrawnVersion = -1;
        public float DrawnAt;
        public readonly VisualElement[] Panels = new VisualElement[4];
        public readonly string[] Signs = new string[4];
        public Extras Ex;
        public (int Scale, int Ratings) Looks;
        public string Role = "", RoleDrawn = "";   // the role picked, "" for the job they have, and the one drawn: a moment later if FM is asked what it needs
        public bool RoleLit; public float RoleAt;
        public VisualElement List; public Extras ListEx;   // the list of roles, while it is open
        public override VisualElement From => Tile;
        public override void Someone(float now)
        {
            CloseRoles(this);
            At = now; Drawn = null; DrawnVersion = -1; Eleven = _eleven; Role = RoleDrawn = ""; RoleLit = false;
            if (Layer != null) Fade.Hold(Layer, () => Drawn != null, HoldCap + 0.2f, 0.1f);
        }
    }
    private static Page _page;
    private static bool _eleven;          // the view last chosen, kept from one manager to the next

    private static void DropPage()
    {
        var p = _page;
        _page = null; Rest.Clear();
        if (p == null) return;
        CloseRoles(p);
        try { p.Layer?.RemoveFromHierarchy(); } catch { }
        try { p.Grid.style.visibility = StyleKeyword.Null; } catch { }
        p.Ex?.Drop();
        Fm.Release(p.Asks);
        Done(p.Who);
    }

    private static void Done(Man m) { if (m != null && _head?.Who != m && _page?.Who != m) m.Close(); }

    private static void Look(Page p, float now)
    {
        // gone from its grid: another page is in it now. Off the screen with it: FM may bring both back as they are
        if (p.Tile.panel == null)
        {
            if (p.GoneAt < 0) p.GoneAt = now;
            if (p.Grid.panel != null || now - p.GoneAt > 20f) DropPage();
            return;
        }
        p.GoneAt = -1f;
        if (p.Left || !p.Grid.areAncestorsAndSelfDisplayed) return;
        var was = p.Who;
        Person(p, now);
        if (p.Who == null) { if (now - p.At > 2f) Leave(p, "FM's page names no person"); return; }
        if (was != p.Who) Done(was);
        if (p.Own) { p.Who.F.Own = true; p.Who.IsManager = true; }
        // FM's tiles out of sight while it is asked whether this is a manager
        if (!p.Held && p.Layer == null) { p.Held = true; Fade.Hold(p.Grid, () => _page != p || p.Left || p.Layer != null, AskWho, 0.1f); }
        if (p.Who.IsManager == false) Leave(p, null);
    }

    private static void Leave(Page p, string why)
    {
        if (why != null) Note(why + ": left as it is");
        p.Left = true;
        CloseRoles(p);
        try { p.Layer?.RemoveFromHierarchy(); } catch { }
        p.Layer = null;
        try { p.Grid.style.visibility = StyleKeyword.Null; } catch { }
        var m = p.Who; p.Who = null;
        Done(m);
    }

    private static void Show(Page p, float now)
    {
        if (_page != p || p.Left || p.Tile.panel == null || p.Who?.IsManager != true) return;
        var r = p.Grid.layout;
        if (float.IsNaN(r.width) || r.width < 100) return;
        if (r.width < Wide * Least) { Leave(p, $"the page is {r.width:0} units wide, under {Wide * Least:0}"); return; }
        if (p.Layer == null || Math.Abs(p.W - r.width) > 1 || Math.Abs(p.H - r.height) > 1) Mount(p, r);
        else if (now >= p.PlaceAt) { p.PlaceAt = now + (now - p.At < 2f ? 0.15f : 1f); Stand(p, Area(p)); }
        var m = p.Who.Shown;
        if (m == null) return;
        ForRole(p, m, now);
        var looks = (Outlier.Scale.Version, Ratings.Version);
        if (p.Drawn == m && p.DrawnVersion == m.Version && p.Looks == looks) return;
        // later answers come a few at a time: gathered, and one column a frame
        if (p.Drawn == m && now - p.DrawnAt < 0.12f) return;
        bool first = p.Drawn == null;
        if (p.Eleven && m.F.Eleven == null) m.Team(now);
        var cols = Columns(m.F, p.Eleven, () => { if (_page != p) return; p.Eleven = _eleven = !p.Eleven; Note(p.Eleven ? "best eleven opened" : "tactics opened"); p.DrawnVersion = -1; p.DrawnAt = 0; }, () => OpenRoles(p));
        for (int i = 0; i < 4; i++)
        {
            string sign = Sign(cols[i]) + Outlier.Scale.Version;
            if (cols[i].Any(b => b.Kind == K.Eleven)) sign += $"|{p.Area.width:0}x{p.Area.height:0}|{Ratings.Version}";   // the only part laid out by the panel's size, and with ratings in it
            if (sign == p.Signs[i]) continue;
            if (_drew && (!first || Late)) { p.DrawnVersion = -1; return; }   // the next one in the next frame
            BlackBox.Made("managerpage");
            ManagerDraw.Fill(p.Panels[i], cols[i], m.F.Own, p.Ex, Places(p.Own, p.Area.width / Small(p.Area.width))[i].W, p.Area.height / Small(p.Area.width));
            p.Signs[i] = sign;
            _drew = true;
        }
        p.Drawn = m; p.DrawnVersion = m.Version; p.Looks = looks; p.DrawnAt = now;
        if (first && _told < 14) { _told++; Note($"page shown {(now - p.At) * 1000:0} ms after FM's{(m != p.Who ? ", read before" : "")}; FM's grid {p.W:0} x {p.H:0} at {p.Grid.worldBound.x:0}, {p.Grid.worldBound.y:0}; ours {p.Area.width:0} x {p.Area.height:0} at {p.Area.x:0}, {p.Area.y:0}"); }
    }

    // ---- the role their attributes are looked at for -----------------------------------------------------------------------------

    private const float RoleWait = 1f;
    private static int _picks;
    private static readonly List<Extras> Over = new();

    private static void ForRole(Page p, Man m, float now)
    {
        var f = m.F;
        // without a job of FM's (out of work) FM marks nothing by itself: the first of its list is looked at, as if it were picked
        if (p.Role == "" && JobOf(f) == null && Looked(f) is { } first && JobFor(first.Name) != null) { p.Role = p.RoleDrawn = first.Name; p.RoleAt = now; p.DrawnVersion = -1; }
        bool known = p.Role == "" || RoleNeeds.ContainsKey(p.Role);
        if (!known) p.Who.Learn(p.Role, true);      // also by a new reading, after a Continue
        if (p.Role != p.RoleDrawn && (known || now - p.RoleAt > RoleWait) || p.Role == p.RoleDrawn && known != p.RoleLit) { p.RoleDrawn = p.Role; p.RoleLit = known; p.DrawnVersion = -1; p.DrawnAt = 0; }
        f.Role = p.RoleDrawn;
        f.Needs = p.RoleDrawn == "" ? null : RoleNeeds.TryGetValue(p.RoleDrawn, out var needs) ? needs : NotKnown;
    }

    private static void OpenRoles(Page p)
    {
        if (_page != p || p.Layer == null) return;
        if (p.List != null) { CloseRoles(p); return; }
        var f = p.Drawn?.F;
        if (f == null) return;
        foreach (var r in RolesOf(f)) p.Who?.Learn(r.Name, false);
        p.ListEx = new Extras(p.Grid);
        float w = Places(p.Own, p.Area.width / Small(p.Area.width))[0].W;
        p.List = ManagerDraw.Choose(p.Layer, Math.Max(ManagerDraw.PadX, w - ManagerDraw.PadX - ManagerDraw.ListW), ManagerDraw.PadY + ManagerDraw.HeadH + 2, f, p.ListEx, name => Pick(p, name), () => CloseRoles(p));
    }

    private static void CloseRoles(Page p)
    {
        try { p.List?.RemoveFromHierarchy(); } catch { }
        p.List = null;
        if (p.ListEx != null) Over.Add(p.ListEx);      // let go in the next frame: the click that closes the list is one of theirs
        p.ListEx = null;
    }

    private static void Pick(Page p, string name)
    {
        CloseRoles(p);
        if (_page != p || p.Drawn == null) return;
        string role = JobOf(p.Drawn.F)?.Name == name ? "" : name;
        if (role == p.Role) return;
        p.Role = role; p.RoleAt = Time.realtimeSinceStartup;
        if (_picks++ < 12) Out.Line($"managerpage: role {name} picked{(role == "" ? ", their job" : RoleNeeds.ContainsKey(role) ? "" : ", FM is asked what it needs")}");
        if (role != "") p.Who?.Learn(role, true);
    }

    private static void Mount(Page p, Rect r)
    {
        BlackBox.Made("managerpage");
        CloseRoles(p);
        try { p.Layer?.RemoveFromHierarchy(); } catch { }
        p.Ex?.Drop();
        p.W = r.width; p.H = r.height;
        p.Ex = new Extras(p.Grid);
        p.Grid.style.visibility = Visibility.Hidden;
        var l = p.Layer = new VisualElement { name = "olr-manager" };
        l.style.position = Position.Absolute;
        l.pickingMode = PickingMode.Ignore;
        p.Grid.hierarchy.parent.hierarchy.Add(l);
        for (int i = 0; i < 4; i++) { p.Panels[i] = ManagerDraw.Panel(l, 0, 0, 0); p.Signs[i] = null; }
        p.Area = default;
        Stand(p, Area(p));
        p.Drawn = null; p.DrawnVersion = -1;
        Fade.Hold(l, () => p.Drawn != null, HoldCap + 0.2f, 0.12f);
    }

    // The room the panels take on the screen: under the header from one side of the page to the other, the same for you as for others
    // (FM's own grids are not: yours starts lower, right at the page list, and ends at the screen's edge). Only as far as the
    // elements between FM's grid and the page reach, as those can cut off what is in them.
    private static Rect Area(Page p)
    {
        var g = p.Grid.worldBound;
        var e = _head?.El;
        if (e?.panel == null || !e.areAncestorsAndSelfDisplayed) return g;
        var t = e.worldBound;
        if (float.IsNaN(t.width) || t.width < Wide * Least) return g;
        var shared = new HashSet<IntPtr>();
        for (var a = e; a != null; a = a.hierarchy.parent) shared.Add(a.Pointer);
        float x0 = t.x + ManagerDraw.Edges, x1 = t.xMax - ManagerDraw.Edges, y0 = t.yMax + 10, y1 = Math.Max(g.yMax, p.Grid.panel.visualTree.worldBound.yMax - 17);
        for (var a = p.Grid.hierarchy.parent; a != null && !shared.Contains(a.Pointer); a = a.hierarchy.parent)
        {
            var b = a.worldBound;
            if (float.IsNaN(b.width) || b.width < 1) return g;
            x0 = Math.Max(x0, b.x); x1 = Math.Min(x1, b.xMax); y0 = Math.Max(y0, b.y); y1 = Math.Min(y1, b.yMax);
        }
        return x1 - x0 < Wide * Least - 2 * ManagerDraw.Edges || y1 - y0 < g.height - 20 ? g : Rect.MinMaxRect(x0, y0, x1, y1);
    }

    private static void Stand(Page p, Rect to)
    {
        if (float.IsNaN(to.x) || Math.Abs(to.x - p.Area.x) + Math.Abs(to.y - p.Area.y) + Math.Abs(to.width - p.Area.width) + Math.Abs(to.height - p.Area.height) < 1f) return;
        p.Area = to; p.DrawnVersion = -1;
        var g = p.Grid.worldBound; var r = p.Grid.layout; var s = p.Layer.style;
        s.left = r.x + to.x - g.x; s.top = r.y + to.y - g.y; float k = Small(to.width); Sized(p.Layer, k); s.width = to.width / k; s.height = to.height / k;
        var x = Places(p.Own, to.width / k);
        for (int i = 0; i < 4; i++) { var c = p.Panels[i].style; c.left = x[i].X; c.width = x[i].W; c.height = to.height / k; }
    }

    // Where the columns stand, on FM's own grid: 27 cells, 15.75 between
    internal static (float X, float W)[] Places(bool own, float width)
    {
        var cells = Cells(own);
        var all = new (float, float)[4];
        float pitch = (width + 15.75f) / 27f, x = 0;
        for (int i = 0; i < 4; i++) { all[i] = (x, cells[i] * pitch - 15.75f); x += cells[i] * pitch; }
        return all;
    }

    // ---- the header -------------------------------------------------------------------------------------------------------------

    private sealed class Head : Part
    {
        public VisualElement El, Body, Actions, Layer;
        public readonly List<VisualElement> Hidden = new();
        public bool Left, Career;
        public float W, X;
        public Man Drawn; public int DrawnVersion = -1; public string Signed; public float DrawnAt;
        public Extras Ex;
        public int Looks;                 // how often the reputation, FM's own words, was looked for
        public float BtnW = 112, BtnH = 32;
        public override VisualElement From => El;
        public override void Someone(float now)
        {
            At = now; Drawn = null; DrawnVersion = -1; Signed = null; Left = Career = false; Looks = 0;
            if (Layer != null) Fade.Hold(Layer, () => Drawn != null, HoldCap + 0.2f, 0.1f);
        }
    }
    private static Head _head;

    private static void DropHead()
    {
        var h = _head;
        _head = null;
        if (h == null) return;
        Restore(h);
        Fm.Release(h.Asks);
        Done(h.Who);
    }

    private static void Restore(Head h)
    {
        try { h.Layer?.RemoveFromHierarchy(); } catch { }
        h.Layer = null;
        foreach (var e in h.Hidden) try { e.style.display = StyleKeyword.Null; } catch { }
        h.Hidden.Clear();
        if (h.Actions != null) try { h.Actions.style.position = StyleKeyword.Null; h.Actions.style.left = StyleKeyword.Null; h.Actions.style.top = StyleKeyword.Null; h.Actions.style.marginRight = StyleKeyword.Null; } catch { }
        if (h.Body != null) try { h.Body.pickingMode = PickingMode.Position; } catch { }
        h.Ex?.Drop();
        h.Drawn = null; h.DrawnVersion = -1; h.Signed = null;
    }

    private static void Look(Head h, float now)
    {
        if (h.El.panel == null) { if (h.GoneAt < 0) h.GoneAt = now; if (now - h.GoneAt > 20f) DropHead(); return; }
        h.GoneAt = -1f;
        if (!h.El.areAncestorsAndSelfDisplayed) return;
        var was = h.Who;
        Person(h, now);
        if (was != h.Who) Done(was);
        if (h.Who?.IsManager == false && !h.Left) { h.Left = true; Restore(h); }
    }

    private static void Show(Head h, float now)
    {
        if (_head != h || h.Left || h.El.panel == null || h.Who?.IsManager != true) return;
        var m = h.Who.Shown;
        if (m == null) return;
        float w = h.El.worldBound.width, x = h.El.worldBound.x;
        if (float.IsNaN(w) || w < 100) return;
        if (w < Wide * Least) { if (h.Layer != null) Restore(h); return; }
        if (h.Layer == null || Math.Abs(h.W - w) > 1 || Math.Abs(h.X - x) > 1) { Restore(h); if (!MountHead(h, w)) { h.Left = true; return; } }
        // FM writes the reputation a moment after it shows the header
        if (h.Drawn == m && h.Looks is > 0 and < 12 && now - h.DrawnAt > 0.25f) h.DrawnVersion = -1;
        if (h.Drawn == m && (h.DrawnVersion == m.Version || now - h.DrawnAt < 0.12f)) return;
        h.DrawnVersion = m.Version; h.DrawnAt = now;
        DrawHead(h, m);
        h.Drawn = m;
    }

    private static bool MountHead(Head h, float w)
    {
        BlackBox.Made("managerpage");
        h.Body = h.El.Q("report-player-full-header-max-body", (string)null);
        var frame = h.Body?.Q("FrameActions", (string)null);
        if (h.Body == null || frame == null) { Note("FM's header is not the one this was made for: left as it is"); return false; }
        h.Actions = frame.hierarchy.parent;
        for (int i = 0; i < h.Body.hierarchy.childCount; i++) { var c = h.Body.hierarchy[i]; if (c.Pointer != h.Actions.Pointer) h.Hidden.Add(c); }
        for (int i = 0; i < h.Actions.hierarchy.childCount; i++) { var c = h.Actions.hierarchy[i]; if (c.Pointer != frame.Pointer) h.Hidden.Add(c); }
        var btn = frame.layout;
        if (btn.width is > 40 and < 260 && btn.height is > 12 and < 60) { h.BtnW = btn.width; h.BtnH = btn.height; }
        foreach (var e in h.Hidden) e.style.display = DisplayStyle.None;
        h.Body.pickingMode = PickingMode.Ignore;
        h.W = w; h.X = h.El.worldBound.x;
        h.Ex = new Extras(h.El);
        var l = h.Layer = new VisualElement { name = "olr-manager-header" };
        l.style.position = Position.Absolute; l.style.left = 0; l.style.right = 0; l.style.top = 0; l.style.bottom = 0;
        l.pickingMode = PickingMode.Ignore;
        h.El.hierarchy.Insert(0, l);
        Fade.In(l, 0.12f);
        return true;
    }

    private static void DrawHead(Head h, Man m)
    {
        BlackBox.Made("managerpage");
        var f = m.F;
        var at = h.El.worldBound;
        // the boxes stand over the panels below (Area), all from where the page itself starts: right of the page list, where it is up
        float k = Small(at.width), wide = at.width / k, high = at.height / k;
        if (k != 1) { var l = h.Layer.style; Sized(h.Layer, k); l.right = StyleKeyword.Auto; l.bottom = StyleKeyword.Auto; l.width = wide; l.height = high; }
        var x = Places(f.Own, wide - 2 * ManagerDraw.Edges / k);       // in line with the panels below, whose edge isn't made smaller
        for (int i = 0; i < 4; i++) x[i] = (x[i].X + ManagerDraw.Edges / k, x[i].W);
        x[0] = (ManagerDraw.Portrait, x[0].X + x[0].W - ManagerDraw.Portrait);
        float top = Mathf.Max(0, (high - ManagerDraw.BoxH) / 2f);
        string rep = "";
        try { rep = Fm.Text(h.El.Q("ManagersRepString", (string)null)?.TryCast<TextElement>()?.text ?? ""); } catch { }
        h.Looks = rep != "" ? 0 : h.Looks + 1;
        double clubs = f.Num("NumberOfClubsManaged");
        var d = new ManagerDraw.HeadFacts
        {
            Name = f.Text("Name"), Role = f.Text("JobString") != "" ? f.Text("JobString") : "Manager", Nation = f.Text("Nation.ThreeLetterName"), Born = Date(f.Born), Reputation = rep == "" && h.Looks >= 12 ? "-" : rep, ActionsW = h.BtnW / k,
            Caps = f.Text("InternationalCapsAndGoalsString"), // the club as their history has it, where it has: FM gave no badge for Arteta's club by his contract (0.10.16)
            Club = f.Career.FirstOrDefault(j => j.Club == f.Team && f.Team != "" && j.Tag is Link { Obj: not null, Raw: not "" })?.Tag ?? (m.Club == null ? null : new Link { Obj = m.Club, Raw = m.ClubRaw, Name = f.Team }),
            League = f.Text("League"), Place = double.IsNaN(m.Place) ? f.AllIn ? "-" : "" : OppLeague.Ordinal((int)m.Place),
            Points = double.IsNaN(m.Points) ? f.AllIn ? "-" : "" : Whole(m.Points), Diff = double.IsNaN(m.Diff) ? f.AllIn ? "-" : "" : ManagerPlan.Diff(m.Diff), Played = double.IsNaN(m.Played) ? f.AllIn ? "-" : "" : Whole(m.Played),
            Career = h.Career, CanSwitch = f.Team != "" && (clubs > 1 || f.Num("NumberOfNationsManaged") > 0 && clubs > 0) && f.Num("TotalGamesPlayed") > 0,
        };
        d.Switch = () => { if (_head != h) return; h.Career = !h.Career; h.DrawnVersion = -1; h.DrawnAt = 0; h.Signed = null; };
        string sign = string.Join("|", new[] { d.Name, d.Role, d.Nation, d.Born, d.Reputation, d.Caps, d.League, d.Place, d.Points, d.Diff, d.Played, d.Career.ToString(), d.CanSwitch.ToString(), f.Team, (d.Club != null).ToString(), (d.Club as Link)?.Raw, f.JobFrom.ToString(), (m.Nation != null).ToString(),
            new string(f.Form.ToArray()), f.Settled.ToString(), f.Today.ToString() }.Concat(Header_.Select(f.Text)).Concat(Terms.Select(t => f.Text(f.Contract + t))));
        if (sign == h.Signed) return;
        h.Signed = sign; _drew = true;
        h.Ex.Drop(); h.Ex = new Extras(h.El) { Nation = m.Nation };
        ManagerDraw.Header(h.Layer, x, top, f, d, h.Ex);
        // FM's own Actions button, in the first box
        var body = h.Body.worldBound;
        var s = h.Actions.style;
        s.position = Position.Absolute; s.marginRight = 0;
        s.left = at.x + d.ActionsX * k - body.x; s.top = at.y + d.ActionsY * k - body.y + (38 * k - h.BtnH) / 2;
    }
    private static readonly string[] Header_ = Core.Where(p => p.StartsWith("Current") || p == "Age").Concat(Later.Where(p => p.StartsWith("Total") && !p.Contains("Fees") || p.StartsWith("ClubTotal") || p.StartsWith("NumberOf"))).ToArray();

    // ---- what only FM can give ----------------------------------------------------------------------------------------------------

    private sealed class Extras : ManagerDraw.IExtras
    {
        private readonly VisualElement _at;
        private readonly List<object> _keep = new();
        private readonly List<IBindingRoot> _bound = new();
        private readonly List<(Bindings.Key, Bindings.ValueChangedCallback)> _asks = new();
        private readonly List<SIImage> _images = new();
        public TypedValue Nation;
        public Extras(VisualElement at) { _at = at; }

        public void Drop()
        {
            foreach (var b in _bound) try { b?.Unbind(true); } catch { }
            foreach (var i in _images) try { i.ClearImage(); } catch { }
            Fm.Release(_asks);
            _bound.Clear(); _images.Clear(); _keep.Clear();
        }

        public uint Attribute(double v) => Outlier.Scale.Attr((float)v);
        public void Later(VisualElement at, Action make) => Rest.Enqueue((at, make));
        public void Click(VisualElement at, Action what, Color? rest = null) { Slots.Click(at, what, _keep); ClubView.Light(_keep, at, Hex(Olr.Accent, rest == null ? .16f : .3f), rest); }
        public void Press(VisualElement at, Action what) { Slots.Click(at, what, _keep); at.RemoveFromClassList("HasSIClickable"); }

        public void Badge(VisualElement at, float size, object tag)
        {
            if (tag is not Link { Obj: not null } t) return;
            if (t.Person) Faces.Add(at, size, () => Faces.Id(t.Raw, t.Name), () => t.Obj);
            else if (t.Name != "") Faces.Crest(at, size, t.Raw, t.Name, () => t.Obj);
        }

        public TextElement Name(VisualElement at, object tag, string text, float size, Color col, bool bold)
        {
            uint ink = ((uint)Math.Round(col.r * 255) << 16) | ((uint)Math.Round(col.g * 255) << 8) | (uint)Math.Round(col.b * 255);
            // FM draws the link's own words: a name written shorter goes into them (0.13 shortened "Christopher Bonsu Baah" and FM
            // drew it whole, cut off)
            return NameLink(at, tag is Link l ? Sheet.Linked(l.Raw, l.Name, text) : null, text, size, col, bold, ink);
        }

        // FM's own cell for it: the words are FM's, in the game's language
        private static VisualTreeAsset _known;
        private static bool _noKnown;
        private static readonly List<object> KeepKnown = new();
        private static int _seq;
        public void Known(VisualElement at, object tag)
        {
            if (_noKnown || tag is not Il2CppSystem.Object item) return;
            try
            {
                if (_known == null) _known = PlayerIcon.LoadTemplate("5fa9ee6a33a560748a1685269003e9d0", KeepKnown);
                if (_known == null) { _noKnown = true; Note("no words for what a manager is known for: FM's cell did not load"); return; }
                var tree = _known.Instantiate();
                var wrapped = BindingUtils.GetOrWrapInBindingRoot(tree);
                var bind = wrapped.Item2;
                var el = wrapped.Item1 ?? tree;
                el.style.flexGrow = 1; el.style.flexShrink = 1; el.style.flexBasis = 0; el.style.minWidth = 0;
                at.Add(el);
                var view = BindingUtils.GetViewKey(_at);
                Bindings.Key key;
                if (view.IsValid()) key = Fm.Child(view, "olrknown");
                else { var span = Fm.Span("olrknown" + (++_seq)); key = Fm.B.Create(ref span); }
                var name = Fm.Span("binding");
                Fm.B.Set(ref key, ref name, Fm.AsTyped(item));
                bind?.Bind(ref key);
                _bound.Add(bind);
                var text = el.Q("text", (string)null);
                if (text != null) { text.style.fontSize = 13; text.style.color = Hex(Olr.Second); }
            }
            catch (Exception e) { _noKnown = true; Note("known for: " + Hover.FirstLine(e.Message)); }
        }

        // The nation's flag by the steps FM's own takes: its ObjectLookupData names the picture, FM's image loads it
        private static bool _noFlag;
        public void Flag(VisualElement at)
        {
            if (_noFlag || Nation == null) return;
            var i = new SIImage();
            i.pickingMode = PickingMode.Ignore;
            i.style.width = 18; i.style.height = 13; i.style.marginRight = 8; i.style.flexShrink = 0;
            i.scaleMode = ScaleMode.ScaleToFit;
            at.Add(i);
            _images.Add(i);
            bool set = false;
            _asks.Add(Fm.Request(Nation, "ObjectLookupData", v =>
            {
                if (set || v == null) return;
                try
                {
                    var of = BindableWidgetUtils.GetDynamicReference(v);
                    if (of == null) return;
                    string id = FM.UI.DatabaseObjectImageHelpers.ConvertDynamicReferenceToAddressableID(of, FM.Graphics.GraphicsUtils.ResourceType.Nation, "", false, out _);
                    if (string.IsNullOrEmpty(id)) { i.style.display = DisplayStyle.None; return; }
                    set = true;
                    i.SetImage(id, null);
                }
                catch (Exception e) { _noFlag = true; Note("flag: " + Hover.FirstLine(e.Message)); }
            }));
        }
    }
}
