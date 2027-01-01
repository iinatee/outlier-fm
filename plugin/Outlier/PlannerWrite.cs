using System;
using System.Collections.Generic;
using System.Linq;
using FM.GamePlugin;
using SI.Bindable;
using SI.Core;
using SI.Interop;
using UnityEngine;

namespace Outlier;

// Changes of the Squad Planner's plan, passed on to FM. The page shows them at once; FM is told after it, a list at a time, and its plans are read again: what FM says then is what stands there.
//
// FM's orders to Team.Manager.SquadPlanner (27.2.1, read in FM's code): MovePlayer takes a player out of a list and puts them in at an index, AddPlayer puts one of the drop-down's rows last,
// RemovePlayer takes a player out, and two more copy a season's plan and let the assistant suggest. None says which season, tactic and position it is for: FM takes them from the first ask for
// CurrentPlan that is open, which is its own page's under ours. So the season and the position are set as that page sets them (Fm.Hold, Fm.Live), it is made sure that the page looks there, and
// only then the order goes. Where the page doesn't follow nothing is sent. Every change is checked against all three seasons, and put back once if something else came of it.
internal static class PlannerWrite
{
    private const uint Move = 68, Add = 69, Remove = 70, Suggest = 71, CopyPlan = 72, Player = 0x4C205842, Index = 0x6A466259, Value = 0x7074766C; private const float Gap = 0.1f, Each = 0.03f, Follow = 1.2f, Blind = 0.5f;
    private enum At { Idle, Hold, Follow, Rows, Send, Gap, Check }
    private static At _at; private static float _from, _next; private static List<string>[][] _has, _want, _start; private static readonly Stack<List<string>[][]> Was = new();
    private static List<PlannerRule.Step> _steps = new(); private static int _season, _list, _came, _looks, _sent; private static bool _back; private static ClubAsk _rows; private static Dictionary<int, TypedValue> _offered; private static List<(string Name, TypedValue Row)> _names = new();
    // an order for a whole season: a copy to another one, or what the assistant suggests
    private sealed class Whole { public int Season, To = -1; public object Row; } private static readonly Queue<Whole> Wholes = new(); private static Whole _whole; private static bool _asked;
    internal static string Said = ""; private static float _saidAt; internal static int Failed, Version; internal static int Undos => Was.Count; internal static bool Busy => _at != At.Idle || _want != null || Wholes.Count > 0; internal static bool Ahead => Busy;
    private static int _notes; private static void Note(string s) { if (_notes++ < 60) Out.Line("planner page: " + s); }
    internal static PageLooks Where;                    // FM's page under ours: what it looks at (PlannerPages)
    internal delegate (double Season, double Mask, double Tactic) PageLooks();

    // ---- what the page asks for ------------------------------------------------------------------------------------------------------------------------------------------------------------

    internal static void Want(List<string>[][] plans, bool keep = true)
    {
        var f = PlannerRead.F; if (!f.PlansIn || PlannerRule.Same(plans, f.Plans)) return; if (keep) Kept(f); _want = PlannerRule.Copy(plans); f.Plans = PlannerRule.Copy(plans); _back = false; Say("");
    }
    private static void Kept(PlanFacts f) { Was.Push(PlannerRule.Copy(f.Plans)); if (Was.Count > 30) { var l = Was.Take(20).Reverse().ToList(); Was.Clear(); foreach (var p in l) Was.Push(p); } if (_want == null && _start == null) _start = PlannerRule.Copy(PlannerRead.Said); }
    internal static void Undo() { if (Was.Count == 0 || Wholes.Count > 0 || _whole != null) return; var p = Was.Pop(); if (_start == null) _start = PlannerRule.Copy(PlannerRead.Said); Want(p, false); Version++; }
    internal static void Copy(int from, IEnumerable<int> to)
    {
        var f = PlannerRead.F; if (!f.PlansIn) return; var p = PlannerRule.Copy(f.Plans); var all = to.Where(t => t != from && !p[t].Zip(p[from]).All(q => q.First.SequenceEqual(q.Second))).ToList(); if (all.Count == 0) return;
        bool quiet = !Busy; foreach (int t in all) p[t] = p[from].Select(l => l.ToList()).ToArray(); Want(p); if (quiet) foreach (int t in all) Wholes.Enqueue(new Whole { Season = from, To = t });      // what FM's own copy leaves to be done is done player by player
    }
    internal static void Ask(int season, int row) { var f = PlannerRead.F; if (Busy || row < 0 || row >= f.Asks.Count) return; Kept(f); _asked = true; _want = null; Wholes.Enqueue(new Whole { Season = season, Row = f.Asks[row].Row }); Say(""); }
    // Another tactic, or other positions in it: nothing that was to be done is still meant
    internal static void Others() { Was.Clear(); Stop(); }
    private static void Say(string s) { Said = s; _saidAt = Time.realtimeSinceStartup; Version++; }

    internal static void Stop() { Let(); _at = At.Idle; _want = _start = _has = null; _whole = null; _asked = false; Wholes.Clear(); _steps.Clear(); _back = false; _sent = 0; }
    // The page is left: nothing of it stays open, and what FM hasn't been told is not done
    internal static void Left() { if (Busy) Note($"left in the middle of a change ({_at}): what FM took of it stands"); bool was = Busy; Stop(); Said = ""; if (was) { PlannerRead.F.Plans = PlannerRule.Copy(PlannerRead.Said); PlannerRead.Again("plans"); } }
    internal static void NewSave() { Stop(); Was.Clear(); Said = ""; Failed = 0; }

    // ---- where FM's page looks --------------------------------------------------------------------------------------------------------------------------------------------------------------------

    private static Bindings.Key _held; private static readonly List<(Bindings.Key Key, Bindings.ValueChangedCallback Cb)> _live = new(); private static double _seasonIs, _maskIs; private static int _gen;
    private static void Hold()
    {
        if (_held.IsValid()) return; int gen = ++_gen; _seasonIs = _maskIs = double.NaN; _held = Fm.Hold(default, PlannerRead.Planner); if (!_held.IsValid()) throw new InvalidOperationException("no place for the planner");
        _live.Add(Fm.Live(_held, "SquadPlanType", v => { if (gen == _gen) _seasonIs = ClubAsk.Number(v); })); _live.Add(Fm.Live(_held, "SelectedPositionMask", v => { if (gen == _gen) _maskIs = ClubAsk.Number(v); }));
    }
    private static void Let() { _gen++; if (_held.IsValid()) Fm.Leave(_held); _held = default; Fm.Release(_live); _rows?.End(); _rows = null; _offered = null; }
    internal static int OpenNow => _live.Count + (_rows?.Count ?? 0);
    private static void Look(int season, TypedValue mask) { var k = _live[0].Key; if (!k.IsValid()) throw new InvalidOperationException("no place for the season"); Fm.B.Set(ref k, TypedValue.Create(season), Bindings.SetFlags.Default); if (mask == null) return; k = _live[1].Key; if (!k.IsValid()) throw new InvalidOperationException("no place for the position"); Fm.B.Set(ref k, mask, Bindings.SetFlags.Default); }

    // ---- each frame ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------

    private static InteropReference As(TypedValue v) => v?.Get()?.TryCast<InteropReference>();
    private static void Send(uint what, TypedValue with, string says) { var on = As(PlannerRead.Planner); var game = GameSubsystems.Get<GameInteropSubsystem>(); if (on == null || game == null) throw new InvalidOperationException("no planner to tell"); game.SendEvent(what, on, with); _sent++; if (_told++ < 40) Note("sent: " + says); } private static int _told;
    private static void Go(At at, float now, float wait = 0f) { _at = at; _from = now; _next = now + wait; }

    internal static void Step(float now, long until)
    {
        if (Said != "" && now - _saidAt > 8f) Say(""); if (!Busy) return; var f = PlannerRead.F; if (!f.PlansIn || PlannerRead.Planner == null) { Stop(); return; } if (now < _next) return;
        try
        {
            switch (_at)
            {
                case At.Idle:
                    _has ??= PlannerRule.Copy(PlannerRead.Said); if (Wholes.Count > 0) { _whole = Wholes.Dequeue(); _season = _whole.Season; _list = -1; Go(At.Hold, now); break; } _whole = null;
                    if (_want == null) { Go(At.Check, now, 0.15f); _came = PlannerRead.Came; PlannerRead.Again("plans"); break; } var all = PlannerRule.Steps(_has, _want);
                    if (all.Count == 0) { Go(At.Check, now, 0.15f); _came = PlannerRead.Came; PlannerRead.Again("plans"); break; } (_season, _list) = (all[0].Season, all[0].List); _steps = all.TakeWhile(s => s.Season == _season && s.List == _list).ToList(); Go(At.Hold, now); break;
                case At.Hold:
                    Hold(); if (double.IsNaN(_seasonIs) && now - _from < 1f) break; Look(_season, _list < 0 ? null : f.Lists[_list].MaskOf as TypedValue); Go(At.Follow, now, 0.02f); break;
                case At.Follow:
                {
                    var w = Where?.Invoke() ?? (double.NaN, double.NaN, double.NaN); bool seen = !double.IsNaN(w.Season) && (_list < 0 || !double.IsNaN(w.Mask)); bool there = w.Season == _season && (_list < 0 || w.Mask == f.Lists[_list].Mask) && (double.IsNaN(w.Tactic) || w.Tactic == f.Tactic);
                    // where FM's page doesn't say, or says the position in another way than any list here does, what the planner itself says has to do
                    bool own = _seasonIs == _season && (_list < 0 || _maskIs == f.Lists[_list].Mask), other = w.Season == _season && (double.IsNaN(w.Tactic) || w.Tactic == f.Tactic) && !f.Lists.Exists(l => l.Mask == w.Mask); if (own && now - _from > Blind && (!seen || other)) there = true;
                    if (!there) { if (now - _from > Follow) { Note($"FM's page looks at season {w.Season}, position {w.Mask}, tactic {w.Tactic} (the planner at {_seasonIs}, {_maskIs}), not at {_season}, {(_list < 0 ? "any" : f.Lists[_list].Mask)}, {f.Tactic}: nothing sent"); Refused(f, now); } break; }
                    if (_whole == null && !_steps.Exists(s => s.What == PlannerRule.Do.Add) || _whole is { Row: not null }) { Go(At.Send, now, 0.05f); break; }
                    _offered = new(); _names = new(); var into = _offered; var named = _names; var a = _rows = new ClubAsk("squad planner rows") { Stays = true, At = PlannerRead.At(("squadplantype", TypedValue.Create(_season)), ("tacticindex", PlannerRead.Tactic(f.Tactic)), ("positionindex", _list < 0 ? null : f.Lists[_list].MaskOf as TypedValue)) };
                    a.List(PlannerRead.Planner, _whole != null ? "CopyPlanDropdown" : "AddPlayerDropdown", rows => { foreach (var r in rows) a.Ask(r, "PropertyValue", v => { double n = ClubAsk.Number(v); int no = double.IsNaN(n) ? ClubAsk.Record(v).No : (int)n; if (no >= 0) into[no] = r; }); if (_whole == null) foreach (var r in rows) a.Text(r, "DisplayValue", s => named.Add((s, r)), false); }, most: 250); Go(At.Rows, now); break;
                }
                case At.Rows:
                    if (!_rows.Empty) _rows.Pump(until); if (!_rows.Settled(now, now - _from > 0.8f, 1.5f)) break; _rows.End(); _rows = null; Go(At.Send, now, 0.03f); break;
                case At.Send:
                    if (_whole != null)
                    {
                        if (_whole.Row != null) Send(Suggest, (TypedValue)_whole.Row, $"the assistant's suggestion for season {_season}"); else if (_offered != null && _offered.TryGetValue(_whole.To, out var row)) Send(CopyPlan, row, $"season {_season} copied to {_whole.To}"); else Note($"FM has no copy to season {_whole.To} (it has {string.Join(", ", _offered?.Keys.ToArray() ?? Array.Empty<int>())}): player by player");
                        _offered = null; if (Wholes.Count > 0) { Go(At.Idle, now, Gap); break; } _whole = null; Go(At.Check, now, 0.3f); _came = PlannerRead.Came; PlannerRead.Again("plans"); break;
                    }
                    if (_steps.Count == 0) { _offered = null; Go(At.Idle, now, Gap); break; } var s1 = _steps[0]; _steps.RemoveAt(0); Tell(f, s1); PlannerRule.Done(_has, s1); _next = now + Each; break;
                case At.Check:
                    if (PlannerRead.Came == _came) { if (now - _from < 8f) break; Note("FM's plans were not read again after a change"); Stop(); f.Plans = PlannerRule.Copy(PlannerRead.Said); Version++; break; }
                    Checked(f, now); break;
            }
        }
        catch (Exception e) { Note($"{_at}: {Hover.FirstLine(e.Message)}"); Refused(f, now); }
    }

    private static void Tell(PlanFacts f, PlannerRule.Step s)
    {
        if (f.Man(s.Man)?.Src is not TypedValue who) throw new InvalidOperationException("the player is not known to FM"); string at = $"season {s.Season}, {Posn.Of(RecruitRule.Base(f.Lists[s.List].Mask))?.Pill}";
        switch (s.What)
        {
            case PlannerRule.Do.Remove: Send(Remove, who, $"a player out of {at}"); break; case PlannerRule.Do.Move: Send(Move, Of((Player, who), (Index, TypedValue.Create(s.To))), $"a player to {s.To + 1} of {at}"); break;
            case PlannerRule.Do.Add:
            {
                // FM's row for the player is known by their number, where the numbers of the rows are those of players we know; else by the name, where one row has it
                int no = ClubAsk.Record(who).No, known = f.Men.Values.Count(m => m.Src is TypedValue v && _offered?.ContainsKey(ClubAsk.Record(v).No) == true); bool sure = known >= 5; string name = f.Man(s.Man).P.Name; var by = name == "" ? new() : _names.Where(n => n.Name == name).ToList();
                if (sure && _offered.TryGetValue(no, out var row)) Send(Add, row, $"a player added to {at}"); else if (by.Count == 1) Send(Add, by[0].Row, $"a player added to {at}, by name"); else if (sure) { Note($"not among the {_offered.Count} FM offers for {at}"); Send(Add, Of((Value, TypedValue.Create(no))), $"a player added to {at} by number"); }
                else throw new InvalidOperationException($"no row for the player among the {_offered?.Count ?? 0} FM offers ({known} known)"); break;
            }
        }
    }
    private static TypedValue Of(params (uint Key, TypedValue Value)[] all) { var r = new DynamicReference(); foreach (var (k, v) in all) r.Add(k, v); return Fm.AsTyped(r); }

    private static void Checked(PlanFacts f, float now)
    {
        var said = PlannerRead.Said; _has = PlannerRule.Copy(said); if (_want == null && _asked) { bool none = _start != null && PlannerRule.Same(said, _start); if (none && _looks++ < 1) { Go(At.Check, now, 0.4f); _came = PlannerRead.Came; PlannerRead.Again("plans"); return; } _looks = 0; if (none && Was.Count > 0) Was.Pop(); Stop(); f.Plans = PlannerRule.Copy(said); Say(none ? "Your assistant changed nothing" : ""); return; }
        if (_want == null || PlannerRule.Same(said, _want)) { if (_sent > 0) Note($"FM took {_sent} order{(_sent == 1 ? "" : "s")}"); bool back = _back; Stop(); _looks = 0; if (!back) Failed = 0; f.Plans = PlannerRule.Copy(said); Version++; return; }
        // once more in a moment: FM may not have been done. Then what is still missing is sent again
        if (_looks++ < 3) { if (_looks == 2) { Go(At.Idle, now, 0.2f); return; } Go(At.Check, now, 0.35f); _came = PlannerRead.Came; PlannerRead.Again("plans"); return; }
        Note($"FM's plan is another than was asked for: {PlannerRule.Steps(said, _want).Count} steps apart"); Refused(f, now);
    }
    private static void Refused(PlanFacts f, float now)
    {
        _looks = 0; var start = _start; bool sent = _sent > 0, back = _back; Stop(); Failed++; if (Was.Count > 0 && !back) Was.Pop(); _has = null; f.Plans = PlannerRule.Copy(PlannerRead.Said); Say("FM did not take the change");
        // what came of it instead is put back, once
        if (sent && !back && start != null) { _want = start; f.Plans = PlannerRule.Copy(start); _back = true; _start = start; Go(At.Check, now, 0.3f); _came = PlannerRead.Came; PlannerRead.Again("plans"); } else if (sent) PlannerRead.Again("plans");
    }
}
