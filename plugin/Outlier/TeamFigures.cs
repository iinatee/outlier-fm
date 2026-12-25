using System;
using System.Collections.Generic;
using System.Linq;
using SI.Bindable;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;
using static Outlier.KeyFindings;

namespace Outlier;

// "Tactic Performance" (Nathan 23 Dec 04:45, on 0.12.0: "size them accordingly and include a little bit of analysis next to the tactic";
// 04:57 "Build all as drawn": Fm Skin/screens/tactics/v8): beside the pitch on Team Instructions, the team's own figures for the side of
// the game on show as a pizza (14:19, on 0.14.0: "I think "How it is working" should be a pizza chart"; Fm Skin/screens/tactics/v10), one
// ring for the league's average, each with its value and the instructions that move it, and under them the shapes that were used. tactics.py leaves an empty place for it on both sides (OlrTeamFigures); FM turns the switch between the two (OlrSides, Fade's
// hook), which is where the page is met: nothing is searched for.
//  * The figures are FM's own three lists for the wheels of the Data Hub (KeyFindingsVisuals), the shapes FM's Formation Analysis.
//  * The box has its size before the page is drawn, so nothing beside it moves. What was read before in this session shows at once, and
//    is read again behind it; the first time FM's page is held until the answers are in (Fade.Await).
//  * Without it, the instructions take the room. Read only. [Views] TeamFigures. Log: "teamfigures:".
internal static class TeamFigures
{
    private const string Part = "teamfigures", Switch = "OlrSides", Place = "OlrTeamFigures", Mine = "olr-team-figures";
    private const float Wide = 304f, Gap = 12f, Cap = 1.2f, Every = 0.25f, Fresh = 20f, Round = 80f, Across = 290f, High = 210f, Minutes = 52f, Rate = 80f;
    internal const string General = "KeyFindingsVisuals.GeneralPerformanceVisual", With = "KeyFindingsVisuals.OffensivePerformanceVisual", Without = "KeyFindingsVisuals.DefensivePerformanceVisual";
    private const int Shapes = 3;

    private sealed class Reading
    {
        public readonly ClubAsk A = new(Part) { Stays = true };
        public float From;
        public bool Final;
        public readonly Dictionary<string, List<TypedValue>> Points = new();
        public readonly List<OppPlan.Shape>[] Used = { new(), new() };       // out of possession, in possession
        public readonly List<(TeamFiguresRule.Line Line, Spoke Of)>[] Lines = { new(), new() };
        public int Read = -1;
        public readonly bool?[] League = new bool?[2];      // are its figures on the league's scale, a side each: settled when it is first shown
        public bool Came;          // FM gave at least one of the lists, if only an empty one; an answer without a value is none
        public TeamFiguresRule.Body Body => TeamFiguresRule.Now(Any, Came && A.AllIn);
        public bool Any => Lines[0].Count + Lines[1].Count > 0 || Used[0].Count + Used[1].Count > 0;
    }

    private sealed class Box { public VisualElement Host; public IntPtr Page; public bool Ball; public Reading Of; public int Version = -1; public readonly List<object> Keep = new(); }

    private static readonly List<Box> Boxes = new();
    private static Reading _shown, _next;
    private static float _tick, _last;       // _last: when it was last asked
    private static int _again;               // how often it was asked again since the page was opened, after FM said nothing
    private static int _faults, _lines;

    private static bool On => _faults < 4 && !MatchMode.Live && Settings.On("TeamFigures") && !Settings.PartOff(Part);

    // from Fade's hook on FM turning a switch
    public static void Turned(BindableSwitchElement turner)
    {
        if (turner.name != Switch || !On) return;
        Boxes.RemoveAll(b => b.Page != turner.Pointer && b.Host.panel == null);      // of a page FM has put away
        foreach (var (name, ball) in new[] { ("OlrOutOfPossession", false), ("OlrInPossession", true) })
        {
            var host = turner.Q(name, (string)null)?.Q(Place, (string)null);
            if (host == null || Boxes.Any(b => b.Host.Pointer == host.Pointer)) continue;
            host.style.width = Wide; host.style.minWidth = Wide; host.style.marginRight = Gap;
            Boxes.Add(new Box { Host = host, Page = turner.Pointer, Ball = ball });
        }
        if (Boxes.Count == 0) return;
        _tick = 0;
        float now = Time.realtimeSinceStartup;
        if (_next == null && (_shown == null || now - _shown.From > Fresh)) { _next = new Reading { From = now }; _again = 0; }
        if (_shown == null) Fade.Await(turner, () => _shown != null || !On);
        Draw();
    }

    public static void NewSave() { _next?.A.End(); _shown?.A.End(); _next = _shown = null; foreach (var b in Boxes) { b.Of = null; b.Version = -1; } }

    public static void Tick(float now)
    {
        if (Boxes.Count == 0 && _next == null || _faults >= 4 || now < _tick) return;
        try { Look(now); }
        catch (Exception e)
        {
            Out.Line($"{Part}: {Hover.FirstLine(e.Message)}");
            _next?.A.End(); _next = null;
            if (++_faults >= 4) Leave();
        }
    }

    // the instructions take the room
    private static void Leave()
    {
        foreach (var b in Boxes)
            try { b.Host.Clear(); b.Host.style.width = 0; b.Host.style.minWidth = 0; b.Host.style.marginRight = 0; } catch { }
        Boxes.Clear();
    }

    private static void Look(float now)
    {
        _tick = _next != null ? now : now + Every;           // every frame only while something is asked
        if (_next == null)
        {
            Draw();
            if (Boxes.Any(b => b.Host.panel != null) && _shown != null && TeamFiguresRule.Again(_shown.Body, _again, now - _last)) { _again++; _next = new Reading { From = now }; }
            return;
        }
        if (_next.A.Count == 0 && _next.A.Empty)
        {
            if (!ClubOurs.Who(now)) return;
            if (ClubOurs.Team == null) { _next.Final = _next.Came = true; Take(now); return; }      // between jobs
            Ask(_next, ClubOurs.Team);
        }
        if (!_next.A.Empty) _next.A.Pump(Idle.ForPage());
        if (!_next.A.Settled(now, _next.Points.Count > 0, Cap)) return;
        if (ClubScale.Hold(null, now)) return;         // the league's clubs, for the scale
        Take(now);
    }

    private static void Take(float now)
    {
        Work(_next);
        for (int k = 0; k < 2; k++) if (_next.Lines[k].Count > 0) _next.League[k] = _next.Lines[k].All(x => x.Of.League);
        _next.Final = true;
        _last = now;
        if (_next.Body == TeamFiguresRule.Body.Waiting && _lines < 12) Out.Line($"{Part}: FM has not answered, " + (_again < TeamFiguresRule.Tries ? $"asked again in {TeamFiguresRule.Apart:0} s if the page is still open" : "not asked again until the page is opened anew"));
        if (_lines++ < 6) Out.Line($"{Part}: in possession {_next.Lines[1].Count} figures and {_next.Used[1].Count} shapes, out of it {_next.Lines[0].Count} and {_next.Used[0].Count}, after {(now - _next.From) * 1000:0} ms" +
            (_next.A.AllIn ? "" : $"; not answered: {_next.A.Missing}") + (_next.Lines[0].Count < 8 || _next.Lines[1].Count < 8 ? "; FM's: " + Names(_next) : ""));
        // no answers this time: what is drawn stays
        if (_next.Any || _shown == null || !_shown.Any && _next.Body == TeamFiguresRule.Body.None) { _shown?.A.End(); _shown = _next; } else _next.A.End();
        _next = null;
        Draw();
    }

    private static string Names(Reading r) => string.Join(", ", r.Points.Values.SelectMany(p => p).Select(p => OppReport.Of(p)?.Whole ?? "?").Distinct().Take(24));

    private static void Ask(Reading r, TypedValue team)
    {
        var a = r.A;
        a.At = ClubAsk.PlaceOf(null, team, null, true, null, ("teamrequestingreport", team));
        foreach (string list in new[] { General, With, Without })
        {
            string at = list;
            a.List(team, at + ".DataPointList", rows => { r.Came = true; r.Points[at] = rows; }, most: 16);
        }
        foreach (bool ball in new[] { true, false })
        {
            var into = r.Used[ball ? 1 : 0];
            a.List(team, $"ExpectedFormations.FormationsUsed.{(ball ? "In" : "Out")}PossessionFormations", rows =>
            {
                r.Came = true; into.Clear();
                foreach (var row in rows)
                {
                    var s = new OppPlan.Shape(); into.Add(s);
                    float F(TypedValue v) { double d = ClubAsk.Number(v); return double.IsNaN(d) ? float.NaN : (float)d; }
                    a.Text(row, "FormationType", t => s.Name = t);
                    a.Ask(row, "FormationUsedMinutes", v => s.Min = F(v));
                    a.Ask(row, "ChancesCreated", v => s.Ccc = F(v));
                }
            }, most: 16);
        }
    }

    // From the answers to the lines
    private static void Work(Reading r)
    {
        if (r.Read == r.A.Version) return;
        r.Read = r.A.Version;
        foreach (bool ball in new[] { true, false })
        {
            var all = new List<(string, Spoke)>();
            foreach (string list in new[] { ball ? With : Without, General })
                if (r.Points.TryGetValue(list, out var rows)) foreach (var p in rows) if (OppReport.Of(p) is { } s) all.Add((OppReport.ShortOf(p), s));
            var l = TeamFiguresRule.Pick(ball, all);
            // on the scale the panel was first drawn on, or as it is
            int k = ball ? 1 : 0; bool ours = r.League[k] != false && ClubScale.Put(l.Select(x => x.Of).ToList());
            if (r.League[k] == true && !ours) continue;
            if (l.Count > 0 && r.Final) r.League[k] ??= ours;
            r.Lines[k].Clear(); r.Lines[k].AddRange(l);
        }
    }

    // ---- on screen ------------------------------------------------------------------------------------------------------------------------

    private static void Draw()
    {
        if (_shown == null) return;
        Work(_shown);
        foreach (var b in Boxes)
        {
            if (b.Of == _shown && b.Version == _shown.A.Version || b.Host.panel == null) continue;
            b.Of = _shown; b.Version = _shown.A.Version;
            Make(b, _shown);
        }
    }

    private static VisualElement Row(VisualElement into, float high, float above = 0f)
    {
        var r = new VisualElement { pickingMode = PickingMode.Ignore }; var s = r.style;
        s.flexDirection = FlexDirection.Row; s.alignItems = Align.Center; s.height = high; s.flexShrink = 0; s.marginTop = above;
        into.Add(r); return r;
    }

    private static Label Cell(VisualElement row, string text, float size, Color ink, float wide, bool bold = false, bool right = false)
    {
        var l = Lbl(row, text, size, ink, bold); var s = l.style;
        s.whiteSpace = WhiteSpace.NoWrap; s.flexShrink = 0; s.unityTextAlign = right ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;
        if (wide > 0) s.width = wide; else { s.flexGrow = 1; s.flexShrink = 1; s.flexBasis = 0; }
        return l;
    }

    private static void Make(Box b, Reading r)
    {
        BlackBox.Made("teamfigures");
        b.Host.Clear();
        var p = new VisualElement { name = Mine, pickingMode = PickingMode.Ignore };
        p.AddToClassList("layout-block-base-container-compact");
        var s = p.style;
        s.flexGrow = 1; s.alignItems = Align.Stretch; s.alignSelf = Align.Stretch; s.width = Wide; s.overflow = Overflow.Hidden;
        s.paddingTop = 10; s.paddingBottom = 12; s.paddingLeft = 14; s.paddingRight = 14;
        b.Host.Add(p);

        var head = Row(p, 32);
        var title = new Label("Tactic Performance") { pickingMode = PickingMode.Ignore };
        title.AddToClassList("fm-universe-20px"); title.AddToClassList("olr-side-word");
        var ts = title.style; ts.marginLeft = 0; ts.paddingLeft = 0; ts.flexGrow = 1;
        head.Add(title);
        Lbl(head, "This season", 12f, Muted);

        var lines = r.Lines[b.Ball ? 1 : 0];
        var shapes = OppPlan.Order(r.Used[b.Ball ? 1 : 0]).Take(Shapes).ToList();
        if (lines.Count == 0 && shapes.Count == 0)
        {
            var none = Lbl(p, r.Body == TeamFiguresRule.Body.Waiting ? "No data yet." : "No data until matches are played.", 13f, Soft);
            none.style.whiteSpace = WhiteSpace.Normal; none.style.marginTop = 8;
            return;
        }
        var glow = new Glow();
        if (lines.Any(l => TeamFiguresRule.Slice(l.Of) != null))
        {
            var pizza = new VisualElement { name = "OlrFiguresPizza" }; var z = pizza.style;
            z.width = Across; z.height = High; z.flexShrink = 0; z.marginLeft = (Wide - Across) / 2f - 15f; z.marginTop = 2;
            p.Add(pizza);
            b.Keep.Clear();
            Hover.Pizza(pizza, lines.Select(l => (l.Line.Short, TeamFiguresRule.Slice(l.Of))).ToList(), new Vector2(Across / 2f, High / 2f), Round, b.Keep, 12f, i => About(lines[i].Line, lines[i].Of), 0f, null, glow, p, lines.Select(l => l.Line.Name).ToArray(), lines.Select(l => TeamFiguresRule.Bar(l.Of).Mean).ToArray());
            if (lines.Any(l => !float.IsNaN(TeamFiguresRule.Bar(l.Of).Mean)))
            {
                var key = Row(p, 20); key.style.justifyContent = Justify.Center; key.style.marginBottom = 6;
                var ring = Mark(key, 12f, 12f, new Color(0, 0, 0, 0), 6f); ring.style.marginRight = 7;
                var rs = ring.style; Color pale = new(1, 1, 1, 0.5f);
                rs.borderTopWidth = rs.borderBottomWidth = rs.borderLeftWidth = rs.borderRightWidth = 1.3128f;
                rs.borderTopColor = rs.borderBottomColor = rs.borderLeftColor = rs.borderRightColor = pale;
                Lbl(key, AverageOf(lines[0].Of), 12f, Muted).style.whiteSpace = WhiteSpace.NoWrap;
            }
        }
        foreach (var (line, of) in lines) Figure(p, line, of, glow);

        if (shapes.Count == 0) return;
        var rest = new VisualElement { pickingMode = PickingMode.Ignore }; rest.style.flexGrow = 1; p.Add(rest);
        var top = Row(p, 26, 8f); top.style.borderTopWidth = 1; top.style.borderTopColor = Line; top.style.height = 32; top.style.paddingTop = 4;
        Cell(top, "Shapes used", 13f, Text, 0, true); Cell(top, "Minutes", 12f, Muted, Minutes, right: true); Cell(top, b.Ball ? "Chances /90" : "Against /90", 12f, Muted, Rate, right: true);
        for (int i = 0; i < shapes.Count; i++)
        {
            var q = shapes[i]; var ink = i == 0 ? Text : Soft; var row = Row(p, 22);
            Cell(row, q.Name, q.Name.Length > 17 ? 11f : 13f, ink, 0);
            Cell(row, $"{q.Share * 100:0}%", 13f, ink, Minutes, right: true);
            Cell(row, q.Rated ? OppPlan.Rate(q.Per90) : "-", 13f, ink, Rate, right: true);
            string whole = b.Ball ? "Clear-cut chances created" : "Clear-cut chances against you";
            row.pickingMode = PickingMode.Position;
            Tip.Add(row, (_, _) => new Tip.Info { Title = q.Name }.Row("Minutes", $"{q.Min:#,0}").Row(whole, float.IsNaN(q.Ccc) ? "-" : $"{q.Ccc:0}")
                .Row("A 90", q.Rated ? OppPlan.Rate(q.Per90) : $"under {OppPlan.MinMinutes:0} minutes"));
        }
    }

    private static VisualElement Mark(VisualElement into, float w, float h, Color c, float round)
    {
        var e = new VisualElement { pickingMode = PickingMode.Ignore }; var s = e.style;
        s.width = w; s.height = h; s.backgroundColor = c; s.flexShrink = 0;
        s.borderTopLeftRadius = round; s.borderTopRightRadius = round; s.borderBottomLeftRadius = round; s.borderBottomRightRadius = round;
        into.Add(e); return e;
    }

    private static Color Ink(Spoke of) => TeamFiguresRule.Slice(of) is { } p ? Band(p) : Text;

    private static string AverageOf(Spoke of) => of.League ? "League average" : "Average";

    private static Tip.Info About(TeamFiguresRule.Line line, Spoke of)
    {
        var ink = Ink(of);
        var i = new Tip.Info { Title = line.Name, Accent = ink }.Row("Yours", TeamFiguresRule.Say(line, of.Value), ink);
        if (!double.IsNaN(of.Mean)) i.Row(AverageOf(of), TeamFiguresRule.Say(line, of.Mean));
        if (of.League) i.Row("League best", TeamFiguresRule.Say(line, of.Less ? of.Low : of.High)).Row("League worst", TeamFiguresRule.Say(line, of.Less ? of.High : of.Low)).Row("League rank", $"{Tip.Ord(of.Rank)} of {of.Of}", ink);
        if (of.Less) i.Note = "Lower is better: a longer slice means a lower figure.";
        return i;
    }

    // a figure under the pizza: its name and value, and what moves it
    private static void Figure(VisualElement into, TeamFiguresRule.Line line, Spoke of, Glow glow)
    {
        var one = new VisualElement(); var s = one.style;
        s.flexShrink = 0; s.borderTopWidth = 1; s.borderTopColor = Line; s.paddingTop = 3; s.paddingBottom = 3; into.Add(one);
        var top = Row(one, 21);
        Cell(top, line.Name, 13f, Text, 0); Cell(top, TeamFiguresRule.Say(line, of.Value), 14f, Ink(of), 0, true).style.flexGrow = 0;
        top[1].style.flexShrink = 0; top[1].style.flexBasis = StyleKeyword.Auto;
        if (line.Moves != "") Lbl(one, line.Moves, 12f, Muted);
        glow.Row(line.Name, one, () => { var i = About(line, of); i.Place = Glow.Clear(into, one); return i; });
    }
}
