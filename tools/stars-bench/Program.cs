using System;
using System.Collections.Generic;
using System.Linq;
using FM.UI;
using SI.Bindable;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// FM's side of it: an eleven, their roles' abilities, and its own figure for each, which it may have lost
internal static class Game
{
    public sealed class Row { public int Slot; public string Who; public double In, Out, More, Role = 4096; public double As(double role) => role == 8192 ? In + 2 : In; }      // More: what FM's own has over the average of the two it shows
    public static Row[] Eleven; public static readonly HashSet<int> Has = new(); static object[] _list;
    public static void New(string save) { Has.Clear(); Eleven = Enumerable.Range(0, 11).Select(i => new Row { Slot = i, Who = save + i, In = 14 + i % 4, Out = 15 }).ToArray(); _list = Eleven; }
    public static double Own(int slot) => TacticStarsRule.Both(Eleven[slot].As(Eleven[slot].Role), Eleven[slot].Out) + Eleven[slot].More;
    public static object Answer(object from, string path, Dictionary<string, SI.Core.TypedValue> at)
    {
        if (from is Row r) return path switch { "TeamSelectionIndex" => (double)r.Slot, "Player" => r.Who, "IPPosition" or "OOPPosition" => 1.0 + r.Slot, "IPRole" => r.Role, "OOPRole" => 8.0, _ => null };
        if (path == "TacticalPositionsCombined") return _list;
        if (path.StartsWith("PlayerContextTacticAbility.M")) return Has.Contains((int)(double)at["teamselectionindex"].V) ? Own((int)(double)at["teamselectionindex"].V) : null;
        var m = Eleven.First(x => x.Who == (string)at["person"].V); double v = (double)at["rolemask"].V is >= 4096 and var role ? m.As(role) : m.Out;
        return path.EndsWith("String") ? "words " + v : v;
    }
}

internal static class Program
{
    static int _n, _bad; static float _now = 10;
    static void Is(bool ok, string what) { _n++; if (ok) return; _bad++; Console.WriteLine("FAILED: " + what); }
    static List<Action> _late = new(); static VisualElement _page; static Action Each;
    static void Run(float s) { for (float end = _now + s; _now < end; ) { _now += 0.016f; Pulse.Frame++; Each?.Invoke(); Time.realtimeSinceStartup = _now; TacticStars.Tick(_now); } }

    // FM's switch between stars and the word (the global template "stats-star ratings")
    static BindableSwitchElement Turner(VisualElement under) => under.With(new BindableSwitchElement { name = "OlrStarsOr", Make = new Func<VisualElement>[] { () => new FMStarRatingTemp(), () => new TextElement { text = "Unknown" } } });
    static void Stars(FMStarRatingTemp st, int slot) { bool has = Game.Has.Contains(slot); st.m_minValueReady = st.m_maxValueReady = has; st.m_maxValue = has ? (int)Game.Own(slot) : -1; }

    // a marker of the Combined pitch, as tactic_ability.py and FM leave it; Fill is FM showing its parts later
    sealed class Marker { public VisualElement At, Name; public SIVisible Visible, Range, None; public int Slot; public void Fill() { Visible.Show(true); Refresh(); } public void Refresh() { if (Range == null) return; bool has = Game.Has.Contains(Slot); Range.Show(has); None.Show(!has); }
        public string Ours => None?.Kids.FirstOrDefault()?.Kids.FirstOrDefault()?.name; public TextElement Word => None?.Kids.FirstOrDefault() as TextElement; }
    static Marker Combined(int slot)
    {
        var m = new Marker { Slot = slot, At = _page.With(new VisualElement { name = "tactics-draggable" }) };
        Fm.At[m.At] = new() { ["tactic"] = "the tactic", ["teamselectionindex"] = (double)slot };
        m.Name = m.At.With(new VisualElement { name = "OlrName" });
        m.Visible = m.At.With(new VisualElement { name = "Stars" }).With(new SIVisible { name = "StarsVisible", Make = e =>
        {
            var root = e.With(new VisualElement { name = "OlrTacticAbility" });
            m.Range = root.With(new SIVisible { name = "ValidRangeVisible", Make = x => x.With(new FMStarRatingTemp()) }); m.None = root.With(new SIVisible { name = "RangeInvalidVisible", Make = x => x.With(new TextElement { text = "Unknown" }) });
        } });
        return m;
    }
    sealed class Cell { public VisualElement Root, Row; public FMStarRatingTemp St; public string Ours => Root.Kids.FirstOrDefault(k => k.name == "OlrStarsHere")?.Kids.FirstOrDefault()?.name; }
    // a cell of the column; room: FM has its stars laid out there, with no figure in them
    static Cell InTable(int slot, bool room = false)
    {
        var c = new Cell { Row = _page.With(new VisualElement { H = 36 }) }; c.Root = c.Row.With(new VisualElement { name = "OlrTacticAbility", H = 0 }); Fm.At[c.Root] = new() { ["tactic"] = "the tactic", ["teamselectionindex"] = (double)slot };
        var b = c.Root.With(new VisualElement()); if (room || Game.Has.Contains(slot)) { c.St = b.With(new FMStarRatingTemp()); Stars(c.St, slot); }
        return c;
    }
    static VisualElement Page() { _page = new VisualElement { name = "TacticalPlannerTool", IsPage = true }; TacticStars.Opened(_page); return _page; }
    static string Want(int slot) => "ours " + TacticStarsRule.Of((Game.Eleven[slot].As(Game.Eleven[slot].Role), Game.Eleven[slot].As(Game.Eleven[slot].Role)), (Game.Eleven[slot].Out, Game.Eleven[slot].Out)).Key;

    static int Main()
    {
        // 1. as in the owner's picture: the markers get their names first and the stars' part some frames later
        TacticStars.NewSave(); Game.New("a"); Page();
        var ms = Enumerable.Range(0, 11).Select(Combined).ToList(); var cells = Enumerable.Range(0, 14).Select(i => InTable(i, i % 2 == 0)).ToList();
        foreach (var m in ms) TacticStars.Marker(m.Name);
        Run(0.1f); foreach (var m in ms) m.Fill();
        Run(4f);
        foreach (var m in ms) { Is(m.Ours == Want(m.Slot), $"1: marker {m.Slot} shows {m.Ours}, not {Want(m.Slot)}"); Is(m.Word?.style.color.C?.a == 0, "1: the word is out of sight"); }
        for (int i = 0; i < 14; i++) Is(cells[i].Ours == (i < 11 ? Want(i) : null), $"1: cell {i} shows {cells[i].Ours}");
        Run(2f); Is(Out.Lines.Any(l => l.Contains("no ability in 11 places") && l.Contains("11 show it") && l.Contains("14 cells, 11 show it")), "1: the log says so: " + Out.Lines.LastOrDefault());
        Is(Out.Lines.Any(l => l.Contains("Tactics is open: 11 markers, 11 with a place for the ability, 11 of those without one from FM, 11 with ours")), "1: and what it found on the page");

        // 2. scrolled: the cell is somebody else's, then a substitute's
        Fm.At[cells[0].Root]["teamselectionindex"] = 5.0; Run(1f); Is(cells[0].Ours == Want(5), "2: the cell shows its new player");
        Fm.At[cells[0].Root]["teamselectionindex"] = 17.0; Run(0.4f); Is(cells[0].Ours == null, "2: nothing for a substitute");

        // 3. a role is changed: FM has that player's figure again, and draws it
        Game.Has.Add(3); ms[3].Refresh(); cells[3].St = cells[3].Root.Kids[0].With(new FMStarRatingTemp()); Stars(cells[3].St, 3); Run(1f);
        Is(!ms[3].None.areAncestorsAndSelfDisplayed && ms[3].Ours == null, "3: ours goes from the marker"); Is(cells[3].Ours == null, "3: and from the cell"); Is(ms[4].Ours == Want(4) && cells[4].Ours == Want(4), "3: the others stay");

        // 4. FM has them all again: nothing is read any more
        for (int i = 0; i < 11; i++) Game.Has.Add(i);
        foreach (var m in ms) m.Refresh();
        for (int i = 0; i < 11; i++) { cells[i].St ??= cells[i].Root.Kids[0].With(new FMStarRatingTemp()); Stars(cells[i].St, i); }
        Run(12f); Is(ms.All(m => m.Ours == null) && cells.All(c => c.Ours == null), "4: all ours are gone"); Is(Pulse.Live == 0, $"4: {Pulse.Live} still ask"); int reads = Pulse.Reads; Run(20f); Is(Pulse.Reads == reads, "4: nothing is read");

        // 5. another save over it, all well: nothing of ours, and only the one comparison
        TacticStars.NewSave(); Game.New("b"); for (int i = 0; i < 11; i++) Game.Has.Add(i); Page();
        ms = Enumerable.Range(0, 11).Select(Combined).ToList(); cells = Enumerable.Range(0, 14).Select(i => InTable(i)).ToList(); foreach (var m in ms) TacticStars.Marker(m.Name); Run(0.3f); foreach (var m in ms) m.Fill();
        Run(25f); Is(ms.All(m => m.Ours == null) && cells.All(c => c.Ours == null), "5: nothing of ours"); Is(Pulse.Live == 0, "5: nothing asks"); Is(Out.Lines.Count(l => l.Contains("the same for 11 of 11")) == 1, "5: compared once");

        // 6. the markers' names never tell of them, the parts come after five seconds: still found
        TacticStars.NewSave(); Game.New("c"); Page(); ms = Enumerable.Range(0, 11).Select(Combined).ToList(); Run(5f); foreach (var m in ms) m.Fill(); Run(4f);
        Is(ms.All(m => m.Ours == Want(m.Slot)), "6: found by the page");

        // 7. a page left and brought back
        _page.IsPage = false; Run(8f); Is(Pulse.Live == 0, "7: nothing asks while it is away"); _page.IsPage = true; TacticStars.Opened(_page); Run(5f); Is(ms.All(m => m.Ours == Want(m.Slot)), "7: back, with the stars"); Is(Pulse.Live > 0, "7: and asks again");

        // 8. another pitch: one switch for stars and word. Nothing drawn, or the word; without the Combined pitch anywhere
        foreach (bool word in new[] { false, true })
        {
            TacticStars.NewSave(); Game.New("d" + word); Page(); var others = new List<VisualElement>();
            for (int i = 0; i < 11; i++)
            {
                var at = _page.With(new VisualElement { name = "tactics-draggable" }); Fm.At[at] = new() { ["tactic"] = "the tactic", ["teamselectionindex"] = (double)i };
                var root = at.With(new VisualElement { name = "OlrTacticAbility" }); others.Add(root); var t = Turner(root); TacticStars.Marker(root); if (word) { t.Turn(0); t.Turn(1); }
            }
            Run(4f); for (int i = 0; i < 11; i++) Is(others[i].Kids.FirstOrDefault(k => k.name == "OlrStarsHere")?.Kids.FirstOrDefault()?.name == Want(i), $"8: marker {i}, {(word ? "word" : "empty")}");
        }

        // 9. somebody FM can't judge keeps the word; a place without its number is told of in the log
        TacticStars.NewSave(); Game.New("e"); Game.Eleven[2].In = 0; Page(); Out.Lines.Clear(); ms = Enumerable.Range(0, 11).Select(Combined).ToList(); Fm.At[ms[7].At].Remove("teamselectionindex"); foreach (var m in ms) { TacticStars.Marker(m.Name); m.Fill(); } Run(9f);
        Is(ms[2].Ours == null && ms[2].Word.style.color.C == null, "9: the word stays"); Is(Out.Lines.Any(l => l.Contains("1 without the two") && l.Contains("1 without a place")), "9: why, in the log");

        // 10. FM works with finer figures than it shows: a save FM knew all of, left and loaded over another one. Its own come back, in the
        // next session too; where the player has another role since, it is the average again
        void Load(string save, bool well) { TacticStars.NewSave(); Game.New(save); for (int i = 1; i < 11; i += 4) Game.Eleven[i].More = 1; for (int i = 0; well && i < 11; i++) Game.Has.Add(i); Page(); ms = Enumerable.Range(0, 11).Select(Combined).ToList(); foreach (var m in ms) TacticStars.Marker(m.Name); Run(0.3f); foreach (var m in ms) m.Fill(); }
        string Fms(int i) => "ours " + new DealRule.Stars(Game.Own(i), Game.Own(i)).Key;
        Load("f", true); Run(12f); Is(ms.All(m => m.Ours == null), "10: all well"); Load("g", true); Run(8f); Load("f", false); Run(5f);
        foreach (var m in ms) Is(m.Ours == Fms(m.Slot), $"10: marker {m.Slot} shows {m.Ours}, FM had {Fms(m.Slot)}"); Is(Fms(5) != Want(5), "10: which is not the average");
        System.Threading.Thread.Sleep(200); typeof(TacticStars).GetField("_own", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)?.SetValue(null, null);
        Load("g", false); Run(5f); foreach (var m in ms) Is(m.Ours == Fms(m.Slot), $"10: from the file: marker {m.Slot}");
        Load("f", false); Game.Eleven[5].In = 18; Run(5f); Is(ms[5].Ours == Want(5) && ms[1].Ours == Fms(1), "10: another ability in a role: the average; the others as before");

        // a role changed at any moment while FM's own are being noted: never one role's figure under another's
        for (int k = 0; k < 40; k++)
        {
            Load("r" + k, true); var man = Game.Eleven[4]; double before = Game.Own(4); Run(2.5f + k * 0.02f); man.Role = 8192; Run(6f); double after = Game.Own(4);
            Load("r" + k, false); Run(1f); bool ok = ms[4].Ours is { } was && (was == Fms(4) || was == Want(4)); Game.Eleven[4].Role = 8192; Run(6f); Is(ok && (ms[4].Ours == Fms(4) || ms[4].Ours == Want(4)), $"10: a role changed after {2.5f + k * 0.02f:0.00} s");
        }

        // 11. how long it takes, on the first visit after the load (owner 25 Dec 18:34, on 0.33: "maybe half a second"; its log has 1.2 s), and that "Unknown" isn't seen before
        {
            TacticStars.NewSave(); Game.New("h"); Page(); ms = Enumerable.Range(0, 11).Select(Combined).ToList(); cells = Enumerable.Range(0, 14).Select(i => InTable(i)).ToList(); foreach (var m in ms) TacticStars.Marker(m.Name); Run(0.1f);
            foreach (var m in ms) m.Fill(); float from = _now, pitch = -1, table = -1; int words = 0;
            Each = () => { if (ms.Any(m => m.Word != null && m.Word.style.color.C?.a != 0)) words++; if (pitch < 0 && ms.All(m => m.Ours != null)) pitch = _now - from; if (table < 0 && cells.Take(11).All(c => c.Ours != null)) table = _now - from; }; Run(3f); Each = null;
            Console.WriteLine($"11: the pitch after {pitch * 1000:0} ms, the table after {table * 1000:0} ms, the word seen for {words} frames"); Is(pitch is > 0 and < 0.25f, "11: the pitch"); Is(table is > 0 and < 0.35f, "11: the table"); Is(words <= 1, "11: the word");
            Page(); ms = Enumerable.Range(0, 11).Select(Combined).ToList(); foreach (var m in ms) { TacticStars.Marker(m.Name); m.Fill(); } Run(0.04f); Is(ms.All(m => m.Ours == Want(m.Slot)), "11: on the next visit they are there at once");
        }

        Is(!Out.Lines.Any(l => l.StartsWith("tacticstars: Object") || l.Contains("Exception")), "no errors");
        Console.WriteLine($"{_n - _bad} of {_n} right"); return _bad == 0 ? 0 : 1;
    }
}
