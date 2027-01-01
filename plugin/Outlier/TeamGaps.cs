using System;
using System.Collections.Generic;
using System.Linq;
using FM.UI;
using SI.Bindable;
using SI.Core;
using SI.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// What stands behind "Team Selection" (TeamGapsPlan.cs): who is picked, who can't play, who could come in, and the changes themselves.
//
//  * The Tactics page is open behind FM's box, and a change is made there as by hand: the row of the one who comes in is taken up and dropped on
//    the other's (as the match page does, MatchShape.Swapping; that ran in FM on 25 Dec 2026), or, where that leads nowhere or the place is
//    empty, his place is chosen in the list his row has in the column "Pkd". Nothing is written into FM's tactic from here.
//  * After each change FM is asked who stands where. Only what it says then counts as done.
//  * 0.37 (owner 26 Dec 2026, on 0.36: "Comes up but takes AGES. Needs to be near instant. No change pop up appears?"; 3.0 and 2.2 s in his log): all
//    this is read as FM's team selection before a match opens (Ahead), and only who stands where again once its box does. An empty place on the bench is a player
//    to FM who never answers, and every wait ran to its end over him: what is needed is what is waited for now. And FM's table was looked for by a column
//    it has only with one phase on the pitch ("picked-position"; "Combined" calls it "overview-position"), so nothing could be pressed: it is known by its class.
//  * A substitute who moves into the eleven leaves a place on the bench, and it is filled too.
//  * No table behind the box: the players are listed and nothing can be pressed but FM's button. No answers, or FM's sentence is about something
//    else: Lost says why, and MatchDay gives FM's box back.
// Log: "teamgaps:". [Views] MatchDayPages.
internal sealed class TeamGaps
{
    private const string Part = "teamgaps", TableClass = "tactics-visualiser-table", Marker = "tactics-draggable", Screen = "FullScreenTeamSelection";
    private static readonly string[] Picked = { "overview-position", "picked-position", "ip-position", "oop-position" };      // FM's list of places, by the view its table is in
    private const float Patience = 2.5f, Took = 1.6f, Step = 0.05f;
    private static int _notes;
    private static void Note(string s) { if (_notes++ < 60) Out.Line($"{Part}: {s}"); }

    internal GapFacts F = new(); internal int Version; internal string Lost; internal bool Ready;

    private VisualElement _panel; private float _from, _tableAt; private bool _met, _prepared; private int _early;
    private readonly ClubAsk _a = new(Part); private ClubAsk _stars, _places;
    private ClubAsk.Place _at; private TypedValue _tactic;
    private sealed class Spot { public TypedValue Row; public int Slot = -1; public TypedValue Who; public bool Bench; public int Order; public readonly TypedValue[] At = new TypedValue[2], Role = new TypedValue[2]; public int Mask; }
    private List<Spot> _spots = new(), _next; private float _askedAt;
    private readonly List<GapMan> _men = new(); private bool _squadIn, _found; private int _heard = -1;
    private readonly List<int> _choices = new();                              // FM's list of places to choose from, by its numbers
    private Dictionary<int, GapMan> _who = new(); private readonly Dictionary<int, int> _masks = new();
    private StreamedTable _table; private static bool _mute;                   // _mute: FM gives no number for the places on the bench

    // ---- read ahead ---------------------------------------------------------------------------------------------------------------------------------------------

    private static TeamGaps _ahead;
    // FM opened something: its team selection before a match is where the box comes from
    internal static void Opened(string name, float now) { if (name != Screen) return; Forget(); if (ClubOurs.Team != null && ClubOurs.Club != null) _opened = now; }
    internal static void Forget() { _ahead?.Shut(); _ahead = null; _opened = -1f; }
    private static float _opened = -1f;                                       // FM opened it then, and nothing was read for it yet
    internal static void Reading(float now)
    {
        if (_opened >= 0f && TeamGapsPlan.Starts(Fade.HoldsPage || PagePicture.Moving, now - _opened)) { _opened = -1f; if (ClubOurs.Team != null && ClubOurs.Club != null) _ahead = new TeamGaps(now); }
        if (_ahead is not { } g) return;
        try { g._a.Pump(Idle.ForPage(1.0)); g._stars?.Pump(Idle.ForPage(1.0)); g.Prepare(now); }
        catch (Exception e) { Note("ahead: " + Hover.FirstLine(e.Message)); Forget(); }
    }
    // FM's box is up, and does not yet show what it asks: who stands where may have changed since
    internal static void Again(float now) { if (_ahead is { _prepared: true } g) g.Places(now); }
    // somebody is known to be out: the box is this one
    internal static bool Expected => _ahead is { _prepared: true, _early: > 0 };

    internal static TeamGaps Of(VisualElement panel, string said, string ok, float now)
    {
        var g = _ahead ?? new TeamGaps(now); _ahead = null; _opened = -1f; g.Meet(panel, said, ok, now); return g;
    }
    private void Meet(VisualElement panel, string said, string ok, float now)
    {
        _panel = panel; _from = now; _met = true; Ready = false; Lost = null; _found = false; _table = null; _tableAt = 0; _todo.Clear(); _m = null;
        F = new GapFacts { Said = said, Ok = ok == "" ? "Ok" : ok }; if (_tactic != null && now - _askedAt > 0.4f) Places(now);
    }

    private TeamGaps(float now)
    {
        _from = now;
        var t = ClubOurs.Team;
        // which tactic and which of its shapes is meant FM looks for by name (MatchDay.Boxes)
        _at = _a.At = ClubAsk.PlaceOf(ClubOurs.Club, t, null, true, null, ("teamrequestingreport", t), ("boolean", TypedValue.Create(true)), ("inpossession", TypedValue.Create(true)));
        _a.Ask(t, "Tactic", v =>
        {
            if (_tactic != null || v.Get() == null) return; _tactic = Fm.Rewrap(v);
            _at = _a.At = ClubAsk.PlaceOf(ClubOurs.Club, t, null, true, null, ("teamrequestingreport", t), ("boolean", TypedValue.Create(true)), ("inpossession", TypedValue.Create(true)), ("tactic", _tactic));
            Places(now);
            _a.List(_tactic, "TeamSelectionIndexDropdown", rows => { _choices.Clear(); for (int i = 0; i < rows.Count; i++) { int k = i; _choices.Add(-1); _a.Num(rows[k], "Index", n => { if (k < _choices.Count) _choices[k] = (int)n; }, false); } }, false, null, 60);
        });
        _a.List(t, "Players", rows => { if (_squadIn || rows.Count == 0) return; _squadIn = true; foreach (var r in rows) Man(r); }, true, null, 90);
    }

    // The box is gone: what was read is good until FM leaves the page
    internal void End() { Drop(); if (Lost != null || !Ready || _ahead != null) { Shut(); return; } _met = false; _panel = null; _table = null; _ahead = this; }
    private void Shut() { Drop(); _a.End(); _stars?.End(); _places?.End(); }

    private GapMan Man(TypedValue v, bool stray = false)
    {
        var own = Fm.Rewrap(v) ?? v; var m = new GapMan { Who = own, Stray = stray }; _men.Add(m); var a = _a;
        a.Named(own, "", m.P); a.Text(own, "PositionCombinedString", s => m.Plays = NowRule.Plain(s)); a.Num(own, "TacticsUnavailabilityStatus", n => m.Status = (int)n);
        a.Ask(own, "IsInjured", x =>
        {
            if (!ClubAsk.Yes(x) || m.Hurt) return; m.Hurt = true;
            a.Text(own, "CurrentInjury.InjuryDescription", s => m.Injury = s, false); a.Text(own, "CurrentInjury.InjuryDurationShort", s => m.Long = s, false);
        });
        double lo = double.NaN, hi = double.NaN; void Set() => m.Best = new DealRule.Stars(lo, hi);
        a.Num(own, "BestRoleStarRange.MinValue", n => { lo = n; Set(); }); a.Num(own, "BestRoleStarRange.MaxValue", n => { hi = n; Set(); });
        return m;
    }

    // Who stands where, asked anew: FM's two lists, the eleven and the bench
    private void Places(float now)
    {
        if (_tactic == null) return; _places?.End(); var a = _places = new ClubAsk(Part) { At = _at }; var next = _next = new(); _askedAt = now;
        void List(string path, bool bench) => a.List(_tactic, path, rows =>
        {
            next.RemoveAll(s => s.Bench == bench); int k = 0;
            foreach (var row in rows)
            {
                var s = new Spot { Row = row, Bench = bench, Order = k++ }; next.Add(s);
                a.Num(row, "TeamSelectionIndex", n => s.Slot = (int)n, !bench || !_mute); a.Ask(row, "Player", v => s.Who = v.Get() == null || Void(v) ? null : Fm.Rewrap(v));
                if (bench) continue;
                for (int i = 0; i < 2; i++)
                {
                    int side = i; string of = side == 0 ? "IP" : "OOP";
                    a.Ask(row, of + "Position", v => { s.At[side] = TypedValue.CreateCopyFrom(v); if (side == 0) s.Mask = Where(v); }); a.Ask(row, of + "Role", v => s.Role[side] = TypedValue.CreateCopyFrom(v));
                }
            }
        }, true, _at, bench ? 30 : 11);
        List("FilteredSubs", true); List("TacticalPositionsCombined", false);          // (FM answers in this order: the eleven are the last to come)
    }
    private static int Where(TypedValue v) { double n = ClubAsk.Number(v); return double.IsNaN(n) ? Spots.Mask(ClubAsk.Str(v)) : (int)n; }

    // The new lists are whole: they are what counts from here on
    private bool Come(float now)
    {
        if (_next == null) return false; _places.Pump(Idle.ForPage());
        var eleven = _next.Where(s => !s.Bench).ToList(); bool settled = _places.Settled(now, eleven.Count == 11 && eleven.All(s => s.Slot >= 0 && s.Who != null), 0.4f);
        if (!settled || !_squadIn || eleven.Count == 0) return false;
        _spots = _next; _next = null; _who = new(); _mute = _spots.Any(s => s.Bench) && _spots.Where(s => s.Bench).All(s => s.Slot < 0);
        foreach (var s in _spots)
        {
            // (a place on the bench has FM's number where it says one, else its place in the list)
            if (s.Bench && s.Slot < 11) s.Slot = 11 + s.Order; if (s.Slot < 0) continue;
            if (!s.Bench) _masks[s.Slot] = s.Mask;
            _who[s.Slot] = s.Who == null ? null : Known(s.Who);
        }
        return true;
    }
    private readonly List<TypedValue> _blank = new();                          // what FM has for a place with nobody in it
    private static bool Void(TypedValue v) => ClubAsk.Record(v) is { Kind: >= 0, No: < 0 };
    private GapMan Known(TypedValue v) => _blank.Exists(b => Same(v, b)) ? null : _men.Find(m => Same(v, (TypedValue)m.Who) || m.Also is TypedValue other && Same(v, other)) ?? Man(v, true);
    private static bool Same(TypedValue a, TypedValue b) { if (ClubAsk.Record(a) is { Kind: >= 0 } x && ClubAsk.Record(b) is { Kind: >= 0 } y) return x == y; try { return a.Equals(b); } catch { return false; } }

    // ---- a frame ---------------------------------------------------------------------------------------------------------------------------------------------

    internal void Tick(float now)
    {
        _a.Pump(Idle.ForPage()); _stars?.Pump(Idle.ForPage());
        if (Lost != null) return;
        if (!Ready) { Begin(now); return; }
        if (!F.Auto && now - _from < 4f && Table(now) != null) { F.Auto = true; Version++; }
        Moving(now);
        // injuries and stars that come late
        int v = _a.Version + (_stars?.Version ?? 0); if (v != _heard && !F.Busy) { _heard = v; GapRule.Plan(F.Rows, _who, _men); Version++; }
    }

    // Everything about the squad that is needed, and who stands where. FM never answers some of it: Settled goes on once the needed part is in
    private bool Read(float now)
    {
        bool all = _squadIn && _men.TrueForAll(m => m.Stray ? m.P.Is || !_who.Any(q => q.Key < 11 && q.Value == m) : m.P.Is && m.Status != GapMan.Unsaid), told = _a.Settled(now, all, 1.2f);
        if (_next != null) Come(now); if (_next != null || _spots.Count == 0 || !_squadIn || !told) return false;
        // one who came in with the places and not with the squad was asked about just now
        foreach (var m in _men.Where(m => m.Stray).ToList())
        {
            var slots = _who.Where(q => q.Value == m).Select(q => q.Key).ToList();
            if (!m.P.Is) { _blank.Add((TypedValue)m.Who); foreach (int k in slots) _who[k] = null; _men.Remove(m); }
            else if (_men.Where(x => !x.Stray && x.P.Name == m.P.Name).ToList() is { Count: 1 } same) { same[0].Also = m.Who; foreach (int k in slots) _who[k] = same[0]; _men.Remove(m); }
        }
        return true;
    }

    private void Prepare(float now)
    {
        if (_prepared && _next == null || !Read(now)) return;
        var rows = GapRule.Find(_who, _masks); _early = rows.Count; Abilities(rows);
        if (!_prepared) { _prepared = true; Note($"read ahead in {(now - _from) * 1000:0} ms, {_a.Count} asks: squad {_men.Count}, {rows.Count} to replace; not answered: {_a.Missing}"); }
    }

    private void Begin(float now)
    {
        bool late = now - _from > Patience;
        if (!_found)
        {
            if (!Read(now)) { if (late) Lost = $"not enough came (squad {_men.Count}, places {_spots.Count}; not answered: {_a.Missing} {_places?.Missing})"; return; }
            foreach (var m in _men) m.Named = false; foreach (var m in _who.Values) if (m != null) m.Named = GapRule.Names(F.Said, m.P.Name);
            var rows = GapRule.Find(_who, _masks);
            if (rows.Count == 0) { if (now - _from > 1.2f) Lost = "nobody picked is unavailable: FM asks something else"; return; }
            _found = true; F.Rows.AddRange(rows); Abilities(rows);
        }
        if (_stars != null && !_stars.Settled(now, F.Rows.TrueForAll(g => g.Bench || _men.Exists(m => m.As.TryGetValue(g.Slot, out var x) && x.Known)), 0.6f)) return;
        F.Auto = Table(now) != null;
        GapRule.Plan(F.Rows, _who, _men); _heard = _a.Version + (_stars?.Version ?? 0); Ready = true; Version++;
        Note($"{F.Rows.Count} to replace after {(now - _from) * 1000:0} ms{(_prepared ? ", read ahead" : "")}: {string.Join(", ", F.Rows.Select(r => $"{r.Label} {r.Was?.P.Name ?? "nobody"} (status {(r.Was == null ? "-" : r.Was.Status == GapMan.Unsaid ? "unsaid" : r.Was.Status)}) > {r.For?.P.Name ?? "nobody"} {r.Stars.Value:0.#}"))}; squad {_men.Count}, bench {_who.Count(k => k.Key >= 11 && k.Value != null)} of {_who.Keys.Count(k => k >= 11)}, {_choices.Count} places to choose from, FM's table {(F.Auto ? "found" : "NOT found")}, {Tables()}; not answered: {_a.Missing} {_stars?.Missing}");
    }

    // How good each of those who could come in would be in the roles of the places to be filled. Those asked before in the same roles aren't asked again
    private readonly Dictionary<int, string> _roles = new(); private readonly HashSet<(GapMan, int)> _asked = new();
    private void Abilities(List<GapPlace> rows)
    {
        foreach (var g in rows.Where(r => !r.Bench))
        {
            if (_spots.Find(s => !s.Bench && s.Slot == g.Slot) is not { } spot || spot.At.Any(x => x == null) || spot.Role.Any(x => x == null)) { Note($"{g.Label}: no place or role from FM"); continue; }
            string of = string.Join("|", spot.At.Concat(spot.Role).Select(v => $"{ClubAsk.Number(v)}{ClubAsk.Str(v)}"));
            if (_roles.TryGetValue(g.Slot, out string was) && was != of) { _stars?.End(); _stars = null; _asked.Clear(); foreach (var m in _men) m.As.Clear(); _roles.Clear(); Abilities(rows); return; }
            _roles[g.Slot] = of; var a = _stars ??= new ClubAsk(Part) { At = _at };
            foreach (var m in _men.Where(m => m.P.Is && !m.Out && !_who.Any(q => q.Key < 11 && q.Value == m)))
            {
                if (!_asked.Add((m, g.Slot))) continue;
                var with = new (double Lo, double Hi)[] { (double.NaN, double.NaN), (double.NaN, double.NaN) }; int slot = g.Slot;
                for (int i = 0; i < 2; i++)
                {
                    int side = i; var at = TacticStars.Names(("tactic", _tactic), ("person", (TypedValue)m.Who), ("positionmask", spot.At[side]), ("rolemask", spot.Role[side]));
                    void Set() => m.As[slot] = TacticStarsRule.Of(with[0], with[1]);
                    a.Num(_tactic, "PlayerContextRoleAbility.MinValue", n => { with[side].Lo = n; Set(); }, true, at); a.Num(_tactic, "PlayerContextRoleAbility.MaxValue", n => { with[side].Hi = n; Set(); }, true, at);
                }
            }
        }
    }

    // ---- what is pressed ------------------------------------------------------------------------------------------------------------------------------------------

    internal void Clicked(string what)
    {
        if (!Ready || F.Busy) return; var q = what.Split(':');
        if (q[0] == "all") { foreach (var g in F.Rows.Where(r => !r.Done && r.For != null).OrderBy(r => r.Slot).ToList()) In(g); return; }
        if (q.Length < 2 || !int.TryParse(q[1], out int slot) || F.Rows.Find(r => r.Slot == slot && r.After == null) is not { } row) return;
        if (q[0] == "auto" && !row.Done && row.For != null) In(row); else if (q[0] == "undo" && row.Done && row.Was != null) Back(row);
    }

    private sealed class Move { public GapMan On; public int Slot; public Action<bool> Then; public bool Held, Sent, Menu; public float From = -1f, Next; public int Look; public DragAndDropSubsystem Hub; public string Way = ""; }
    private readonly Queue<Move> _todo = new(); private Move _m;
    private void Put(GapMan on, int slot, Action<bool> then) => _todo.Enqueue(new Move { On = on, Slot = slot, Then = then });

    private void In(GapPlace g)
    {
        g.Busy = true; g.Failed = ""; Version++; var man = g.For; int from = Slot(man);
        Put(man, g.Slot, ok =>
        {
            g.Busy = false; g.Done = ok; if (!ok) g.Failed = "Not changed. Pick on Tactics"; Version++; if (!ok || g.Bench || from < 11) return;
            // the place he had on the bench: whoever stands there now can't play, or nobody does
            if (_who.GetValueOrDefault(from) is { Out: false, P: { Is: true } }) return;
            var left = new GapPlace { Slot = from, Label = GapRule.SubLabel(from), Was = man, After = g, Moved = "Moved to " + g.Label }; F.Rows.RemoveAll(r => r.Slot == from && r.Bench && !r.Done); F.Rows.Add(left);
            GapRule.Plan(F.Rows, _who, _men); if (left.For != null) In(left);
        });
    }

    // Everybody where he was: first the bench place that was filled after him, then he himself
    private void Back(GapPlace g)
    {
        g.Busy = true; g.Failed = ""; Version++; var left = F.Rows.Find(r => r.After == g); var was = g.Was;
        void Self() => Put(was, g.Slot, ok => { g.Busy = false; g.Done = !ok; if (!ok) g.Failed = "Not undone. Change on Tactics"; else GapRule.Plan(F.Rows, _who, _men); Version++; });
        int bench = left?.Slot ?? g.From;
        if (g.Bench || bench < 11) { Self(); return; }
        // (dropped on the bench place he had: the other goes to his in the eleven, and out again with the next change)
        Put(g.For, bench, ok => { if (ok) { if (left != null) F.Rows.Remove(left); if (_who.GetValueOrDefault(g.Slot) == was) { g.Busy = false; g.Done = false; GapRule.Plan(F.Rows, _who, _men); Version++; } else Self(); } else { g.Busy = false; g.Failed = "Not undone. Change on Tactics"; Version++; } });
    }

    private int Slot(GapMan m) { foreach (var (slot, who) in _who) if (who == m) return slot; return -1; }

    // ---- a change on FM's page ----------------------------------------------------------------------------------------------------------------------------------------

    private void Moving(float now)
    {
        if (_m == null) { if (_todo.Count == 0) return; _m = _todo.Dequeue(); _m.From = now; }
        var m = _m;
        if (m.Sent)
        {
            if (_next == null) { if (now - _askedAt > 0.12f) Places(now); return; }
            if (!Come(now)) { if (now - m.From > Took + 1f) Failed("FM no longer says who stands where"); return; }
            if (_who.GetValueOrDefault(m.Slot) == m.On) { Done(true, $"{m.Way}, {(now - m.From) * 1000:0} ms"); return; }
            if (now - m.From < Took) return;
            if (m.Menu) { Failed($"{m.Way}: FM changed nothing"); return; }
            Note($"{m.On.P.Name} to {m.Slot}: {m.Way}: FM changed nothing, by the list in his row now"); m.Menu = true; m.Sent = false; m.From = now; m.Look = 0; return;
        }
        if (_who.GetValueOrDefault(m.Slot) == m.On) { Done(true, "stands there already"); return; }
        if (now < m.Next) return;
        if (now - m.From > Took) { if (m.Menu || m.Held) Failed(m.Held ? "no row to drop him on" : "his row was not found"); else { m.Menu = true; m.From = now; m.Look = 0; } return; }
        if (Table(now) is not { } table) { Failed("FM's table is gone"); return; }
        var off = _who.GetValueOrDefault(m.Slot); m.Menu |= off is not { P: { Is: true } };
        if (m.Menu) { Choose(table, m, now); return; }
        m.Hub ??= GameSubsystems.Get<DragAndDropSubsystem>(); if (m.Hub is not { } hub) { m.Menu = true; return; }
        if (m.Held && !hub.IsDragging) { m.Held = false; m.Menu = true; m.From = now; Drop(); return; }
        if (!m.Held)
        {
            if (hub.IsDragging) return;
            if (Handle(table, m.On) is not { } from) { Roll(table, m, now); return; }
            from.Interact(); if (!hub.IsDragging) { m.Menu = true; return; }
            m.Held = true; m.Look = 0; try { hub.m_visualRoot.Root.style.opacity = 0; } catch { }
        }
        if ((Mark(m.Slot) ?? Handle(table, off)) is not { } to) { Roll(table, m, now); return; }
        to.Interact(); if (hub.IsDragging) { Drop(); m.Held = false; m.Menu = true; m.From = now; m.Look = 0; return; }
        Unveil(m); m.Held = false; Sent(m, $"dragged on {off.P.Name}'s {(to.name == Marker ? "place on the pitch" : "row")}", now);
    }

    // The list in his row: one of FM's places for each line. Only somebody who isn't in the eleven has it
    private void Choose(StreamedTable table, Move m, float now)
    {
        int at = _choices.IndexOf(m.Slot); if (at < 0) { Failed($"place {m.Slot} is not among FM's {_choices.Count}"); return; }
        if (Row(table, m.On, out var cols) is not { } row) { Roll(table, m, now); return; }
        var menu = Picked.Where(cols.ContainsKey).Select(id => First<SIDropdown>(MatchTable.Cell(row, cols[id]), 0)).FirstOrDefault(x => x != null); if (menu == null) { Failed("no list in his row"); return; }
        if (at >= menu.ChoicesCount) { FmMenu.Afresh(menu); m.Next = now + Step; return; }
        menu.TriggerSelectionEvent(at); Sent(m, "chosen in his row's list", now);
    }

    private void Sent(Move m, string how, float now) { m.Way = how; m.Sent = true; m.From = now; _next = null; _askedAt = now; }
    private void Done(bool ok, string say) { var m = _m; _m = null; Drop(m); Note($"{m.On.P.Name} to {(m.Slot >= 11 ? GapRule.SubLabel(m.Slot) : GapRule.Label(m.Slot, _masks.GetValueOrDefault(m.Slot)))}: {say}"); m.Then(ok); }
    private void Failed(string why) => Done(false, "NOT done: " + why + (_table is { } t && MatchTable.Seen(t, out var cols) is { } rows ? $" ({rows.hierarchy.childCount} rows of {t.ListItemCount}, columns {string.Join(",", cols.Keys.Take(12))})" : " (no table)"));

    private static void Unveil(Move m) { try { if (m?.Hub != null) m.Hub.m_visualRoot.Root.style.opacity = StyleKeyword.Null; } catch { } }
    // A drag of ours that isn't over: FM's own is never touched
    private void Drop(Move of = null) { var m = of ?? _m; if (m is not { Held: true }) return; try { if (m.Hub.IsDragging) m.Hub.CancelDrag(); } catch (Exception e) { Note("letting go: " + Hover.FirstLine(e.Message)); } Unveil(m); }

    // ---- FM's table ------------------------------------------------------------------------------------------------------------------------------------------------------

    private StreamedTable Table(float now)
    {
        if (_table?.panel != null) return _table; if (now < _tableAt) return null; _tableAt = now + 0.2f; _table = null;
        if (_panel?.panel?.visualTree is not { } root) return null; var all = root.Query<VisualElement>((string)null, TableClass).ToList();
        for (int i = 0; i < all.Count && _table == null; i++) if (all[i].TryCast<StreamedTable>() is { } t && t.areAncestorsAndSelfDisplayed && t.ListItemCount > 0 && MatchTable.Seen(t, out _) != null) _table = t;
        return _table;
    }
    // for the log: what there was to look at
    private string Tables()
    {
        if (_panel?.panel?.visualTree is not { } root) return "no page"; var all = root.Query<VisualElement>((string)null, TableClass).ToList(); var o = new List<string>();
        for (int i = 0; i < all.Count && i < 4; i++) if (all[i].TryCast<StreamedTable>() is { } t) { MatchTable.Seen(t, out var cols); o.Add($"{(t.areAncestorsAndSelfDisplayed ? "shown" : "hidden")} {t.ListItemCount} rows by {cols?.Keys.FirstOrDefault() ?? "nothing"}"); }
        return o.Count == 0 ? "no table on the page" : string.Join(" + ", o);
    }

    // His row among those FM has made: what FM would drag from it is the player. Else by the number of his place in the team, else by his name; never one of two
    private VisualElement Row(StreamedTable table, GapMan man, out Dictionary<string, int> cols)
    {
        var rows = MatchTable.Seen(table, out cols); if (rows == null || man == null) return null; VisualElement placed = null, named = null; int count = 0, at = Slot(man); bool name = cols.TryGetValue("name", out int col);
        for (int i = 0; i < rows.hierarchy.childCount && i < 80; i++)
        {
            var r = rows.hierarchy[i]; if (r.resolvedStyle.display == DisplayStyle.None || First<FMDraggableObject>(r, 0) is not { } h) continue;
            TypedValue who = null; try { who = h.DragData; } catch { }
            if (who?.Get() != null && ClubAsk.Record(who) is { Kind: >= 0, No: >= 0 }) { if (Same(who, (TypedValue)man.Who) || man.Also is TypedValue other && Same(who, other)) return r; continue; }
            if (at >= 0 && Index(h) == at) placed = r;
            if (name && OppReport.Says(MatchTable.Cell(r, col), man.P.Name, 0)) { named = r; count++; }
        }
        return placed ?? (count == 1 ? named : null);
    }
    private static int Index(VisualElement e) { try { double n = ClubAsk.Number(Fm.Context(e, "teamselectionindex", out _, true)); return double.IsNaN(n) ? -1 : (int)n; } catch { return -1; } }
    private FMDraggableObject Handle(StreamedTable table, GapMan man) => Row(table, man, out _) is { } row ? First<FMDraggableObject>(row, 0) : null;
    // A place in the eleven: its marker on FM's pitch, which is always there (0.36: a swap in a match went that way)
    private FMDraggableObject Mark(int slot)
    {
        if (slot >= 11 || _panel?.panel?.visualTree is not { } root) return null; var all = root.Query<VisualElement>(Marker, (string)null).ToList();
        for (int i = 0; i < all.Count; i++) if (all[i].areAncestorsAndSelfDisplayed && Index(all[i]) == slot && all[i].TryCast<FMDraggableObject>() is { } m) return m;
        return null;
    }

    // FM makes only the rows in view: on to the next lot of them
    private static void Roll(StreamedTable table, Move m, float now)
    {
        m.Next = now + Step; int n = table.ListItemCount; if (n <= 0 || table.ListElement is not { } list) return;
        list.EnsureRowVisible(Math.Min(n - 1, m.Look)); m.Look = m.Look >= n - 1 ? 0 : m.Look + 8;
    }
    private static T First<T>(VisualElement e, int depth) where T : VisualElement
    {
        if (e == null || depth > 14) return null; if (e.TryCast<T>() is { } hit) return hit;
        for (int i = 0; i < e.hierarchy.childCount; i++) if (First<T>(e.hierarchy[i], depth + 1) is { } h) return h;
        return null;
    }
}
