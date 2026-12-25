using System;
using System.Collections.Generic;
using System.Linq;
using Il2CppInterop.Runtime;
using SI.Bindable;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// Create New Tactic (Nathan 25 Dec 14:13, on 0.30.0: "the tactic set up screens are poor"; 14:30 "Build all as drawn":
// Fm Skin/screens/tactics/setup-v1). tacticsetup.py makes the page out of FM's own lists, buttons and texts; this draws what FM has no
// picture of: what a style does and where a formation's eleven stand on the cards, and at the right the squad's best eleven in the formation
// chosen (TacticSetupPlan), over FM's own pitch of it.
//  * Everything is found from FM turning the page's two switches (Fade's hook), nothing is searched for, and nothing is written to FM.
//  * A picture is drawn once for all the cards that show it, and put on a few cards a frame.
//  * The places come from FM's number for the formation, held against the figures in its name (TacticSetupRule.Fits). Where they don't
//    agree, the card shows the name's own lines and FM's pitch of the formation stays.
//  * [Views] TacticSetup. Log: "tacticsetup:".
internal static class TacticSetup
{
    private const string Part = "tacticsetup";
    private const float Every = 0.1f, Hold = 1.2f, Names = 2f;
    private const double CardsMs = 1.5, PageMs = 2.0;

    private sealed class Cards { public SIRadioGroup Group; public bool Styles, With; public IntPtr First; public int Count = -1, Next; public float From, Away; public readonly List<int> Unnamed = new(); }
    private sealed class Room { public VisualElement Host, Fm; public bool With; public ClubView View; public string Key = ""; public bool Busy; public float From, Away; }

    private static readonly List<Cards> Lists = new();
    private static readonly List<Room> Rooms = new();
    private static readonly Dictionary<string, (object, Il2CppSystem.Action<MeshGenerationContext>)> Pictures = new();     // kept for good: FM's elements call them
    private static readonly Dictionary<int, string> StyleNames = new(), ShapeNames = new();

    private static ClubAsk _ask, _men;                       // the tactic being made; the squad
    private static TypedValue _tactic;
    private static int _style = -1, _in, _out, _version;
    private static int[] _fmIn, _fmOut;                      // the tactic's own positions, where FM has them already
    private static readonly List<TacticSetupRule.Person> Squad = new();
    private static bool _squadIn;
    private static float _tick, _squadAt, _pageAt;
    private static int _faults, _lines;
    private static string _said = "";

    private static bool On => _faults < 4 && !MatchMode.Live && Settings.On("TacticSetup") && !Settings.PartOff(Part);
    private static void Say(string s) { if (_lines++ < 40) Out.Line($"{Part}: {s}"); }

    internal static void NewSave() { End(); StyleNames.Clear(); ShapeNames.Clear(); _faults = 0; }

    // ---- where it is -------------------------------------------------------------------------------------------------------------------------

    // from Fade's hook on FM turning a switch
    internal static void Turned(BindableSwitchElement turner)
    {
        string name = turner.name;
        if (name is not ("OlrSetupStages" or "OlrSetupDetails") || !On) return;
        try
        {
            // a page made anew may be of another tactic
            if (_ask != null && !Lists.Any(l => l.Group.panel != null) && !Rooms.Any(r => r.Host.panel != null)) Leave();
            if (name == "OlrSetupStages")
            {
                foreach (var (group, styles) in new[] { ("OlrSetupStylesFirst", true), ("OlrSetupStylesRest", true), ("OlrSetupShapesFirst", false), ("OlrSetupShapes", false) })
                    for (int i = 0; i < turner.hierarchy.childCount; i++)
                    {
                        if (turner.hierarchy[i].Q(group, (string)null)?.TryCast<SIRadioGroup>() is not { } g || Lists.Any(l => l.Group.Pointer == g.Pointer)) continue;
                        Lists.Add(new Cards { Group = g, Styles = styles, With = i == 1 });
                    }
            }
            else
                foreach (bool with in new[] { true, false })
                {
                    var host = turner.Q(with ? "OlrSetupSquadIn" : "OlrSetupSquadOut", (string)null);
                    if (host == null || Rooms.Any(r => r.Host.Pointer == host.Pointer)) continue;
                    // FM's pitch is out of sight from the start: seen for a moment and then replaced, it would flicker
                    var fm = host.Q("OlrSetupPitch", (string)null); if (fm != null) fm.style.display = DisplayStyle.None;
                    Rooms.Add(new Room { Host = host, Fm = fm, With = with });
                }
            _tick = 0f;
        }
        catch (Exception e) { Fault(e); }
    }

    private static void Fault(Exception e)
    {
        Out.Line($"{Part}: {Hover.FirstLine(e.Message)}");
        if (++_faults >= 4) End();
    }

    // Pages FM has put away: kept a little, for it may bring one back. True while one is there
    private static bool Here(float now)
    {
        bool any = false;
        bool Old(VisualElement e, ref float away)
        {
            if (e.panel != null) { away = 0f; any = true; return false; }
            if (away == 0f) away = now;
            return now - away > 10f;
        }
        for (int i = Lists.Count - 1; i >= 0; i--) if (Old(Lists[i].Group, ref Lists[i].Away)) Lists.RemoveAt(i);
        for (int i = Rooms.Count - 1; i >= 0; i--) if (Old(Rooms[i].Host, ref Rooms[i].Away)) { Rooms[i].View?.Dispose(); Rooms.RemoveAt(i); }
        return any;
    }

    private static void End()
    {
        foreach (var r in Rooms) try { r.View?.Dispose(); if (r.Fm != null) r.Fm.style.display = DisplayStyle.Flex; } catch { }
        Rooms.Clear(); Lists.Clear(); Leave();
    }

    private static void Leave()
    {
        _ask?.End(); _men?.End(); _ask = _men = null; _tactic = null; _squadIn = false; Squad.Clear();
        _style = -1; _in = _out = 0; _fmIn = _fmOut = null; _pageAt = 0f; _said = "";
    }

    internal static void Tick(float now)
    {
        if (Lists.Count + Rooms.Count == 0 || now < _tick) return;
        try { if (On) Look(now); else End(); }
        catch (Exception e) { Fault(e); }
    }

    private static void Look(float now)
    {
        _tick = now + Every;
        // the page is away: what was asked is let go of, and FM may bring it back
        if (!Here(now)) { if (_pageAt == 0f) return; if (now - _pageAt > 3f) Leave(); return; }
        _pageAt = now;
        var seen = Lists.Select(l => (VisualElement)l.Group).Concat(Rooms.Select(r => r.Host)).First(e => e.panel != null);
        bool busy = false;
        long until = Idle.ForPage(CardsMs);
        foreach (var l in Lists) if (l.Group.panel != null) busy |= Paint(l, now, until);
        Read(seen, now);
        if (_ask is { Empty: false }) { _ask.Pump(Idle.ForPage()); busy = true; }
        if (_men is { Empty: false }) { _men.Pump(Idle.ForPage()); busy = true; }
        if (!_squadIn && _men != null && _men.Count > 0 && _men.Settled(now, Squad.Any(p => p.Known), Hold))
        {
            _squadIn = true; _version++;
            Say($"{Squad.Count(p => p.Known)} of {Squad.Count} players known after {(now - _squadAt) * 1000:0} ms" + (_men.AllIn ? "" : $"; not answered: {_men.Missing}"));
        }
        foreach (var r in Rooms) if (r.Host.panel != null) busy |= Show(r, now);
        if (busy) _tick = now;                               // every frame while there is something to do
    }

    // ---- the cards ---------------------------------------------------------------------------------------------------------------------------

    // Some of a list's cards, until the frame's time for them is over. True while there are more
    private static bool Paint(Cards l, float now, long until)
    {
        var made = l.Group.m_radioButtons; var items = l.Group.m_items;
        int n = made == null || items == null ? 0 : Math.Min(made.Count, items.Count);
        if (n == 0) return false;
        var first = made[0].Pointer;
        if (first != l.First || n != l.Count) { l.First = first; l.Count = n; l.Next = 0; l.From = now; l.Unnamed.Clear(); }
        if (l.Next >= n)
        {
            // FM fills a card in when it is seen first: its name then says whether the places are right
            for (int k = Math.Min(6, l.Unnamed.Count); k > 0; k--)
            {
                int i = l.Unnamed[0]; l.Unnamed.RemoveAt(0);
                if (Label(made[i]) == "") l.Unnamed.Add(i); else One(l, made[i], items[i]);
            }
            return false;
        }
        BlackBox.Made(Part);
        while (l.Next < n && System.Diagnostics.Stopwatch.GetTimestamp() < until)
        {
            var card = made[l.Next];
            if (One(l, card, items[l.Next]) is not { } named) { if (now - l.From < Names) return true; }      // the card is not made yet
            else if (!named) l.Unnamed.Add(l.Next);
            l.Next++;
        }
        if (l.Next < n) return true;
        Say($"{n} {(l.Styles ? "styles" : l.With ? "formations with the ball" : "formations without the ball")} drawn in {(now - l.From) * 1000:0} ms" + (l.Unnamed.Count > 0 ? $", {l.Unnamed.Count} without their names yet" : ""));
        if (!l.Styles) Unlike();
        return false;
    }

    // A card's picture. Null: it has no place for one yet; false: drawn without its own name being there
    private static bool? One(Cards l, VisualElement card, TypedValue item)
    {
        var host = card?.Q(l.Styles ? "OlrSetupStyle" : "OlrSetupShape", (string)null); int id = (int)(Fm.Num(item) ?? -1);
        if (host == null) return null; if (id < 0) return true;
        var names = l.Styles ? StyleNames : ShapeNames; string said = Label(card); names.TryGetValue(id, out var was);
        if (said != "" && said != was) { names[id] = said; _version++; }
        host.generateVisualContent = Picture(l.Styles, l.With, id, said != "" ? said : was ?? ""); host.MarkDirtyRepaint();
        return said != "";
    }

    private static string Label(VisualElement card) => (card?.Q("title", (string)null)?.TryCast<TextElement>()?.text ?? "").Trim();

    // One for all the cards that show it
    private static Il2CppSystem.Action<MeshGenerationContext> Picture(bool styles, bool with, int id, string name)
    {
        string key = styles ? $"s{id}" : $"{(with ? "i" : "o")}{id}/{name}";
        if (Pictures.TryGetValue(key, out var p)) return p.Item2;
        var style = styles ? TacticSetupRule.StyleOf(id) : null; var dots = styles ? null : TacticSetupRule.Dots(id, name);
        Action<MeshGenerationContext> a = c =>
        {
            try
            {
                var r = c.visualElement.contentRect; if (!(r.width > 1)) return;
                var pen = new ClubView.Pen(c.painter2D);
                if (styles) TacticSetupPlan.Draw(pen, style, r.width, r.height); else TacticSetupPlan.Draw(pen, dots, with, r.width, r.height);
                pen.End();
            }
            catch (Exception e) { if (_lines++ < 40) Out.Line($"{Part}: a card: {Hover.FirstLine(e.Message)}"); }
        };
        var d = DelegateSupport.ConvertDelegate<Il2CppSystem.Action<MeshGenerationContext>>(a);
        Pictures[key] = (a, d);
        return d;
    }

    // The formations whose name counts otherwise than the places here, for the log: these show the name's lines
    private static bool _unlike;
    private static void Unlike()
    {
        if (_unlike || ShapeNames.Count < 10) return; _unlike = true;
        var o = ShapeNames.Where(s => TacticSetupRule.Places(s.Key, s.Value) == null).Select(s => $"{s.Key} {s.Value}").ToList();
        Say($"places known for {ShapeNames.Count - o.Count} of {ShapeNames.Count} formations" + (o.Count > 0 ? "; not for " + string.Join(", ", o) : ""));
    }

    // ---- what is asked -----------------------------------------------------------------------------------------------------------------------

    private static void Read(VisualElement at, float now)
    {
        var tactic = _tactic;
        if (tactic == null)
        {
            tactic = Fm.Rewrap(Fm.Context(at, "tactic", out _, true));
            if (tactic == null) return;
            _tactic = tactic;
            _ask = new ClubAsk(Part) { Stays = true };
            // FM says these again whenever another card is chosen
            _ask.Num(tactic, "TacticCreatorTacticalStyle", n => { _style = (int)n; _version++; });
            _ask.Num(tactic, "TacticCreatorIPFormation", n => { _in = (int)n; _version++; });
            _ask.Num(tactic, "TacticCreatorOOPFormation", n => { _out = (int)n; _version++; });
            _ask.List(tactic, "TacticalPositionsCombined", Own, false, most: 11);
        }
        if (_men != null || !ClubOurs.Who(now)) return;
        var team = Fm.Rewrap(Fm.Context(at, "team", out var where, true)) ?? ClubOurs.Team;
        if (team == null) return;
        _squadAt = now; var a = _men = new ClubAsk(Part) { Stays = true }; a.At = ClubAsk.PlaceOf(null, team, null);
        bool read = false;
        a.List(team, "Players", rows =>
        {
            if (read) return;                                // the squad as it is when the page opens
            read = true; Squad.Clear();
            foreach (var row in rows)
            {
                var p = new TacticSetupRule.Person(); Squad.Add(p); double lo = double.NaN, hi = double.NaN;
                a.Named(row, "", p.P);
                a.Words(row, "PositionCombinedString", s => { p.Can = Posn.Parse(s); if (p.Best == 0) p.Best = Posn.First(s); });
                a.Num(row, "BestSinglePositionMask", n => { int b = RecruitRule.Base((int)n); if (b != 0) p.Best = b & -b; });
                void Set() => p.Stars = new DealRule.Stars(lo, hi).Value;
                a.Num(row, "CurrentAbilityStarRange.MinValue", n => { lo = n; Set(); }); a.Num(row, "CurrentAbilityStarRange.MaxValue", n => { hi = n; Set(); });
            }
        }, most: 80);
    }

    // The tactic's own eleven, each with his position on both sides of the game
    private static void Own(List<TypedValue> rows)
    {
        var a = new int[rows.Count]; var b = new int[rows.Count];
        for (int i = 0; i < rows.Count; i++)
        {
            int k = i; int Read(TypedValue v) { double n = ClubAsk.Number(v); return double.IsNaN(n) ? Spots.Mask(ClubAsk.Str(v)) : (int)n; }
            _ask?.Ask(rows[i], "IPPosition", v => { a[k] = Read(v); if (a.Length == 11 && a.All(m => m != 0)) { _fmIn = (int[])a.Clone(); _version++; } }, false);
            _ask?.Ask(rows[i], "OOPPosition", v => { b[k] = Read(v); if (b.Length == 11 && b.All(m => m != 0)) { _fmOut = (int[])b.Clone(); _version++; } }, false);
        }
    }

    // ---- the box at the right ----------------------------------------------------------------------------------------------------------------

    private static string NameOf(Dictionary<int, string> names, int id) => names.TryGetValue(id, out var s) ? s : "";

    // True while there is more to do
    private static bool Show(Room r, float now)
    {
        var size = r.Host.layout; float w = size.width, h = size.height;
        if (!(w > 300f) || !(h > 300f)) { r.From = 0f; return false; }                   // another step, or nothing chosen in this one
        if (r.From == 0f) r.From = now;
        string key = $"{_version} {w:0} {h:0}";
        if (key == r.Key) { if (r.Busy) r.Busy = !r.View.Pump(PageMs); return r.Busy; }
        if (!_squadIn && now - r.From < Hold) return true;                                   // drawn once, with the squad in it
        r.Key = key;
        var look = Now(r.With);
        if (look == null)
        {
            // no places known for this one: FM's pitch of it
            r.View?.Dispose(); r.View = null; r.Busy = false; if (r.Fm != null) r.Fm.style.display = DisplayStyle.Flex;
            return false;
        }
        if (r.Fm != null) r.Fm.style.display = DisplayStyle.None;
        if (r.View == null) { r.View = new ClubView(r.With ? "olr-setup-squad" : "olr-setup-changes", Part, _ => { }); r.Host.Add(r.View.Root); }
        r.View.Show(TacticSetupPlan.Page(look, w, h)); r.Busy = !r.View.Pump(PageMs);
        return r.Busy;
    }

    private static bool Same(int[] a, int[] b) => a != null && b != null && a.Select(Spots.Plain).OrderBy(m => m).SequenceEqual(b.Select(Spots.Plain).OrderBy(m => m));

    private static TacticSetupPlan.Look Now(bool with)
    {
        string inside = NameOf(ShapeNames, _in), outside = NameOf(ShapeNames, _out);
        var a = TacticSetupRule.Places(_in, inside); var b = with ? null : TacticSetupRule.Places(_out, outside);
        // who goes where without the ball is the tactic's own, once FM has put the two formations together
        bool own = !with && Same(a, _fmIn) && Same(b, _fmOut); Told(a, b, inside, outside);
        if (a == null || !with && b == null) return null;
        if (own) { a = _fmIn; b = _fmOut; }
        else if (!with) b = TacticSetupRule.Partner(a, b);
        return new TacticSetupPlan.Look
        {
            With = with, In = a, Out = b, Squad = Squad, Men = TacticSetupRule.Eleven(Squad, a), Style = NameOf(StyleNames, _style), InName = inside, OutName = outside,
        };
    }

    // For the log: whether the tactic FM makes stands as drawn here
    private static void Told(int[] a, int[] b, string inside, string outside)
    {
        if (_fmIn == null || a == null) return;
        string s = $"{inside}: ours {Spots.Shape(a)}, the tactic's {Spots.Shape(_fmIn)}{(Same(a, _fmIn) ? "" : " (" + string.Join(" ", _fmIn.Select(Spots.Name)) + ")")}"
            + (b == null || _fmOut == null ? "" : $"; {outside}: ours {Spots.Shape(b)}, the tactic's {Spots.Shape(_fmOut)}{(Same(b, _fmOut) ? "" : " (" + string.Join(" ", _fmOut.Select(Spots.Name)) + ")")}");
        if (s == _said) return; _said = s; Say(s);
    }
}
