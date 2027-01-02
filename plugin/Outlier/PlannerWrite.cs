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
// FM's orders to Team.Manager.SquadPlanner (27.2.1, read in FM's code): MovePlayer takes a player out of a list and puts them in at an index, AddPlayer puts the player with a number (Value) last,
// RemovePlayer takes a player out, and two more copy a season's plan and let the assistant suggest. None says which season, tactic and position it is for: FM takes them from the first ask for
// CurrentPlan that is open. 0.58.1 only looked at where FM's page stood, and FM used another ask. So the season and the position are set as that page sets them (Fm.Hold, Fm.Live), then it is made
// sure that every such ask is for that place and that FM names there whom we have there (PlannerAim); else nothing is sent. The first order for a place goes alone, and the others follow only
// once FM names the players there as they are to be after it.
// The number is the player's own (DatabaseRecordReference.Index), which is all FM reads of the row that was picked in its drop-down; the drop-down itself is no list of players, but of the shortlist and
// the club's teams with their players two levels down (0.58.0 looked for the player in the first level, and found nobody). Every change is checked against all three seasons, and put back once if something else came of it.
internal static class PlannerWrite
{
    private const uint Move = 68, Add = 69, Remove = 70, Suggest = 71, CopyPlan = 72, Player = 0x4C205842, Index = 0x6A466259, Value = 0x7074766C; private const float Gap = 0.1f, Each = 0.03f, Follow = 2f, Again = 0.15f, Shown = 1.5f;
    private enum At { Idle, Hold, Follow, Send, Proof, Check }
    private static At _at; private static float _from, _next; private static List<string>[][] _has, _want, _start; private static readonly Stack<List<string>[][]> Was = new();
    private static List<PlannerRule.Step> _steps = new(); private static int _season, _list, _came, _looks, _sent; private static bool _back, _first; private static float _askAt;
    // an order for a whole season: a copy to another one, or what the assistant suggests
    private sealed class Whole { public int Season, To = -1, List = -1; public object Row; } private static readonly Queue<Whole> Wholes = new(); private static Whole _whole; private static bool _asked;
    internal static string Said = ""; private static float _saidAt; internal static int Failed, Version; internal static int Undos => Was.Count; internal static bool Busy => _at != At.Idle || _want != null || Wholes.Count > 0; internal static bool Ahead => Busy; internal static bool Sending => _at is At.Hold or At.Follow or At.Send or At.Proof;
    private static int _notes; private static void Note(string s) { if (_notes++ < 60) Out.Line("planner page: " + s); }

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
        bool quiet = !Busy && f.Tactics.Count == 1; foreach (int t in all) p[t] = p[from].Select(l => l.ToList()).ToArray(); Want(p); if (quiet) foreach (int t in all) Wholes.Enqueue(new Whole { Season = from, To = t });      // FM's own copy takes the plans of every tactic along, which Undo couldn't take back: with more than one, and for what it leaves to be done, it is done player by player
    }
    // list: the place that is looked at, which is the one FM's first suggestion is for
    internal static void Ask(int season, int row, int list) { var f = PlannerRead.F; if (Busy || row < 0 || row >= f.Asks.Count) return; Kept(f); _asked = true; _want = null; Wholes.Enqueue(new Whole { Season = season, Row = f.Asks[row].Row, List = list < f.Lists.Count ? list : -1 }); Say(""); }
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
    private static void Let() { _gen++; PlannerAim.Close(); if (_held.IsValid()) Fm.Leave(_held); _held = default; Fm.Release(_live); }
    internal static int OpenNow => _live.Count + PlannerAim.OpenNow;
    private static void Look(int season, TypedValue mask) { var k = _live[0].Key; if (!k.IsValid()) throw new InvalidOperationException("no place for the season"); Fm.B.Set(ref k, TypedValue.Create(season), Bindings.SetFlags.Default); if (mask == null) return; k = _live[1].Key; if (!k.IsValid()) throw new InvalidOperationException("no place for the position"); Fm.B.Set(ref k, mask, Bindings.SetFlags.Default); }

    // ---- each frame ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------

    private static InteropReference As(TypedValue v) => v?.Get()?.TryCast<InteropReference>();
    private static void Send(uint what, TypedValue with, string says) { var on = As(PlannerRead.Planner); var game = GameSubsystems.Get<GameInteropSubsystem>(); if (on == null || game == null) throw new InvalidOperationException("no planner to tell"); game.SendEvent(what, on, with); _sent++; if (_told++ < 40) Note("sent: " + says); } private static int _told, _followed;
    private static void Go(At at, float now, float wait = 0f) { _at = at; _from = now; _next = now + wait; }

    internal static void Step(float now, long until)
    {
        if (Said != "" && now - _saidAt > 8f) Say(""); if (!Busy) return; var f = PlannerRead.F; if (!f.PlansIn || PlannerRead.Planner == null) { Stop(); return; } if (now < _next) return;
        try
        {
            switch (_at)
            {
                case At.Idle:
                    _has ??= PlannerRule.Copy(PlannerRead.Said); if (Wholes.Count > 0) { _whole = Wholes.Dequeue(); _season = _whole.Season; _list = _whole.List; Go(At.Hold, now); break; } _whole = null;
                    if (_want == null) { Go(At.Check, now, 0.15f); _came = PlannerRead.Came; PlannerRead.Again("plans"); break; } var all = PlannerRule.Steps(_has, _want);
                    if (all.Count == 0) { Go(At.Check, now, 0.15f); _came = PlannerRead.Came; PlannerRead.Again("plans"); break; } (_season, _list) = (all[0].Season, all[0].List); _steps = all.TakeWhile(s => s.Season == _season && s.List == _list).ToList(); Go(At.Hold, now); break;
                case At.Hold:
                    if (PlannerRead.Reading("plans")) { _from = now; break; } Hold(); if (double.IsNaN(_seasonIs) && now - _from < 1f) break; if (_list < 0) _list = 0; _first = true; Look(_season, f.Lists[_list].MaskOf as TypedValue); PlannerAim.Open(_season, _list); Go(At.Follow, now, 0.02f); break;
                case At.Follow:
                {
                    bool? clear = PlannerAim.Clear(until); if (clear == null) break; bool same = PlannerAim.Full != null && PlannerAim.Full.SequenceEqual(_has[_season][_list]);
                    if (clear == true && same) { if (_followed++ < 12) Note($"FM's plan is at season {_season}, {f.Lists[_list].Mask} after {(now - _from) * 1000:0} ms: {PlannerAim.Says}"); Go(At.Send, now); goto case At.Send; }
                    if (now - _from > Follow) { Note($"not sure to reach season {_season}, {f.Lists[_list].Mask}, tactic {f.Tactic}: {PlannerAim.Says}, {_has[_season][_list].Count} here; nothing sent"); PlannerRead.Again("plans"); Refused(f, now); break; } PlannerAim.Begin(); _next = now + 0.05f; break;
                }
                case At.Send:
                    if (_whole != null)
                    {
                        if (_whole.Row != null) Send(Suggest, Of((Value, (TypedValue)_whole.Row)), $"the assistant's suggestion for season {_season}"); else Send(CopyPlan, Of((Value, TypedValue.Create(_whole.To))), $"season {_season} copied to {_whole.To}");
                        PlannerAim.Close(); if (Wholes.Count > 0) { Go(At.Idle, now, Gap); break; } _whole = null; Go(At.Check, now, 0.3f); _came = PlannerRead.Came; PlannerRead.Again("plans"); break;
                    }
                    if (_steps.Count == 0) { PlannerAim.Close(); Go(At.Idle, now, Gap); break; } var s1 = _steps[0]; _steps.RemoveAt(0); Tell(f, s1); PlannerRule.Done(_has, s1); if (_first) { _first = false; _askAt = now + Again; Go(At.Proof, now, Each); } else _next = now + Each; break;
                case At.Proof:
                    // FM may not say anything new to an ask that is open: a new one hears it
                    if (PlannerAim.Full != null && PlannerAim.Full.SequenceEqual(_has[_season][_list])) { Go(At.Send, now); break; } if (now - _from > Shown) { Note($"the first order didn't come to season {_season}, {f.Lists[_list].Mask} ({PlannerAim.Says}, {_has[_season][_list].Count} expected): no more of them sent"); Refused(f, now); break; }
                    if (now > _askAt) { _askAt = now + Again; PlannerAim.Open(_season, _list); } break;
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
            case PlannerRule.Do.Add: { int no = ClubAsk.Record(who).No; if (no < 0) throw new InvalidOperationException("the player has no number"); Send(Add, Of((Value, TypedValue.Create(no))), $"a player added to {at}"); break; }
        }
    }
    private static TypedValue Of(params (uint Key, TypedValue Value)[] all) { var r = new DynamicReference(); foreach (var (k, v) in all) r.Add(k, v); return Fm.AsTyped(r); }

    private static void Checked(PlanFacts f, float now)
    {
        var said = PlannerRead.Said = PlannerRule.Beyond(PlannerRead.Said, _want, PlannerRead.Cut); _has = PlannerRule.Copy(said); if (_want == null && _asked) { bool none = _start != null && PlannerRule.Same(said, _start); if (none && _looks++ < 1) { Go(At.Check, now, 0.4f); _came = PlannerRead.Came; PlannerRead.Again("plans"); return; } _looks = 0; if (none && Was.Count > 0) Was.Pop(); Stop(); f.Plans = PlannerRule.Copy(said); Say(none ? "Your assistant changed nothing" : ""); return; }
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
