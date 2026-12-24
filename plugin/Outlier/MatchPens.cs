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

// Penalties while a match is on (drawing 5; MatchTool says how such a page stands over FM's). MatchPensPlan says what goes where, PenRule what is
// said; here is what FM is asked, and what is pressed on its page behind:
//
//  * "+", or a player dragged to the list: he is chosen in FM's table of players, and its "Add to penalty takers" pressed once FM offers it.
//  * up, down, off, or a taker dragged to another place: the arrows and the cross of his row in FM's list, one press at a time; the next one only
//    when FM's list has changed.
//  * the three rules: FM's own switches.
// [Views] PenaltiesPage. Log: "matchpens:".
internal sealed class MatchPens : MatchTool
{
    internal MatchPens() : base("matchpens", "PenaltiesPage", "MatchPenaltiesTool") { }

    private sealed class Said { public readonly NowSaid N = new(); public int Slot = -1; public PenSkill At = new(); }

    // What is known of one match's takers; it stays while the page comes and goes
    private sealed class State
    {
        public MatchNow.Match M; public readonly PenFacts F = new(); public TypedValue Tactic, Set; public Pulse Now; public ClubAsk.Place At;
        public MatchNow.Feed<Said> Men; public int Squad = -1, MenAt = -1, Pitch = -1; public float ReadAt, LookAt;
        // FM's list of takers: asked about beside the one that is shown, which goes once the new one is in
        public ClubAsk Listed, Coming; public List<PenTaker> Next; public float SentAt, EmptyAt = -1; public int Lists;       // Lists: how many have been taken in
        public void End() { Now?.End(); Men?.End(); Listed?.End(); Coming?.End(); }
    }
    private State _s; private object _for;

    protected override string[] Parts => MatchPensPlan.Parts;
    protected override (float W, float H) Least => (MatchPensPlan.MinW, MatchPensPlan.NeedH);
    protected override bool Known => _s is { F: { Known: true, Listed: true } };
    protected override Bx Draw(string part, float w, float h) => MatchPensPlan.Part(_s?.F ?? new PenFacts(), part, w, h);
    protected override void Forget() { _s?.End(); _s = null; }
    protected override void Left() { _do?.A.End(); _do = null; _then.Clear(); _fails = 0; }

    protected override VisualElement Content(VisualElement panel) => panel.Q("SetPiecePenaltyTakersListSwitch", (string)null) is { } list ? Round(list, panel) : null;
    // the nearest one of that name round the list: what FM opens may have another further out, with the bar in it
    private static VisualElement Round(VisualElement e, VisualElement panel) { for (var a = e; a != null && a.Pointer != panel.Pointer; a = a.hierarchy.parent) if (a.name == "Content") return a; return null; }

    // ---- what FM is asked ----------------------------------------------------------------------------------------------------------------------------------

    private static TypedValue Behind(VisualElement e, string name) { try { return Fm.Context(e, name, out _, true) is { } t && t.Get() != null ? t : null; } catch { return null; } }

    protected override bool Begin(MatchNow.Match m, float now)
    {
        // the same match and the same tactic behind the page: what is known of it still holds
        if (_s != null && _s.M == m) { if (ReferenceEquals(_for, P) || Behind(P.Cover, "tactic") is not { } same) return true; _for = P; if (same.Equals(_s.Tactic)) return true; }
        _s?.End(); _s = null; if (P.Cover == null || Behind(P.Cover, "tactic") is not { } tactic || Behind(P.Cover, "setpiece") is not { } set) return false;
        var s = new State { M = m, Tactic = Fm.Rewrap(tactic), Set = Fm.Rewrap(set) }; if (s.Tactic == null || s.Set == null) return false;
        var f = s.F; f.Match = m.F; f.Home = m.F.OursHome; s.At = ClubAsk.PlaceOf(null, m.Ours, null, null, null, ("match", m.V), ("tactic", s.Tactic), ("setpiece", s.Set));
        // in rounds, and at once after a press: FM's list was asked for once in 0.20, and no change of it was ever heard of
        var u = s.Now = new Pulse(Part, "FM's list", 2f, s.At);
        for (int i = 0; i < 3; i++) { int k = i; u.Yes(s.Set, PenRule.RulePaths[k], on => { if (f.Rules[k] == on) return; f.Rules[k] = on; Soon("rules"); }); }
        s.Men = new("your takers", 4f, () => s.At, One);
        u.List(s.Set, "SetPiecePenaltyTakersList", l =>
        {
            s.Coming?.End(); s.Coming = null; s.Next = null; s.SentAt = Time.realtimeSinceStartup; s.EmptyAt = l.Count == 0 ? s.SentAt : -1; if (l.Count == 0) return;       // it may be empty for a moment only
            s.Coming = new ClubAsk(Part) { At = s.At, Stays = true }; s.Next = l.Select(row => Taker(s.Coming, row)).ToList();
        });
        f.Stage = m.Stage.F; _s = s; _for = P; return true;
    }

    // One of yours: MatchPlayerReference. How he is from the spot is asked once
    private static Said One(ClubAsk a, Pulse u, TypedValue row)
    {
        var q = new Said(); var n = q.N; n.Row = row;
        a.Num(row, "SquadNumber", x => n.No = (int)x); u.Num(row, "PlayerTeamSelectionIndex", x => q.Slot = (int)x); u.Num(row, "Condition", x => n.Fit = x); u.Yes(row, "RedCardedInMatch", v => n.Red = v);
        u.Text(row, "BodyLanguage.InteractionBodyLanguageString", x => n.Mood = NowRule.Plain(x)); u.Num(row, "BodyLanguage.InteractionBodyLanguageLevel", x => n.MoodLevel = x);
        Skill(a, row, "Person", q.At); return q;
    }
    private static void Skill(ClubAsk a, TypedValue row, string who, PenSkill at)
    {
        a.Num(row, who + ".AttributePenaltyTaking.AttributeMinValue", x => at.Taking = x); a.Num(row, who + ".AttributeComposure.AttributeMinValue", x => at.Calm = x);
        a.Num(row, who + ".SeasonStatsCombinedRow.PenaltiesScored", x => at.Scored = x, false); a.Num(row, who + ".SeasonStatsCombinedRow.Penalties", x => at.Taken = x, false);
    }
    private static PenTaker Taker(ClubAsk a, TypedValue row)
    {
        var t = new PenTaker(); a.Ask(row, "Player", v => t.Rec = ClubAsk.Record(v).No); a.Named(row, "Player", t.P); a.Text(row, "Player.ShirtName", x => t.Shirt = x, false); a.Num(row, "Player.SquadNumber", x => t.No = (int)x);
        Skill(a, row, "Player", t.At); return t;
    }

    protected override void Read(MatchNow.Match m, float now, long until)
    {
        var s = _s; var f = s.F; s.Now.Tick(now, until, m, true); s.Listed?.Pump(until); f.Home = m.F.OursHome; List(s, now, until);
        var squad = m.Of(f.Home).Squad;
        if (squad.Version != s.Squad) { s.Squad = squad.Version; var l = squad.Rows.Select(q => q.Row as TypedValue).Where(v => v != null).ToList(); if (l.Count > 0) s.Men.Come(l); s.MenAt = -1; }
        s.Men.Tick(now, until, m, true); int pitch = m.Of(true).Pitch.Version + m.Of(false).Pitch.Version; if (pitch != s.Pitch) { s.Pitch = pitch; s.MenAt = -1; }
        if (s.Men.Version != s.MenAt && now >= s.ReadAt) { s.ReadAt = now + 0.15f; s.MenAt = s.Men.Version; People(s); }
        if (now >= s.LookAt) { s.LookAt = now + 0.4f; bool quick = f.Takers.Count == 0 && P.Cover?.Q("QuickPickButton", (string)null) is { } q && q.areAncestorsAndSelfDisplayed && Button(q) != null; if (quick != f.Quick) { f.Quick = quick; Soon("band"); } }
        Do(s, now);
    }

    private void List(State s, float now, long until)
    {
        var f = s.F;
        if (s.EmptyAt >= 0 && now - s.EmptyAt > (f.Listed ? 0.12f : 0.6f)) { s.EmptyAt = -1; f.Takers.Clear(); s.Listed?.End(); s.Listed = null; In(); return; }
        if (s.Coming == null) return;
        s.Coming.Pump(until); if (!s.Coming.Empty || !s.Coming.AllIn && now - s.SentAt < 0.6f) return;
        // what is asked for beside has not come yet: as it was
        foreach (var t in s.Next) if (f.Takers.Find(x => x.Rec >= 0 ? x.Rec == t.Rec : x.No > 0 && x.No == t.No) is { } was) { if (t.No < 0) t.No = was.No; if (t.Shirt == "") t.Shirt = was.Shirt; t.At.Fill(was.At); }
        s.Listed?.End(); s.Listed = s.Coming; s.Coming = null; f.Takers.Clear(); f.Takers.AddRange(s.Next.Where(t => t.Rec >= 0 || t.No > 0 || t.P.Is)); s.Next = null; In();
        void In() { f.Listed = true; s.Lists++; PenRule.Match(f); Soon("takers", "band", "men"); }
    }

    private void People(State s)
    {
        var m = s.M; var f = s.F; var side = m.F.Of(f.Home); if (s.Men.Rows.Count == 0 || side.Men.Count == 0) return;
        m.Book.Squad(f.Home, s.Men.Rows.Select(q => q.N).ToList());
        foreach (var q in s.Men.Rows)
        {
            if (q.N.No <= 0) continue;
            bool on = side.Men.Exists(x => x.No == q.N.No); var man = on ? side.Men.Find(x => x.No == q.N.No) : side.Rest.Find(x => x.No == q.N.No); if (man == null) continue;
            var one = f.Of(q.N.No); if (one == null) f.Men.Add(one = new PenMan());
            one.M = man; one.Slot = q.Slot; one.On = on && !man.Red; one.Gone = man.Red || !on && man.Off > 0; one.At.Take(q.At);
        }
        f.Known = f.Men.Count(x => x.On) >= 7; PenRule.Match(f); Mark("takers", "band", "men");
    }

    // ---- what is pressed ---------------------------------------------------------------------------------------------------------------------------------------

    // One change of FM's list. Who: his number, or FM's own of him where he isn't here; To: where he is to stand, -1: that isn't asked for
    private sealed class Change { public string Kind; public int No = -1, Rec = -1, To = -1, Lists, Step, Frame; public float From = -1; public ClubAsk A = new("matchpens"); public int[] Nos; public StreamedTable Table; }
    private Change _do; private readonly Queue<Change> _then = new(); private int _fails;

    private static int Of(PenFacts f, Change c) => f.Takers.FindIndex(t => c.Rec >= 0 && t.Rec == c.Rec || c.No > 0 && t.No == c.No);
    private void Ask(string kind, PenTaker t, int to = -1) => Queue(new Change { Kind = kind, No = t.No, Rec = t.Rec, To = to });
    private static Change Added(PenFacts f, int no, int to = -1) => new() { Kind = "add", No = no, Rec = f.Of(no)?.M.Rec ?? -1, To = to };
    private void Queue(Change c) { if (_then.Count < 8) _then.Enqueue(c); }

    protected override void Pressed(string what, string[] q)
    {
        if (_s is not { } s) return; var f = s.F; int n = q.Length > 1 && int.TryParse(q[1], out int x) ? x : -1; var taker = n >= 0 && n < f.Takers.Count ? f.Takers[n] : null;
        switch (q[0])
        {
            case "add": Queue(Added(f, n)); break;
            case "up": if (taker != null) Ask("move", taker, n - 1); break;
            case "down": if (taker != null) Ask("move", taker, n + 1); break;
            case "off": if (taker != null) Ask("off", taker); break;
            case "quick": Queue(new Change { Kind = "quick" }); break;
            case "rule": Rule(f, n); break;
        }
    }

    private void Rule(PenFacts f, int i)
    {
        if (i is < 0 or > 2 || First(P.Cover?.Q("VisualElement" + (i + 1), (string)null), e => e.TryCast<SICheckBox>() != null)?.TryCast<SICheckBox>() is not { } box) { Failed($"no switch for rule {i + 1}"); return; }
        bool was = box.Value; box.SimulateCheckboxClick(); if (box.Value == was) box.Value = !was;                 // its value raises the event FM listens to
        f.Rules[i] = !was; Soon("rules"); Note($"rule {i + 1}: {(was ? "off" : "on")}");
    }

    private void Failed(string why) { Note(why); if (_do != null) { _do.A.End(); _do = null; } _then.Clear(); Soon("takers", "men"); if (++_fails >= 2) Give("two presses FM didn't take"); }

    private void Do(State s, float now)
    {
        if (_do == null) { if (_then.Count == 0) return; _do = _then.Dequeue(); _do.From = now; _do.Lists = s.Lists; }
        var c = _do; var f = s.F; c.A.Pump(Idle.ForPage(3));
        void Done(string say) { Note(say); c.A.End(); _do = null; _fails = 0; }
        if (c.Step == 9)                                                     // pressed: FM's list says when it is so
        {
            if (c.Table?.ListElement is { } sel && Time.frameCount > c.Frame + 2) { c.Table = null; try { sel.ClearSelection(); } catch { } }
            if (s.Lists == c.Lists) { if (now - c.From > 1.8f) Failed($"{c.Kind} of {c.No}: FM's list didn't change"); return; }
            int at = Of(f, c);
            if (c.Kind == "add" && at < 0) { if (now - c.From > 1.8f) Failed($"add of {c.No}: FM's list changed, without him"); return; }
            if (c.Kind == "quick" || c.Kind == "off" || at < 0 || c.To < 0 || at == Math.Min(c.To, f.Takers.Count - 1)) { Done($"{c.Kind} of {c.No}: {(at < 0 ? "not in the list now" : "stands at " + (at + 1))}, {(now - c.From) * 1000:0} ms"); return; }
            c.Kind = "move"; c.Step = 0; c.From = now;                       // one place at a time
        }
        if (now - c.From > 1.8f) { Failed($"{c.Kind} of {c.No}: FM has no button for it now (step {c.Step})"); return; }
        void Press(SIButton b, StreamedTable chosen = null) { c.Lists = s.Lists; c.Step = 9; c.Frame = Time.frameCount; c.From = now; c.Table = chosen; b.SimulateButtonClick(false); }
        switch (c.Kind)
        {
            case "add": Add(s, c, Press); break;
            case "quick": if (P.Cover?.Q("QuickPickButton", (string)null) is { } quick && Button(quick) is { } go) Press(go); break;
            default:
                int i = Of(f, c); if (i < 0) { Failed($"{c.Kind} of {c.No}: not in the list"); return; }
                if (c.Kind == "move" && i == Math.Clamp(c.To, 0, f.Takers.Count - 1)) { Done($"move of {c.No}: is there already"); return; }
                if (Row(f, i, out int off) is not { } row) return;
                if (c.Kind == "off") { if (MatchTable.Cell(row, off) is { } cell && Button(cell) is { } x) Press(x); }
                else if (Button(row.Q(c.To < i ? "upenabled" : "downenabled", (string)null)) is { } arrow) Press(arrow);
                break;
        }
    }

    // The row of the taker at this place in FM's list, and which of its cells has the cross
    private VisualElement Row(PenFacts f, int i, out int off)
    {
        off = -1; if (P.Cover?.Q("SetPiecePenaltyTakersTable", (string)null)?.TryCast<StreamedTable>() is not { } t || t.ListElement?.m_scrollView?.contentContainer is not { } cc || TableFill.RowsIn(cc) is not { } rows) return null;
        var all = t.m_columnIDs; for (int k = 0; all != null && k < all.Count; k++) if (all[k] == "remove-column") off = k;      // a row's cells are made in this order
        var l = new List<VisualElement>(); for (int k = 0; k < rows.hierarchy.childCount && k < 60; k++) if (rows.hierarchy[k] is { } r && r.resolvedStyle.display != DisplayStyle.None && r.worldBound.height > 4 && r.Q("upenabled", (string)null) != null) l.Add(r);
        // FM uses a row for another taker as the list moves: they are told by where they stand
        return l.Count == f.Takers.Count ? l.OrderBy(r => r.worldBound.y).ElementAt(i) : null;
    }

    // Chosen in FM's table of players, then its button pressed
    private void Add(State s, Change c, Action<SIButton, StreamedTable> press)
    {
        if (c.Table == null) foreach (string n in new[] { "InMatchplayertable", "playertable" }) if (c.Table == null && P.Cover?.Q(n, (string)null) is { } e && e.areAncestorsAndSelfDisplayed) c.Table = e.TryCast<StreamedTable>();
        if (c.Table is not { } t) return;
        if (c.Nos == null)
        {
            var l = t.SourceData?.TryCast<Il2CppSystem.Collections.IList>(); int n = l == null ? 0 : Fm.N(l); if (n == 0) return;
            c.Nos = Enumerable.Repeat(-1, n).ToArray(); for (int i = 0; i < n; i++) { int k = i; if (Fm.AsTyped(l[k]) is { } row) c.A.Num(row, "SquadNumber", x => c.Nos[k] = (int)x, true, s.At); }
            return;
        }
        if (c.Step == 0)
        {
            int at = Array.IndexOf(c.Nos, c.No), view = at < 0 ? -1 : t.ViewIndexOfSourceIndex(at); if (view < 0 || t.ListElement is not { } list) return;
            list.SetSelection(view); c.Step = 1; c.Frame = Time.frameCount; return;
        }
        // FM says a moment after whether the one who is chosen can be added
        if (Time.frameCount > c.Frame + 2 && P.Cover?.Q("Buttons", (string)null) is { } b && Button(b) is { } add) press(add, t);
    }

    // ---- dragged -------------------------------------------------------------------------------------------------------------------------------------------------

    protected override object Taken(float x, float y) => _s is not { } s ? null : (object)MatchPensPlan.TakerAt(s.F, x, y, P.High) ?? MatchPensPlan.ManAt(s.F, x, y, P.Wide, P.High);
    // Where he would stand: a taker leaves his own place first
    private int? To(object who, float x, float y)
    {
        var f = _s.F; if (MatchPensPlan.DropAt(f, x, y, P.High) is not { } at) return null;
        int from = who is PenTaker t ? f.Takers.IndexOf(t) : who is PenMan m ? PenRule.Place(f, m) : -1; return from < 0 ? at : from < at ? at - 1 : at;
    }
    protected override string Over(object who, float x, float y)
    {
        if (_s == null) return ""; string name = who is PenTaker t ? t.Says : who is PenMan m ? m.M.Says : ""; return To(who, x, y) is { } to ? $"{name}: {NowRule.Nth(to + 1)}" : name;
    }
    protected override void Let(object who, float x, float y)
    {
        if (_s is not { } s || To(who, x, y) is not { } to) return; var t = who as PenTaker ?? (who is PenMan m ? s.F.Takers.Find(k => k.Man == m) : null);
        if (t != null) Ask("move", t, to); else if (who is PenMan man) Queue(Added(s.F, man.No, to));
    }
}
