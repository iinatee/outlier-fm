using System;
using System.Collections.Generic;
using System.Linq;
using SI.Bindable;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// Messages: FM's "NXGN 2037: The 50 best wonderkids in football" as Outlier's page (NxgnPlan), with "Scout all" and "Create shortlist" (owner 29 Dec 2026).
//  * Which message is open is told by its title (NxgnRule.Is), looked at in every frame while Messages is open: FM fills the same elements for the next message.
//  * The players are the ones FM's own card for it shows (TopPlayers.Players), each with FM's number. FM's part of the message, title and foot excepted, gives way once all of
//    it is there. No list within Wait, too narrow, a fault: FM's message as it was.
//  * "Scout all" is FM's own button for its action "Scout Players", unseen over ours (FmButton), given a list of players as FM's recruitment pages give it one. So FM asks
//    its own question and keeps its own limits. "Create shortlist": NxgnShortlist, NxgnMaking.
//  * Ours are in neither. Who is scouted and shortlisted is asked again every few seconds while the message is open, so what the buttons did is seen here.
// [Views] Wonderkids. Log: "nxgn:".
internal static class NxgnPage
{
    private const string Part = "nxgn", Path = "TopPlayers.Players";
    private const uint Messages = 3199626752;           // PortalMessagesTool
    private const float Wait = 1.6f, Late = 5f, GiveUp = 5f, Again = 3f, Told = 6f;
    private const int Most = 100;

    private static bool _broken;
    private static int _faults, _notes, _change, _built;
    internal static void Note(string s) { if (_notes++ < 300) Out.Line("nxgn: " + s); }
    private static bool Wanted => !_broken && !MatchMode.Live && Settings.On("Wonderkids") && !Settings.PartOff(Part);

    // FM's: the message, its title, what lies between title and foot
    private static PortalPage.View _page;
    private static VisualElement _scroll;
    private static TextElement _title;
    private static string _raw = "", _left = "";         // the title as it stands; the one that was left to FM
    private static float _find, _lost;

    private static VisualElement _host; private static ClubView _view; private static bool _shown, _hid;
    private static float _w, _h, _at, _look;

    // the reading
    private static NxgnFacts _f; private static ClubAsk _a, _now; private static ClubAsk.Place _place;
    private static readonly List<(Bindings.Key, Bindings.ValueChangedCallback)> _list = new();
    private static List<TypedValue> _rows; private static bool _asked;
    private static float _nowAt, _stateAt, _tryAt, _rowsAt, _oddAt; private static int _odd; private static string _set = "", _scope = "";
    private static NxgnShortlist _making; private static NxgnList _was;

    internal static void NewSave() { try { Leave(); } catch { } _page = null; _scroll = null; _title = null; _raw = _left = ""; }

    internal static void Tick(float now)
    {
        if (_broken) return;
        try
        {
            if (!Wanted || League.BeforeCareer || Rail.OpenPage() != Messages) { if (_f != null) Leave(); _raw = _left = ""; return; }
            if (!Find(now)) return;
            string title = PortalPage.TitleOf(_title);
            if (title != _raw) { _raw = title; Leave(); _oddAt = now + 0.5f; if (title != _left) _left = ""; if (_left == "" && NxgnRule.Is(title)) Begin(title, now); }
            if (_f == null) { if (_left == "" && _oddAt > 0 && now >= _oddAt) Odd(); return; }
            Read(now);
            if (_f != null) Show(now);
        }
        catch (Exception e)
        {
            _broken = ++_faults >= ClubStage.MaxFaults;
            Out.Line($"nxgn: {(_broken ? "off for this session" : "this message left to FM")}: {Hover.FirstLine(e.Message)} {ClubPage.Where(e)}");
            try { ToFm(""); } catch { }
        }
    }

    // FM's card with such a list is there, and its title isn't one we know: said once, so that the log tells why nothing came
    private static void Odd()
    {
        _oddAt = 0; if (_odd >= 4 || _scroll.Q("PlayersGrid", (string)null) is not { } grid) return; var from = Fm.Scope(grid, out string has, "TopPlayers"); if (has == "none") return;
        _odd++; string s = _title.text ?? ""; Note($"a list of the best players is open under another title: {NxgnRule.Form(s)} ({s.Length} letters{(s.Contains("NXGN", StringComparison.OrdinalIgnoreCase) ? ", NXGN in it" : "")})");
    }

    // FM's page is out of sight for ours: MessageFrame, which puts back what it changed on the same one, leaves that alone
    internal static bool Hides(VisualElement scroll) => _f != null && _hid && _scroll != null && scroll != null && _scroll.Pointer == scroll.Pointer;

    // The message on the screen (PortalPage). By the page FM's scroll view stands in, not by the view itself: another page of ours (MessageFrame) can stand in its place, and it would be searched for
    // anew in every frame
    private static bool Find(float now)
    {
        if (PortalPage.Still(_page) && (_hid && _shown ? _host?.panel != null && ClubStage.Showing(_host) : ClubStage.Showing(_scroll.hierarchy.parent))) { _lost = now; return true; }
        if (_f != null) { Leave(); _raw = ""; }
        _page = null; _scroll = null; _title = null;
        if (now < _find) return false;
        _find = now - _lost < 1f ? now : now + 0.2f;      // in every frame just after one went
        if (Rail.Holder?.panel?.visualTree is not { } root || PortalPage.Find(root) is not { } page) return false;
        _page = page; _scroll = page.Scroll; _title = page.Title; _raw = null; _lost = now; return true;
    }

    private static void Begin(string title, float now)
    {
        _f = new NxgnFacts { List = NxgnRule.Name(title) }; _at = now; _asked = false; _rows = null; _rowsAt = 0; _scope = "not asked"; _tryAt = 0; _set = ""; _built = -1; _change = 0; _shown = false; _nowAt = 0; _stateAt = 0;
        _hid = true; _scroll.style.opacity = 0f;          // until ours is there, or it is left to FM
        Note($"'{title}' is open");
    }

    private static void Leave()
    {
        _making?.End(); _making = null; _a?.End(); _now?.End(); _a = _now = null; if (_list.Count > 0) Fm.Release(_list); _rows = null; _f = null; _place = null;
        try { _view?.Dispose(); } catch { } _view = null;
        try { _host?.RemoveFromHierarchy(); } catch { } _host = null;
        if (_hid && _scroll != null) try { _scroll.style.opacity = StyleKeyword.Null; _scroll.style.display = StyleKeyword.Null; } catch { }
        _hid = _shown = false;
    }
    private static void ToFm(string why) { _left = _raw; Leave(); if (why != "") Note("left to FM: " + why); }

    // ---- the reading -----------------------------------------------------------------------------------------------------------------------------

    private static void Read(float now)
    {
        if (_rows == null)
        {
            if (now - _at > Late) { ToFm($"no list of players in its card after {Late:0.0} s ({_scope})"); return; }
            // FM's card is late: it is seen as it comes, and ours takes its place once the list is there
            if (_hid && now - _at > Wait) { _hid = false; _scroll.style.opacity = StyleKeyword.Null; Note($"no list of players in its card after {Wait:0.0} s ({_scope}): FM's is seen until then"); }
            if (now < _tryAt) return; _tryAt = now + 0.05f;
            if (_scroll.Q("PlayersGrid", (string)null) is not { } grid) { _scope = "no grid in it"; return; }
            if (!_asked && Fm.Scope(grid, out string has, "TopPlayers") is var from && from.IsValid() && has != "none")
            {
                _asked = true; _scope = "FM's list asked for"; _list.Add(Fm.Within(from, Path, v => { if (_rows == null) Rows(Fm.AsList(v), "FM's list"); }));
            }
            // what FM's grid has been given to show, where the list can't be asked for or stays without an answer
            else if (now - _at > 0.6f) { if (!_asked) _scope = "FM has no TopPlayers at its grid"; Rows(grid.TryCast<GridSelector>()?.m_items?.TryCast<Il2CppSystem.Collections.IList>(), "FM's cards"); }
            if (_rows == null) return;
        }
        if (_a == null)
        {
            if (!ClubOurs.Now(now) && !ClubOurs.Who(now)) return;
            _place = ClubAsk.PlaceOf(ClubOurs.Club, ClubOurs.Team, null, null, null, ("isplayerrecruitment", TypedValue.Create(true)));
            _a = new ClubAsk(Part) { At = _place, Stays = true }; int i = 0;
            foreach (var r in _rows) Man(r, ++i);
            _nowAt = now;
        }
        _a.Pump(Idle.ForPage(_shown ? 2 : 3));      // (to 0.60.2 6 ms: with the rest of a frame that was 11 ms of ours in the one in which FM fills its own card)
        if (_now == null ? now >= _nowAt && _a.Empty && _f.Men.Exists(m => m.Ref != null) : _now.Empty && now >= _nowAt) Status(now);
        _now?.Pump(Idle.ForPage(2));
        if (!_f.Known && _now is { Empty: true } && (_f.Men.All(m => m.Ref != null && m.Ours != null && m.Scouted != null) || now - _rowsAt > GiveUp))
        {
            _f.Known = true; _change++; var (ours, scouted, listed) = NxgnRule.Counts(_f);
            Note($"{_f.Men.Count} players: {ours} ours, {scouted} being scouted, {listed} on a shortlist, {_f.Men.Count(m => m.Ref != null && m.Ours == null)} not said whose; {now - _at:0.0} s after it was opened");
            _making = new NxgnShortlist(_f, _place); _was = _f.State; _making.Look(now);      // it may have been made before
        }
        if (_f.Known) Records();
        if (_making != null)
        {
            _making.Tick(now);
            if (_f.State != _was) { _was = _f.State; _change++; _stateAt = now; _nowAt = Math.Min(_nowAt, now + 0.3f); }
            if (_f.State == NxgnList.Failed && now - _stateAt > Told) { _f.State = _was = NxgnList.No; _change++; }
        }
    }

    private static void Rows(Il2CppSystem.Collections.IList l, string how)
    {
        int n = Math.Min(Fm.N(l), Most); if (n == 0) return;
        var o = new List<TypedValue>(); for (int i = 0; i < n; i++) if (Fm.AsTyped(l[i]) is { } t && t.Get() != null) o.Add(Fm.Rewrap(t) ?? t);
        if (o.Count == 0) return;
        _rows = o; _rowsAt = Time.realtimeSinceStartup; Note($"{o.Count} players from {how}, {(Time.realtimeSinceStartup - _at) * 1000:0} ms after it was opened");
    }

    private static void Man(TypedValue row, int place)
    {
        var m = new NxgnMan { Rank = place }; var f = _f; var a = _a; f.Men.Add(m);
        a.Num(row, "Ranking", n => { if (n is > 0 and < 1000 && (int)n != m.Rank) { m.Rank = (int)n; _change++; } });
        a.Ask(row, "Player", v =>
        {
            if (v.Get() is not { } who || m.Ref != null) return;
            var p = Fm.Rewrap(v) ?? v; m.Ref = p; m.P.Ref = who; Changed();
            a.Named(p, "", m.P); a.Text(p, "Name", s => { Changed(); if (s != "") Out.AddPrivate(new[] { s }); }, false);
            a.Num(p, "Age", n => { m.Age = n; Changed(); });
            a.Num(p, "BestSinglePositionMask", n => { int b = RecruitRule.Base((int)n); if (b != 0) m.Mask = b & -b; Changed(); });
            a.Text(p, "BestPositionShortString", s => { if (s != "") { m.Pos = s; if (m.Mask == 0) m.Mask = Posn.First(s); } Changed(); });
            a.Named(p, "Club", m.Club, 1, false, also: _ => Changed()); a.Ask(p, "Club.Name", _ => Changed(), false);
            a.Named(p, "Nation", m.Nation, 3, false); a.Ask(p, "Nation.Name", _ => Changed(), false);
            a.Text(p, "TransferValueRange.TransferValueRangeString", s => { if (!s.Contains('{')) m.Value = s == "Not for Sale" ? "Not for sale" : s.Replace(" - ", " \u2013 "); Changed(); }, false);
            if (ClubOurs.Club == null) m.Ours = false;
            else
            {
                a.Ask(p, "ContractClub", c => { m.OurDeal = c.Get() != null && Ours(c); m.Ours = NxgnRule.Mine(m); Changed(); });
                a.Ask(p, "Club", c => { m.OurClub = c.Get() != null && Ours(c); m.Ours = NxgnRule.Mine(m); Changed(); });
            }
            a.Ask(p, "IsAwayFromContractClub", c => { m.Away = ClubAsk.Yes(c); Changed(); }, false);
        });
        void Changed() => _change++;
    }
    private static bool Ours(TypedValue club) => ClubOurs.Is(club) || ClubAsk.Record(club) is { Kind: >= 0 } x && ClubAsk.Record(ClubOurs.Club) == x;

    // Asked anew each time: an ask that is open isn't told of what a button did
    private static void Status(float now)
    {
        _now?.End(); var a = _now = new ClubAsk(Part) { At = _place, Stays = true }; _nowAt = now + Again;
        foreach (var m in _f.Men)
        {
            if (m.Ref is not TypedValue p || m.Ours == true) { if (m.Ours == true) m.Scouted ??= false; continue; }
            var o = m;
            a.Ask(p, "IsBeingScouted", v => { bool on = ClubAsk.Yes(v); if (o.Scouted != on) { o.Scouted = on; _change++; } }, false);
            a.Ask(p, "IsShortlisted", v => { bool on = ClubAsk.Yes(v); if (o.Listed != on) { o.Listed = on; _change++; } }, false);
        }
    }

    // FM's own form for several at once: a list of values, each a player (StreamedTable.GetSelectedItemsContextValues)
    internal static TypedValue ListOf(IEnumerable<NxgnMan> men)
    {
        var l = new Il2CppSystem.Collections.Generic.List<TypedValue>();
        foreach (var m in men) if (m.Ref is TypedValue p) l.Add(p);
        return l.Count == 0 ? null : Fm.AsTyped(l);
    }

    private static void Records()
    {
        var to = NxgnRule.ToScout(_f); string set = string.Join(",", to.Select(m => m.Rank));
        if (set == _set) return;
        _set = set; _f.Records = ListOf(to); _f.Count = to.Count; _f.Human = ClubOurs.Human; _f.Set = set; _change++;
    }

    // ---- the page --------------------------------------------------------------------------------------------------------------------------------

    private static void Show(float now)
    {
        if (!_shown)
        {
            // everyone's name and place, position, age and club; then with what there is
            if (_a == null && _rows != null && now - _rowsAt > Late) { ToFm("your club isn't known yet"); return; }
            if (_a == null || !(NxgnRule.Whole(_f) && _a.AllIn) && now - _rowsAt < Wait) return;
            if (!NxgnRule.Enough(_f)) { if (now - _rowsAt > Wait + 0.6f) ToFm($"{_f.Men.Count(m => m.P.Is)} of {_f.Men.Count} players have a name"); return; }
        }
        if (_host == null)
        {
            if (!ClubStage.Size(_scroll, out _w, out _h)) { if (now - _rowsAt > Wait + 0.6f) ToFm("FM's message has no room yet"); return; }
            if (_w < NxgnPlan.MinW || _h < NxgnPlan.MinH) { ToFm($"the message is {_w:0} x {_h:0}, ours needs {NxgnPlan.MinW:0} x {NxgnPlan.MinH:0}"); return; }
            BlackBox.Made("nxgn");
            _host = new VisualElement { name = "olr-nxgn" }; var s = _host.style;
            s.flexGrow = 1; s.flexShrink = 1; s.flexBasis = 0; s.minHeight = 0; s.alignSelf = Align.Stretch; s.backgroundColor = KeyFindings.Hex(Olr.Deep);
            ClubStage.Dress(_host); ThemeUi.Page(_host);
            _view = new ClubView("olr-nxgn-view", Part, Clicked); _host.Add(_view.Root);
            var home = _scroll.hierarchy.parent; home.hierarchy.Insert(home.hierarchy.IndexOf(_scroll) + 1, _host);
            _host.style.display = DisplayStyle.None;
        }
        else if (_shown && now >= _look)
        {
            _look = now + 0.2f;
            if (ClubStage.Size(_host, out float w, out float h) && (Math.Abs(w - _w) > 2 || Math.Abs(h - _h) > 2))
            {
                if (w < NxgnPlan.MinW || h < NxgnPlan.MinH) { ToFm($"the message became {w:0} x {h:0}"); return; }
                _w = w; _h = h; _built = -1;
            }
        }
        if (_built != _change && !_view.Busy) { NxgnRule.Order(_f); _built = _change; _view.Show(NxgnPlan.Build(_f, _w, _h)); }
        if (!_view.Pump(_shown ? 2.5 : 10) || _shown) return;
        _shown = _hid = true; _look = now + 0.3f; _scroll.style.display = DisplayStyle.None; _host.style.display = DisplayStyle.Flex;
        Note($"shown {(now - _at) * 1000:0} ms after it was opened ({_view.Made} elements, {_w:0} x {_h:0})");
    }

    private static void Clicked(string act)
    {
        if (act != NxgnPlan.List || _f is not { Known: true, State: NxgnList.No } || _making == null) return;
        _making.Begin(Time.realtimeSinceStartup); _change++;
    }
}
