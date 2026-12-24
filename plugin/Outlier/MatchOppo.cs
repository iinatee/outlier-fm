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

// Opposition Instructions while a match is on (drawing 6; MatchTool says how such a page stands over FM's). MatchOppoPlan says what goes where,
// OppoRule what is said; here is what FM is asked, and what is pressed on its page behind:
//
//  * one of the four fields of a player: FM's own list of that cell of its table opens there. The table, out of sight as it is, is moved under the
//    field first and back once the list is closed.
//  * "Do it" beside a piece of advice: FM shows one at a time, so its arrows are pressed until it is the one that is wanted, and then its Apply Advice.
//  * "Do all" and "Clear all instructions": FM's Apply All Advice and Clear Instructions.
//
// What is set is read in two ways, and whichever changes last counts (0.21.5; until 0.21.4 each value was asked for once and held open for the whole match,
// so a choice FM had taken still said "Not set"): in rounds, let go in between, and from the fields of FM's own table, which goes on under ours (Cells).
// [Views] OppositionPage. Log: "matchoppo:".
internal sealed class MatchOppo : MatchTool
{
    internal MatchOppo() : base("matchoppo", "OppositionPage", "MatchOppositionInstructionsTool") { }

    // A list of FM's as it comes again and again: what is asked of its rows is asked beside what is shown, and taken over once it is in
    private sealed class Listing<T>
    {
        private readonly Func<ClubAsk, ClubAsk, TypedValue, T> _one; private readonly Action<List<T>> _in; private readonly bool _some; private ClubAsk _is, _next, _once; private List<T> _coming; private float _sent = -100, _empty = -1; public List<TypedValue> Rows = new(); private List<TypedValue> _rows, _wait; private ClubAsk.Place _at;
        // one: is asked of a row, first what stays open, then what is let go as soon as it is in (FM gives a figure that is held open as it was). some: there is
        // always somebody in it, so FM giving nothing is FM filling it again
        public Listing(Func<ClubAsk, ClubAsk, TypedValue, T> one, Action<List<T>> taken, bool some) { _one = one; _in = taken; _some = some; }
        public void Come(List<TypedValue> l, ClubAsk.Place at)
        {
            if (l.Count == 0 && _some) return;
            // the same ones again: what was asked of them still tells of every change
            if (l.Count > 0 && _empty < 0 && MatchNow.Same(l, _wait ?? _rows)) return;
            _empty = l.Count == 0 ? Time.realtimeSinceStartup : -1; _wait = l.Count == 0 ? null : l; _at = at;                                                  // it may be empty for a moment only
        }
        public void Tick(float now, long until, float empty)
        {
            _is?.Pump(until); if (_empty >= 0 && now - _empty > empty) { _empty = -1; End(); _rows = null; Rows = new(); _in(new()); return; }
            // twice a second at the most, however often FM gives it
            if (_wait != null && now - _sent > 0.5f) { _next?.End(); _once?.End(); _sent = now; _next = new ClubAsk("matchoppo") { At = _at, Stays = true }; _once = new ClubAsk("matchoppo") { At = _at, Stays = true }; _rows = _wait; _wait = null; _coming = _rows.Select(row => _one(_next, _once, row)).ToList(); }
            if (_next == null) return; _next.Pump(until); _once.Pump(until); if (!_next.Empty || !_once.Empty || !(_next.AllIn && _once.AllIn) && now - _sent < 0.6f) return;
            _once.End(); _once = null; _is?.End(); _is = _next; _next = null; Rows = _rows; var l = _coming; _coming = null; _in(l);
        }
        public void End() { _is?.End(); _next?.End(); _once?.End(); _is = _next = _once = null; _wait = null; }
    }

    // What is known of one match's instructions; it stays while the page comes and goes
    private sealed class State
    {
        public MatchNow.Match M; public readonly OppoFacts F = new(); public TypedValue Tactic, Team; public readonly ClubAsk A = new("matchoppo") { Stays = true }; public ClubAsk.Place At;
        public Listing<OppoMan> Men; public Listing<OppoTip> Tips; public ClubAsk Theirs; public readonly ClubAsk[] Best = new ClubAsk[3];
        public Pulse Rows, Sets; public readonly OppoCells Cells = new();                                                                             // Rows: who is in FM's list; Sets: what is set for each
        public OppoTip Now = new(); public bool One; public int OneAt, NowN, TipsN, Count = -1; public List<OppoTip> Order = new();      // Now: the piece of advice FM's page shows; Order: FM's list as it is
        public int Sides = -1; public float MovedAt, From = Time.realtimeSinceStartup; public int Moves;                                             // when a value last changed, and how often
        public void End() { A.End(); Rows?.End(); Sets?.End(); Men?.End(); Tips?.End(); Theirs?.End(); foreach (var b in Best) b?.End(); }
    }
    private State _s; private object _for;

    protected override string[] Parts => MatchOppoPlan.Parts;
    protected override (float W, float H) Least => (MatchOppoPlan.MinW, MatchOppoPlan.NeedH);
    protected override bool Known => _s is { F: { Known: true, Listed: true } };
    protected override Bx Draw(string part, float w, float h) => MatchOppoPlan.Part(_s?.F ?? new OppoFacts(), part, w, h);
    protected override void Forget() { _s?.End(); _s = null; }
    protected override void Left() { Closed(); _job = null; _fails = 0; _table = null; _fields.Clear(); _s?.Cells.Away(); }

    // FM's page is the element round both of its tabs, without the bar at the foot
    protected override VisualElement Content(VisualElement panel) => Round(panel.Q("lineup", (string)null), panel, "content") ?? Round(panel.Q("tab-buttons", (string)null), panel, "content");
    private static VisualElement Round(VisualElement e, VisualElement panel, string name) { for (var a = e; a != null && a.Pointer != panel.Pointer; a = a.hierarchy.parent) if (a.name == name) return a; return null; }

    // ---- what FM is asked ----------------------------------------------------------------------------------------------------------------------------------

    private static TypedValue Behind(VisualElement e, string name) { try { return Fm.Context(e, name, out _, true) is { } t && t.Get() != null ? t : null; } catch { return null; } }

    protected override bool Begin(MatchNow.Match m, float now)
    {
        // the same match and the same tactic behind the page: what is known of it still holds
        if (_s != null && _s.M == m) { if (ReferenceEquals(_for, P) || Behind(P.Cover, "tactic") is not { } same) return true; _for = P; if (same.Equals(_s.Tactic)) return true; }
        _s?.End(); _s = null; if (P.Cover == null || Behind(P.Cover, "tactic") is not { } tactic) return false;
        var s = new State { M = m, Tactic = Fm.Rewrap(tactic) }; if (s.Tactic == null) return false; var f = s.F; var a = s.A; var t = s.Tactic;
        f.Match = m.F; f.Home = !m.F.OursHome; s.At = a.At = ClubAsk.PlaceOf(null, m.Ours, null, null, null, ("match", m.V), ("tactic", t));
        s.Men = new((q, once, row) => One(s, q, once, row), l => Men(s, l), true); s.Tips = new((q, once, row) => Tip(q, row), l => Tips(s, l), false);
        s.Rows = new Pulse(Part, "their list", 2f, s.At); s.Rows.List(t, "NextOppositionInstructions.OppositionPredictedLineupInstructions", l => s.Men.Come(l, s.At)); Options(s, a, t);
        a.List(t, "AllOppositionInstructionSuggestions", l => { if (l.Count == 0 && s.Count > 0) return; s.One = false; s.Tips.Come(l, s.At); }, false);
        a.Num(t, "SuggestionCount", n => { s.Count = (int)n; if (n == 0) s.Tips.Come(new(), s.At); }, false);
        // the one on FM's page: its sentence and who it is about come one after the other
        a.Sentence(t, "CurrentOppositionInstructionSuggestion.FeedbackString", x => { s.Now.Said = NowRule.Plain(x); s.NowN++; }, false); a.Ask(t, "CurrentOppositionInstructionSuggestion.Player", v => { s.Now.Rec = ClubAsk.Record(v).No; s.NowN++; }, false);
        a.Ask(t, "CanRevert", v => { bool on = ClubAsk.Yes(v); if (on == f.Waits) return; f.Waits = on; s.MovedAt = Time.realtimeSinceStartup; }, false);
        a.Text(m.Ours, "AssistantManagerOrBestCoach.Name", x => { f.Adviser = NowRule.Plain(x); Mark("tips"); }, false);
        a.Ask(t, "NextOppositionInstructions.Team", v => Best(s, Fm.Rewrap(v)), false);
        f.Stage = m.Stage.F; _s = s; _for = P; return true;
    }

    // FM's choices for each field: what each of its numbers is called
    private void Options(State s, ClubAsk a, TypedValue tactic)
    {
        for (int i = 0; i < OppoRule.Kinds.Length; i++)
        {
            int k = i; a.List(tactic, OppoRule.Kinds[k].Path + "Options", l =>
            {
                foreach (var one in l)
                {
                    string word = ""; int at = -1; void In() { if (word == "" || at < 0) return; if (s.F.Called.TryAdd((k, at), word)) Soon("now", "bench"); else s.F.Called[(k, at)] = word; }
                    a.Text(one, "DisplayValue", x => { word = NowRule.Plain(x); In(); }, false); a.Num(one, "PropertyValue", n => { at = (int)n; In(); }, false);
                }
            }, false);
        }
    }

    // One of theirs in FM's table: TacticsOppositionSpecificInstructionsReference
    private OppoMan One(State s, ClubAsk a, ClubAsk once, TypedValue row)
    {
        var m = new OppoMan(); a.Ask(row, "Player", v => m.Rec = ClubAsk.Record(v).No); a.Named(row, "Player", m.P); a.Text(row, "Player.ShirtName", x => m.Shirt = x, false); a.Num(row, "Player.SquadNumber", x => m.No = (int)x, false);
        a.Ask(row, "Position", v => { double n = ClubAsk.Number(v); m.Pos = double.IsNaN(n) ? Spots.Mask(ClubAsk.Str(v)) : (int)n; }, false);
        for (int i = 0; i < OppoRule.Kinds.Length; i++)
        {
            int k = i; string path = OppoRule.Kinds[k].Path, word = ""; int at = -1; void In() { if (word != "" && at > 0) s.F.Called.TryAdd((k, at), word); }
            once.Num(row, path, x => { at = (int)x; m.Hear(k, at); In(); }); once.Text(row, path + "String", x => { word = NowRule.Plain(x); In(); });
        }
        return m;
    }
    // What is set for each, round after round
    private void Sets(State s, List<OppoMan> l)
    {
        s.Sets?.End(); var p = s.Sets = new Pulse(Part, "what is set", 2f, s.At); var rows = s.Men.Rows;
        for (int i = 0; i < l.Count && i < rows.Count; i++) for (int j = 0; j < OppoRule.Kinds.Length; j++) { var m = l[i]; int k = j; p.Num(rows[i], OppoRule.Kinds[k].Path, x => { int was = m.Set[k]; if (m.Hear(k, (int)x)) Moved(s, m, k, was, "row"); }); }
    }
    private void Moved(State s, OppoMan m, int kind, int was, string by)
    {
        s.MovedAt = Time.realtimeSinceStartup; if (!s.F.Men.Contains(m)) return; s.Moves++; foreach (var t in s.F.Tips) if (t.Did && t.Man is { Any: false }) t.Did = false;
        if (_told++ < 60) Out.Line($"{Part}: number {m.No}, {OppoRule.Kinds[kind].Column}: {was} > {m.Set[kind]} by FM's {by}"); Soon("pitch", m.On ? "now" : "bench", "tips", "band");
    }
    private int _told;
    private static OppoTip Tip(ClubAsk a, TypedValue row)
    {
        var t = new OppoTip(); a.Sentence(row, "FeedbackString", x => t.Said = NowRule.Plain(x)); a.Ask(row, "Player", v => t.Rec = ClubAsk.Record(v).No); a.Named(row, "Player", t.P); a.Ask(row, "IsDisabled", v => t.Off = ClubAsk.Yes(v), false); a.Num(row, "FeedbackType", x => t.Kind = (int)x, false); return t;
    }

    private void Men(State s, List<OppoMan> l)
    {
        var f = s.F;                                                         // what is asked for beside has not come yet: as it was
        foreach (var m in l) if (f.Men.Find(x => x.Rec >= 0 && x.Rec == m.Rec) is { } was) { if (m.Shirt == "") m.Shirt = was.Shirt; if (m.No < 0) m.No = was.No; m.After(was); }
        f.Men.Clear(); f.Men.AddRange(l); f.Listed = true; Sets(s, l); _look = 0; s.Moves++; s.MovedAt = Time.realtimeSinceStartup; People(s, true);
    }
    private void People(State s, bool soon) { var f = s.F; OppoRule.Match(f); f.Known = f.On.Count() >= 7; if (soon) Soon(Parts); else Mark(Parts); }

    private int _kinds;
    private void Tips(State s, List<OppoTip> l)
    {
        var f = s.F; l.RemoveAll(t => t.Said == ""); s.Order = l; s.TipsN++; OppoRule.Match(f); OppoRule.Merge(f.Tips, l); OppoRule.Match(f); f.Told = true; Soon("tips");
        // FM's numbers for the kinds of advice, to be known for a later version
        if (_kinds++ < 3) Note($"advice: {l.Count}, kinds {string.Join(",", l.Select(t => t.Kind))}, off {l.Count(t => t.Off)}, letters {string.Join(",", l.Select(t => t.Said.Length))}, said shorter {l.Count(t => t.Man == null && f.Men.Find(m => m.Rec == t.Rec) is { } m && OppoRule.Short(t.Said, m.Says) != t.Said || t.Man != null && OppoRule.Short(t.Said, t.Man.Says) != t.Said)}");
    }

    // The best of theirs this season, three of each
    private void Best(State s, TypedValue team)
    {
        if (team == null || s.Team != null && team.Equals(s.Team)) return; s.Team = team; var f = s.F; s.Theirs?.End(); foreach (var b in s.Best) b?.End(); var a = s.Theirs = new ClubAsk(Part) { At = ClubAsk.PlaceOf(null, team, null, null, null, ("number", TypedValue.Create(3))), Stays = true };
        for (int i = 0; i < OppoRule.Bests.Length; i++)
        {
            int k = i; a.List(team, OppoRule.Bests[k].Path, l =>
            {
                s.Best[k]?.End(); var q = s.Best[k] = new ClubAsk(Part) { At = a.At, Stays = true }; int n = Math.Min(3, l.Count); var who = new string[n]; var of = new string[n]; f.BestIn[k] = n == 0; if (n == 0) { f.Best[k].Clear(); Mark("band"); }
                void In() { if (who.Any(x => x == null) || of.Any(x => x == null)) return; f.Best[k].Clear(); for (int j = 0; j < n; j++) f.Best[k].Add((who[j], of[j])); f.BestIn[k] = true; Mark("band"); }
                for (int j = 0; j < n; j++) { int at = j; q.Text(l[j], "Player.ShirtName", x => { who[at] = x; In(); }, false); q.Text(l[j], "StatValue", x => { of[at] = NowRule.Plain(x); In(); }, false); }
            }, false);
        }
    }

    protected override void Read(MatchNow.Match m, float now, long until)
    {
        var s = _s; var f = s.F; s.A.Pump(until); s.Theirs?.Pump(until); foreach (var b in s.Best) b?.Pump(until); f.Home = !m.F.OursHome; s.Rows.Tick(now, until, m, true); s.Sets?.Tick(now, until, m, true); s.Men.Tick(now, until, 0.6f); s.Tips.Tick(now, until, f.Told ? 0.3f : 1f);
        // FM doesn't give its list of advice: then the one piece on its page, whichever that is
        if (s.Order.Count == 0 && s.Count > 0 && s.Now.Said != "" && now - s.From > 3 || s.One && s.NowN != s.OneAt) { s.One = true; s.OneAt = s.NowN; f.Tips.RemoveAll(t => !t.Done); Tips(s, new() { new OppoTip { Said = s.Now.Said, Rec = s.Now.Rec } }); }
        int sides = 0; for (int i = 0; i < 2; i++) { var q = m.Of(i == 0); sides = sides * 31 + (q.Pitch?.Version ?? 0); sides = sides * 31 + (q.Squad?.Version ?? 0); }
        if (sides != s.Sides) { s.Sides = sides; if (f.Listed) People(s, false); }          // as often as a figure of theirs changes: each part in its turn
        // what is set while nothing waits is what a change is counted from. FM says "waits" a moment after the value itself
        if (!f.Waits && f.Listed && s.MovedAt > 0 && now - s.MovedAt > 0.7f) { s.MovedAt = 0; f.Still = OppoRule.Now(f); }
        Mirror(s, now); var (count, who) = OppoRule.Waiting(f); Say(count, who); Front(now); Do(s, now); Choosing(s, now);
    }

    // FM's page may stand on its other tab, "All positions": its table of players is made only once its own is shown
    private float _front;
    private void Front(float now)
    {
        if (now < _front || now - P.From < 0.8f || P.Cover?.panel == null) return; _front = now + 0.5f; if (P.Cover.Q("lineup", (string)null) is { } one && one.resolvedStyle.display != DisplayStyle.None) return;
        if (Button(P.Cover.Q("Lineup", (string)null)) is { } tab) { Note("FM's page stood on All positions: turned back"); tab.SimulateButtonClick(false); }
    }

    // ---- what is pressed ---------------------------------------------------------------------------------------------------------------------------------------

    // Kind: one piece of advice, all of it, or everything cleared. Step 0: to be pressed, 1: an arrow was, 9: pressed, and what FM makes of it awaited
    private sealed class Job { public string Kind; public OppoTip Tip; public int Step, Frame, Heard, Turns, Moves, Lists; public int[] Was; public float From; public bool Waits; }
    private Job _job; private int _fails;

    protected override void Pressed(string what, string[] q)
    {
        if (_s is not { } s) return; var f = s.F; int N(int i) => i < q.Length && int.TryParse(q[i], out int x) ? x : -1; float now = Time.realtimeSinceStartup;
        switch (q[0])
        {
            case "set": if (N(1) is >= 0 and var i && i < f.Men.Count && N(2) is >= 0 and < 4 and var k) { Closed(); _open = new Choice { Man = f.Men[i], Kind = k, From = now, Asked = Time.frameCount }; } break;
            case "tip": if (_job == null && N(1) is >= 0 and var t && t < f.Tips.Count) _job = new Job { Kind = "tip", Tip = f.Tips[t], From = now }; break;
            case "tips": case "clear": _job ??= new Job { Kind = q[0], From = now }; break;
        }
    }

    private void Failed(string why) { Note(why); _job = null; Closed(); if (++_fails >= 2) Give("two presses FM didn't take"); }

    private void Do(State s, float now)
    {
        if (_job is not { } j) return; var f = s.F; string who = j.Tip == null ? "" : " for " + j.Tip.Rec;
        void Done(string say) { Note($"{j.Kind}{who}: {say}, {(now - j.From) * 1000:0} ms"); _job = null; _fails = 0; Soon("tips"); }
        void Press(SIButton b, int step) { j.Step = step; j.Frame = Time.frameCount; j.Heard = s.NowN; j.Moves = s.Moves; j.Lists = s.TipsN; j.Was = (int[])j.Tip?.Man?.Set.Clone(); j.Waits = f.Waits; j.From = now; b.SimulateButtonClick(false); }
        if (j.Step == 9)
        {
            bool moved = j.Kind == "tip" ? s.TipsN != j.Lists || j.Tip.Man is { } he && (j.Was == null || !he.Set.SequenceEqual(j.Was)) : s.Moves != j.Moves || j.Kind == "tips" && s.TipsN != j.Lists; float since = now - j.From;
            // FM says that changes wait now: it has taken it, whether or not we have been told of the value yet
            bool took = f.Waits && !j.Waits; if (took && !moved && since < 1.2f) return; moved |= took;
            if (!moved && since < 1.8f || moved && since < 0.25f) return;
            if (j.Kind == "tip") { if (j.Tip.Man is { Any: true } || took) { j.Tip.Did = true; Done(moved ? $"taken, FM's list {(s.TipsN != j.Lists ? "came again" : "stayed")}" : "was set already"); } else if (moved) Done("FM took it, and nothing is set for him"); else Failed($"tip{who}: FM's Apply Advice changed nothing"); }
            else if (j.Kind == "tips") { bool any = false; foreach (var t in f.Tips) if (t.Man is { Any: true }) { t.Did = true; any = true; } if (any || moved) Done(moved ? "taken" : "was set already"); else Failed("tips: FM's Apply All Advice changed nothing"); }
            else { foreach (var t in f.Tips) t.Did = false; Done(f.Men.Exists(m => m.Any) ? "FM still has some set" : "nothing is set"); }
            return;
        }
        if (now - j.From > 1.8f) { Failed($"{j.Kind}{who}: FM has no button for it now (step {j.Step}, turned {j.Turns})"); return; }
        SIButton Of(string name) => P.Cover?.Q(name, (string)null) is { } e ? e.TryCast<SIButton>() is { } b ? b.enabledInHierarchy ? b : null : Button(e) : null;
        switch (j.Kind)
        {
            // it stands beside the tabs on Outlier's page (tactics.py opposition), under the table on FM's
            case "clear": if (Of("ClearInstructions") is { } clear) Press(clear, 9); return;
            case "tips": if (Of("ApplyAllAdviceButton") is { } all) Press(all, 9); return;
        }
        // both things FM says of the next one have come, or it has had the time for them
        if (j.Step == 1 && (s.NowN == j.Heard || s.NowN < j.Heard + 2 && now - j.From < 0.15f || Time.frameCount < j.Frame + 2)) return;
        if (s.Now.Said != "" && OppoRule.Same(s.Now, j.Tip)) { if (Of("ApplyAdviceButton") is { } go) Press(go, 9); return; }
        int to = s.Order.FindIndex(t => OppoRule.Same(t, j.Tip)), at = s.Order.FindIndex(t => OppoRule.Same(t, s.Now)); if (to < 0 || ++j.Turns > s.Order.Count + 2) { Failed($"tip{who}: {(to < 0 ? "not in FM's list now" : "not found by turning FM's pages")}"); return; }
        var next = Of("NextAdviceButton"); var back = Of("PreviousAdviceButton"); if ((at >= 0 && to < at ? back ?? next : next ?? back) is { } turn) Press(turn, 1); else j.Turns--;
    }

    // ---- FM's own list of a field, opened where ours is ----------------------------------------------------------------------------------------------------------

    private sealed class Choice { public OppoMan Man; public int Kind, Asked, Moved = -1; public bool Open; public float From; public SIDropdown Menu; public StreamedTable Table; }
    private Choice _open;
    private void Closed() { if (_open is not { } c) return; _open = null; _look = 0; _shut = Time.realtimeSinceStartup; try { if (c.Table?.panel != null) c.Table.style.translate = StyleKeyword.Null; } catch { } }

    private void Choosing(State s, float now)
    {
        if (_open is not { } c) return;
        if (c.Open) { if (now - c.From > 0.3f && (c.Menu.panel == null || !c.Menu.IsOpen)) Closed(); return; }
        if (c.Moved >= 0)
        {
            if (c.Menu.panel == null) { Closed(); return; }
            if (Time.frameCount > c.Moved + 1) { c.Menu.ShowDropdown(); c.Open = true; c.From = now; _fails = 0; }
            return;
        }
        if (Time.frameCount < c.Asked + 2) return;                           // the table may just have been put back from another field
        // the row of him now: FM's table may have come again since
        if (s.F.Men.IndexOf(c.Man) is var i && i < 0 && (i = s.F.Men.FindIndex(m => m.Rec >= 0 && m.Rec == c.Man.Rec)) < 0) { Closed(); return; }
        c.Table ??= Table(); c.Menu = c.Table == null ? null : Menu(s, c.Table, i, c.Kind);
        if (c.Menu == null || MatchOppoPlan.FieldAt(s.F, s.F.Men[i], c.Kind, P.Wide, P.High) is not { } at) { if (now - c.From > 1.2f) Failed($"no list of FM's for {OppoRule.Kinds[c.Kind].Column} in row {i + 1}"); return; }
        // FM opens a list under the lower left corner of what it belongs to
        var o = P.Host.worldBound; var b = c.Menu.worldBound; float k = P.K; c.Table.style.translate = new StyleTranslate(new Translate(o.x + at.X * k - b.x, o.y + (at.Y + at.H) * k - b.yMax)); c.Moved = Time.frameCount;
    }

    private StreamedTable Table() => P.Cover?.Q("table-block", (string)null) is { } block ? First(block, e => e.TryCast<StreamedTable>() != null && e.areAncestorsAndSelfDisplayed)?.TryCast<StreamedTable>() : null;

    // The list in this column of FM's row for the one who is i-th in what it was given
    private static SIDropdown Menu(State s, StreamedTable t, int i, int kind)
    {
        if (t.ListElement is not { } list || t.SourceData?.TryCast<Il2CppSystem.Collections.IList>() is not { } from) return null; int n = Fm.N(from), at = -1, same = 0; if (n == 0) return null;
        if (i < s.Men.Rows.Count) for (int k = 0; k < n; k++) try { if (Fm.AsTyped(from[k]) is { } v && v.Equals(s.Men.Rows[i])) { at = k; same++; } } catch { }
        if (same != 1) { if (n != s.Men.Rows.Count) return null; at = i; }
        int view = t.ViewIndexOfSourceIndex(at); if (view < 0) return null; VisualElement row = null; int seen = list.GetVisibleCount();
        for (int k = 0; k < seen && row == null; k++) if (list.GetVisibleItem(k) is { } e && e.Index == view) row = e.Content;
        if (row == null) { list.EnsureRowVisible(view); return null; }
        return Four(t, row)?[kind];
    }
    // The four lists in a row of FM's table, by OppoRule.Kinds; which of them stands where: as FM's columns do
    private static SIDropdown[] Four(StreamedTable t, VisualElement row)
    {
        var l = new List<SIDropdown>(); All(row, l, 0); if (l.Count < 4) return null; l = l.OrderBy(d => d.worldBound.x).ToList();
        var cols = t.m_columns; var order = new List<int>(); for (int k = 0; cols != null && k < cols.Count; k++) { string id = cols[k]?.ColumnID ?? ""; int which = Array.FindIndex(OppoRule.Kinds, x => x.Column == id); if (which >= 0) order.Add(which); }
        var o = new SIDropdown[4]; for (int k = 0; k < 4; k++) o[k] = l[l.Count - 4 + (order.Count == 4 ? order.IndexOf(k) : k)]; return o;
    }

    // What the fields of FM's own table hold: the choice as soon as it is made, and whatever FM puts there after Undo, Cancel or its advice
    private StreamedTable _table; private float _look, _lookAll, _shut = -100; private readonly Dictionary<IntPtr, SIDropdown[]> _fields = new(); private readonly Dictionary<int, int> _byView = new(); private bool _checked;
    private void Mirror(State s, float now)
    {
        if (now < _look || P.Cover?.panel == null || !s.F.Listed) return; _look = now + 0.2f;
        if (_table?.panel == null) { _table = Table(); _fields.Clear(); _byView.Clear(); _lookAll = 0; } if (_table is not { ListElement: { } list } t) return;
        if (now >= _lookAll)
        {
            // whom each row of FM's is about
            _lookAll = now + 1; _byView.Clear(); if (t.SourceData?.TryCast<Il2CppSystem.Collections.IList>() is not { } from) return; int n = Fm.N(from); var rows = s.Men.Rows; if (rows.Count != s.F.Men.Count) return;
            for (int k = 0; k < n; k++) if (Fm.AsTyped(from[k]) is { } v) { int i = k < rows.Count && v.Equals(rows[k]) ? k : rows.FindIndex(x => v.Equals(x)); if (i >= 0 && t.ViewIndexOfSourceIndex(k) is >= 0 and var view) _byView[view] = i; }
        }
        int seen = list.GetVisibleCount(), read = 0; bool first = !_checked, calm = !s.F.Waits && _open == null && _job == null && now - _shut > 2;
        for (int q = 0; q < seen; q++)
        {
            if (list.GetVisibleItem(q) is not { Content: { panel: not null } row } e || !_byView.TryGetValue(e.Index, out int i) || i >= s.F.Men.Count) continue;
            if (!_fields.TryGetValue(row.Pointer, out var four) || four.Any(d => d.panel == null)) { four = Four(t, row); if (four == null) continue; _fields[row.Pointer] = four; }
            var m = s.F.Men[i]; var v = new int[4]; for (int k = 0; k < 4; k++) v[k] = four[k].SelectedValue is { } x && ClubAsk.Number(x) is var d && !double.IsNaN(d) ? (int)d : -1;
            if (m.Rec < 0 || !s.Cells.Settled(row.Pointer.ToInt64(), m.Rec, v)) continue; read++;
            for (int k = 0; k < 4; k++) { int was = m.Set[k]; if (s.Cells.Heard(m, k, v[k], calm)) Moved(s, m, k, was, "field"); }
        }
        if (first && read > 0) { _checked = true; Note($"FM's fields: {read} rows read, {s.Cells}; choices {string.Join(", ", s.F.Called.OrderBy(x => x.Key).Select(x => $"{x.Key.Kind}/{x.Key.Value} {x.Value}"))}"); }
    }
    private static void All(VisualElement e, List<SIDropdown> into, int deep) { if (e == null || deep > 20) return; if (e.TryCast<SIDropdown>() is { } d) { into.Add(d); return; } for (int i = 0; i < e.hierarchy.childCount; i++) All(e.hierarchy[i], into, deep + 1); }
}
