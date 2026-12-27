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
// picture of: what a style does and where a formation's eleven stand on the cards, and at the right the formation
// chosen with those in the squad each position is natural to (TacticSetupPlan), over FM's own pitch of it. Since 0.33 (Nathan 25 Dec 15:50: "it should be clearer what each tactic does. Some
// formations load slower than others", 16:03 "Build it as drawn": setup-v2) also a strength and a weakness on a style's card, and at the right the first formation FM recommends while none is chosen.
//  * Everything is found from FM turning the page's two switches (Fade's hook), nothing is searched for, and nothing is written to FM (but for one event after a load: TacticLoaded).
//  * A picture is drawn once for all the cards that show it. Each card is looked at by itself: FM never makes what is in a card that is not to
//    be seen (the others of its list), and waiting for one held up all behind it for two seconds (0.32). A list comes to sight once all its
//    cards stand, so they come together.
//  * A card that isn't seen takes no part in the rows: in 0.32 every one between two others began a new row.
//  * The places come from FM's number for the formation, held against the figures in its name (TacticSetupRule.Fits). Where they don't
//    agree, the card shows the name's own lines and FM's pitch of the formation stays.
//  * [Views] TacticSetup. Log: "tacticsetup:".
internal static class TacticSetup
{
    private const string Part = "tacticsetup";
    private const float Every = 0.1f, Hold = 1.2f, Longest = 0.6f, Still = 0.08f;      // a list comes to sight after `Longest` whatever is missing
    private const double CardsMs = 1.5, PageMs = 2.0;

    private sealed class Card { public VisualElement Button, There, Host, Says, Title; public ClubView View; public int Id = -1; public string Name = "", Old = "", Drawn = "", Said = ""; public bool Seen, Out; }
    private sealed class Cards { public SIRadioGroup Group; public bool Styles, With, First, Hidden, Told; public IntPtr One; public int Count = -1; public float From, Changed, Away; public readonly List<Card> All = new(); }
    private sealed class Room { public VisualElement Host, Fm, NoName, NoShape; public bool First; public bool With; public ClubView View; public string Key = ""; public bool Busy, Told; public float From, Away; }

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
    private static ClubView _key;

    private static bool On => _faults < 4 && !MatchMode.Live && Settings.On("TacticSetup") && !Settings.PartOff(Part);
    private static void Say(string s) { if (_lines++ < 40) Out.Line($"{Part}: {s}"); }

    internal static void NewSave() { End(); StyleNames.Clear(); ShapeNames.Clear(); _faults = 0; }

    private static void Drop(Cards l)
    {
        foreach (var c in l.All) { try { c.View?.Dispose(); if (c.Title != null) c.Title.style.visibility = StyleKeyword.Null; if (c.Out) Back(c); } catch { } }
        l.All.Clear(); Veil(l, false);
    }
    private static void Back(Card c) { c.Out = false; c.Button.style.position = StyleKeyword.Null; c.Button.style.visibility = StyleKeyword.Null; }
    private static void Veil(Cards l, bool on) { if (l.Hidden == on) return; l.Hidden = on; try { if (on) l.Group.style.opacity = 0f; else l.Group.style.opacity = StyleKeyword.Null; } catch { } }

    // ---- where it is -------------------------------------------------------------------------------------------------------------------------

    // from Fade's hook on FM turning a switch
    internal static void Turned(BindableSwitchElement turner)
    {
        string name = turner.name;
        if (name is not ("OlrSetupStages" or "OlrSetupDetails" or "OlrSetupChosen") || !On) return;
        try
        {
            // a page made anew may be of another tactic
            if (_ask != null && !Lists.Any(l => l.Group.panel != null) && !Rooms.Any(r => r.Host.panel != null)) Leave();
            if (name == "OlrSetupStages")
            {
                if (turner.Q("OlrSetupKey", (string)null) is { } key && key.childCount == 0)
                {
                    _key?.Dispose(); _key = new ClubView("olr-setup-key", Part, _ => { }); key.Add(_key.Root); _key.Show(TacticSetupPlan.Key(360, 36)); _key.Pump(PageMs);
                }
                foreach (var (group, styles) in new[] { ("OlrSetupStylesFirst", true), ("OlrSetupStylesRest", true), ("OlrSetupShapesFirst", false), ("OlrSetupShapes", false) })
                    for (int i = 0; i < turner.hierarchy.childCount; i++)
                    {
                        if (turner.hierarchy[i].Q(group, (string)null)?.TryCast<SIRadioGroup>() is not { } g || Lists.Any(l => l.Group.Pointer == g.Pointer)) continue;
                        Lists.Add(new Cards { Group = g, Styles = styles, With = i == 1, First = group.EndsWith("First") });
                    }
            }
            else
            {
                // FM makes what is in a side of a switch only when that side is first shown: the box for a formation once there is one chosen
                // (OlrSetupChosen), long after the step came (OlrSetupDetails). Up to 0.35.0 only the step was heard, so FM's bare pitch stayed
                Boxes(turner); Sought.RemoveAll(t => t.At.Pointer == turner.Pointer); Sought.Add((turner, 5));
            }
            _tick = 0f;
        }
        catch (Exception e) { Fault(e); }
    }

    // Looked for as the switch turns, and a few times more in case FM fills that side a little later
    private static readonly List<(VisualElement At, int Left)> Sought = new();
    private static void Again()
    {
        for (int i = Sought.Count - 1; i >= 0; i--) { var (at, left) = Sought[i]; if (at.panel != null) Boxes(at); if (left <= 1) Sought.RemoveAt(i); else Sought[i] = (at, left - 1); }
    }

    private static void Boxes(VisualElement turner)
    {
        foreach (bool with in new[] { true, false })
        {
            string side = with ? "with the ball" : "without the ball";
            if (turner.Q(with ? "OlrSetupSquadIn" : "OlrSetupSquadOut", (string)null) is { } host && !Rooms.Any(r => r.Host.Pointer == host.Pointer))
            {
                // FM's pitch is out of sight from the start: seen for a moment and then replaced, it would flicker
                var room = new Room { Host = host, Fm = host.Q("OlrSetupPitch", (string)null), With = with }; Plain(room, false); Rooms.Add(room); Say($"the box for a formation {side} is there");
            }
            if (turner.Q(with ? "OlrSetupFirstIn" : "OlrSetupFirstOut", (string)null) is { } none && !Rooms.Any(r => r.Host.Pointer == none.Pointer))
            {
                var one = new Room { Host = none, With = with, First = true, NoName = none.Q("OlrSetupNoName", (string)null), NoShape = none.Q("OlrSetupNone", (string)null) };
                Plain(one, false); Rooms.Add(one); Say($"the box for the first recommended {side} is there");
            }
        }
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
        for (int i = Lists.Count - 1; i >= 0; i--) if (Old(Lists[i].Group, ref Lists[i].Away)) { Drop(Lists[i]); Lists.RemoveAt(i); }
        for (int i = Rooms.Count - 1; i >= 0; i--) if (Old(Rooms[i].Host, ref Rooms[i].Away)) { Rooms[i].View?.Dispose(); Rooms.RemoveAt(i); }
        return any;
    }

    private static void End()
    {
        foreach (var r in Rooms) try { r.View?.Dispose(); r.View = null; Plain(r, true); } catch { }
        foreach (var l in Lists) Drop(l);
        try { _key?.Dispose(); } catch { }
        _key = null; Rooms.Clear(); Lists.Clear(); Sought.Clear(); Leave();
    }

    private static void Leave()
    {
        _ask?.End(); _men?.End(); _ask = _men = null; _tactic = null; _squadIn = false; Squad.Clear();
        _style = -1; _in = _out = 0; _fmIn = _fmOut = null; _strip = null; _picked = ""; TacticLoaded.Forget(); Array.Fill(_given, -1); _pageAt = 0f; _said = "";
    }

    // The styles are on the screen: the first step, with Load Tactic over it. A side of FM's switch that is turned away stays where it was, not displayed
    internal static bool FirstStep => Lists.Any(l => l.Styles && Shown(l.Group));
    internal static bool Shown(VisualElement e)
    {
        if (e?.panel == null) return false;
        for (; e != null; e = e.hierarchy.parent) if (e.resolvedStyle.display == DisplayStyle.None) return false;
        return true;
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
        Read(seen, now); busy |= TacticLoaded.Look(now); Chosen(seen);
        if (_ask is { Empty: false }) { _ask.Pump(Idle.ForPage()); busy = true; }
        if (_men is { Empty: false }) { _men.Pump(Idle.ForPage()); busy = true; }
        if (!_squadIn && _men != null && _men.Count > 0 && _men.Settled(now, Squad.Any(p => p.Known), Hold))
        {
            _squadIn = true; _version++;
            Say($"{Squad.Count(p => p.Known)} of {Squad.Count} players known after {(now - _squadAt) * 1000:0} ms" + (_men.AllIn ? "" : $"; not answered: {_men.Missing}"));
            int Bits(int m) => System.Numerics.BitOperations.PopCount((uint)m); var some = Squad.Where(p => p.Nat != 0).ToList();
            Say($"natural positions of {some.Count}: {some.Sum(p => Bits(p.Nat))}, more than one for {some.Count(p => Bits(p.Nat) > 1)}; all they can play {some.Sum(p => Bits(p.Can))}");
        }
        Again();
        foreach (var r in Rooms) if (r.Host.panel != null) busy |= Show(r, now);
        if (busy) _tick = now;                               // every frame while there is something to do
    }

    // ---- the cards ---------------------------------------------------------------------------------------------------------------------------

    // A list's cards: which are seen, what each shows. True while something has just changed or is still to be made
    private static bool Paint(Cards l, float now, long until)
    {
        var made = l.Group.m_radioButtons; var items = l.Group.m_items;
        int n = made == null || items == null ? 0 : Math.Min(made.Count, items.Count);
        if (n == 0) return false;
        var first = made[0].Pointer;
        if (first != l.One || n != l.Count)
        {
            Drop(l); l.One = first; l.Count = n; l.From = l.Changed = now; l.Told = false; Veil(l, true);
            for (int i = 0; i < n; i++) l.All.Add(new Card { Button = made[i] });
        }
        bool wait = false, more = false; int seen = 0;
        for (int i = 0; i < n; i++)
        {
            var c = l.All[i]; c.There ??= c.Button.Q("OlrThere", (string)null);
            if (c.There == null) { wait = true; continue; }
            bool on = c.There.resolvedStyle.display != DisplayStyle.None;
            if (on != c.Seen) { c.Seen = on; l.Changed = now; }
            if (!on) { if (!c.Out) { c.Out = true; c.Button.style.position = Position.Absolute; c.Button.style.visibility = Visibility.Hidden; l.Changed = now; } continue; }
            if (c.Out) { Back(c); l.Changed = now; }
            seen++;
            if (System.Diagnostics.Stopwatch.GetTimestamp() >= until) more = true; else if (!One(l, c, items[i])) wait = true;
        }
        if (l.Hidden && (seen > 0 && !wait && !more && now - l.Changed > Still || now - l.From > Longest))
        {
            Veil(l, false); BlackBox.Made(Part);
            Say($"{seen} of {n} {(l.Styles ? "styles" : l.With ? "formations with the ball" : "formations without the ball")}{(l.First ? ", recommended," : "")} in sight after {(now - l.From) * 1000:0} ms" + (wait || more ? ", some not made yet" : ""));
            if (!l.Styles) Unlike();
        }
        if (!l.Told && !l.Hidden && now - l.Changed > 0.5f && seen > 0)
        {
            l.Told = true; var rows = l.All.Where(c => c.Seen).GroupBy(c => (int)Math.Round(c.Button.layout.y)).OrderBy(g => g.Key).Select(g => g.Count());
            Say($"their rows: {string.Join(", ", rows)}");
        }
        return more || now - l.Changed < (wait ? 3f : 0.7f);
    }

    // What a card shows. False: it has no place for it yet, or FM hasn't written its name
    private static bool One(Cards l, Card c, TypedValue item)
    {
        c.Host ??= c.Button.Q(l.Styles ? "OlrSetupStyle" : "OlrSetupShape", (string)null); c.Says ??= c.Button.Q("OlrSetupSays", (string)null);
        int id = (int)(Fm.Num(item) ?? -1);
        if (c.Host == null) return false; if (id < 0) return true;
        // FM may put another choice into a card that is there: its old name is then not the new one's
        if (id != c.Id) { c.Old = c.Id < 0 ? "" : c.Name; c.Id = id; c.Name = ""; }
        var names = l.Styles ? StyleNames : ShapeNames;
        if (c.Name == "")
        {
            string said = Label(c.Button);
            if (said != "" && said != c.Old) { c.Name = said; if (!names.TryGetValue(id, out var was) || was != said) { names[id] = said; _version++; } }
        }
        string name = c.Name != "" ? c.Name : NameOf(names, id), key = $"{id} {name} {Theme.Version}";
        if (key != c.Drawn) { c.Drawn = key; c.Host.generateVisualContent = Picture(l.Styles, l.With, id, name); c.Host.MarkDirtyRepaint(); }
        return Words(l, c, id, name) && name != "";
    }

    private static bool Words(Cards l, Card c, int id, string name)
    {
        if (c.Says == null) return true;
        bool on = l.Styles ? id == _style : id == (l.With ? _in : _out);
        string key = l.Styles ? $"{id} {on} {Theme.Version}" : $"{id} {name} {on} {Theme.Version}";
        if (key == c.Said) return c.View == null || c.View.Pump(PageMs);
        var size = c.Says.layout; float w = size.width, h = size.height; if (!(w > 40f) || !(h > 40f)) return false;
        Bx page = null;
        if (l.Styles) { if (TacticSetupRule.StyleOf(id) is { } s) page = TacticSetupPlan.Says(s, w, h, on); }
        else if (name != "") page = TacticSetupPlan.Says(name, w, h, on);
        c.Said = key;
        if (page == null) { c.View?.Dispose(); c.View = null; return true; }
        if (c.View == null) { c.View = new ClubView("olr-setup-says", Part, _ => { }); c.Says.Add(c.View.Root); }
        c.View.Show(page);
        // a formation's name stands in ours; FM's is still read, so it is only not seen
        if (!l.Styles && c.Title == null && c.Button.Q("title", (string)null) is { } title) { c.Title = title; title.style.visibility = Visibility.Hidden; }
        return c.View.Pump(PageMs);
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
            for (int i = 0; i < 3; i++)
            {
                int k = i;
                _ask.Ask(tactic, Paths[k], v =>
                {
                    double n = ClubAsk.Number(v); if (!_told[k]) { _told[k] = true; Say($"{Paths[k]} is given as {Fm.Describe(v)}"); }
                    _given[k] = double.IsNaN(n) ? -1 : (int)n;
                }, false);
            }
            _ask.List(tactic, "TacticalPositionsCombined", Own, false, most: 11);
            TacticLoaded.Watch(tactic);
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
                a.Words(row, "PositionCombinedString", s => p.Can = Posn.Parse(s));
                a.Num(row, "NaturalPositionMask", n => p.Nat = RecruitRule.Base((int)n));
                void Set() => p.Stars = new DealRule.Stars(lo, hi).Value;
                a.Num(row, "CurrentAbilityStarRange.MinValue", n => { lo = n; Set(); }); a.Num(row, "CurrentAbilityStarRange.MaxValue", n => { hi = n; Set(); });
            }
        }, most: 80);
    }

    // ---- what is chosen ----------------------------------------------------------------------------------------------------------------------
    // In 0.32.0 and 0.34.0 FM's answer to these three was never one the plugin could read, so the box at the right kept FM's bare pitch and the
    // cards of the last step had no figures (Nathan 25 Dec 20:06: "Can the space on the right DO something?"). What FM itself writes into the
    // strip over the page is therefore what counts; the answer only where the strip says nothing the cards have named.
    private static readonly string[] Paths = { "TacticCreatorTacticalStyle", "TacticCreatorIPFormation", "TacticCreatorOOPFormation" };
    private static readonly int[] _given = { -1, -1, -1 };
    private static readonly bool[] _told = new bool[3];
    private static VisualElement _strip;
    private static string _picked = "";

    private static void Chosen(VisualElement at)
    {
        if (_strip?.panel == null) { _strip = null; for (var e = at; e != null && _strip == null; e = e.hierarchy.parent) _strip = e.Q("OlrSetupStrip", (string)null); }
        var id = new int[3]; var said = new string[3];
        for (int i = 0; i < 3; i++)
        {
            said[i] = Written(i); int from = said[i] == "" ? -1 : i == 0 ? Numbered(StyleNames, said[i], null) : Numbered(ShapeNames, said[i], i == 1);
            id[i] = from >= 0 ? from : _strip != null && said[i] == "" ? -1 : _given[i];
        }
        int b = Math.Max(0, id[1]), c = Math.Max(0, id[2]); if (id[0] == _style && b == _in && c == _out) return;
        _style = id[0]; _in = b; _out = c; _version++;
        string s = $"chosen: {string.Join(", ", said.Select((w, i) => w == "" ? "nothing" : $"{w} ({id[i]})"))}"; if (s != _picked) { _picked = s; Say(s); }
    }

    // What the strip says is chosen in a step; "" while nothing is. It stands there once for each step the page can be in, and one of them is seen
    private static string Written(int step)
    {
        if (_strip == null) return "";
        var all = _strip.Query<VisualElement>("OlrSetupPicked" + step, (string)null).ToList();
        for (int i = 0; i < all.Count; i++)
        {
            bool seen = true; for (var e = all[i]; e != null && e.Pointer != _strip.Pointer && seen; e = e.hierarchy.parent) seen = e.resolvedStyle.display != DisplayStyle.None;
            if (seen && all[i].TryCast<TextElement>()?.text?.Trim() is { Length: > 0 } s) return s;
        }
        return "";
    }

    // FM's number for a name: that of a card on show, else of one seen before. with: the step whose cards are looked at first
    private static int Numbered(Dictionary<int, string> names, string name, bool? with)
    {
        foreach (var l in Lists) if (l.Styles == (with == null) && (with == null || l.With == with)) foreach (var c in l.All) if (c.Name == name) return c.Id;
        foreach (var (k, n) in names) if (n == name) return k;
        return -1;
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
        int id = 0;
        if (r.First)
        {
            // none chosen: the first FM recommends, which is the first card seen in the list of those
            var c = Lists.FirstOrDefault(l => l.First && !l.Styles && l.With == r.With && l.Group.panel != null)?.All.FirstOrDefault(c => c.Seen && c.Name != "");
            id = c?.Id ?? 0;
        }
        string key = $"{_version} {w:0} {h:0} {id} {Theme.Version}";
        if (key == r.Key) { if (r.Busy) r.Busy = !r.View.Pump(PageMs); return r.Busy; }
        if ((!_squadIn || r.First && id == 0) && now - r.From < Hold) return true;                                   // drawn once, with the squad in it
        r.Key = key;
        var look = r.First ? id > 0 ? Now(r.With, id, false) : null : Now(r.With, r.With ? _in : _out, true);
        if (look == null)
        {
            // no places known for this one: FM's pitch of it
            r.View?.Dispose(); r.View = null; r.Busy = false; Plain(r, true);
            return false;
        }
        Plain(r, false);
        if (r.View == null) { r.View = new ClubView(r.With ? "olr-setup-squad" : "olr-setup-changes", Part, _ => { }); r.Host.Add(r.View.Root); }
        if (!r.Told) { r.Told = true; Say($"the box at the right{(r.First ? ", the first recommended," : "")} is drawn at {w:0} x {h:0}"); }
        r.View.Show(r.First ? TacticSetupPlan.First(look, w, h) : TacticSetupPlan.Page(look, w, h)); r.Busy = !r.View.Pump(PageMs);
        return r.Busy;
    }

    // FM's own there, or not
    private static void Plain(Room r, bool on)
    {
        var d = on ? DisplayStyle.Flex : DisplayStyle.None;
        foreach (var e in new[] { r.Fm, r.NoName, r.NoShape }) if (e != null) e.style.display = d;
    }

    private static bool Same(int[] a, int[] b) => a != null && b != null && a.Select(Spots.Plain).OrderBy(m => m).SequenceEqual(b.Select(Spots.Plain).OrderBy(m => m));

    // The squad in a formation: with the ball the one with this number; without it the one chosen for the ball, and this one after it. Null: its places
    // aren't known. chosen: it is the tactic's own
    private static TacticSetupPlan.Look Now(bool with, int id, bool chosen)
    {
        int ball = with ? id : _in; string inside = NameOf(ShapeNames, ball), outside = with ? "" : NameOf(ShapeNames, id);
        var a = TacticSetupRule.Places(ball, inside); var b = with ? null : TacticSetupRule.Places(id, outside);
        // who goes where without the ball is the tactic's own, once FM has put the two formations together
        bool own = chosen && !with && Same(a, _fmIn) && Same(b, _fmOut); if (chosen) Told(a, b, inside, outside);
        if (a == null || !with && b == null) return null;
        if (own) { a = _fmIn; b = _fmOut; } else if (!with) b = TacticSetupRule.Partner(a, b);
        return new TacticSetupPlan.Look { With = with, In = a, Out = b, Squad = Squad, InName = inside, OutName = outside };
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
