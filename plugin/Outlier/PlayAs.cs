using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx;
using SI.Core;

namespace Outlier;

// The position a player of yours is compared in, chosen in Key Findings' squad by area (PlayAsRule, SquadArea). One answer for all of Outlier: whatever rates a player asks League.Fields for the
// position, and for somebody with a choice gets that one (Said), so their data score is the same everywhere. FM's own position stays wherever a page is about FM's positions (Tactics, Squad
// Planner, Team Selection): those ask FM under its own name. Kept in BepInEx's config folder, outlier-positions.txt, for each career; deleting it brings FM's positions back. FM's save is never
// touched. Log: "playas:", without a name.
internal static class PlayAs
{
    internal const string Path_ = "OutlierPosition";        // what League.Fields has in the place of FM's "BestSinglePositionMask"
    private sealed class One { public Il2CppSystem.Object Obj; public int Mask; }
    private static readonly List<One> Now = new(); private static readonly List<(float[] Row, float Was)> Lent = new();
    private static Dictionary<(string, string), int> _all; private static string _created = "", _start = ""; private static int _notes;
    private static void Note(string s) { if (_notes++ < 20) Out.Line("playas: " + s); }
    private static string FilePath => System.IO.Path.Combine(Paths.ConfigPath, "outlier-positions.txt");
    private static string Career => _created == "" ? "" : _created + "|" + _start;       // as SeasonKeep tells careers apart

    private static Dictionary<(string, string), int> All
    {
        get
        {
            if (_all != null) return _all; string s = "";
            try { if (File.Exists(FilePath)) s = File.ReadAllText(FilePath); } catch (Exception e) { Note("the choices could not be read: " + Hover.FirstLine(e.Message)); }
            return _all = PlayAsRule.Read(s);
        }
    }

    internal static void NewSave() { Now.Clear(); Lent.Clear(); _created = _start = ""; }
    internal static void Career_(bool created, string s) { s = PlayAsRule.Plain(s); if (created) _created = s; else _start = s; }
    private static string Who(Squad.Player p) => PlayAsRule.Plain(Faces.Id(p.Raw, p.Name));

    // The position a figure's ask gets: FM's own, or the one chosen for this player
    internal static Action<TypedValue> Said(TypedValue of, Action<TypedValue> sink) => Now.Count == 0 ? sink : v => sink(Chosen(of) is { } m ? TypedValue.Create(m) : v);
    private static int? Chosen(TypedValue of)
    {
        try { var o = of?.Get(); if (o != null) foreach (var n in Now) if (n.Obj != null && (n.Obj.Pointer == o.Pointer || n.Obj.Equals(o))) return n.Mask; } catch { }
        return null;
    }

    // The squad has been read: whoever has a choice gets it
    internal static void Take(List<Squad.Player> squad)
    {
        Now.Clear(); string c = Career; int n = 0; foreach (var p in squad) if (c != "" && p.Own > 1 && Who(p) is { Length: > 0 } who && All.TryGetValue((c, who), out int m) && m != p.Own) { Put(p, m); n++; } else Put(p, p.Own);
        Lend(squad); if (n > 0) Note($"{n} of {squad.Count} players are compared in a position of the manager's choice");
    }

    // Chosen in the menu; FM's own position again: nothing is kept of it
    internal static void Choose(Squad.Player p, int mask)
    {
        if (p == null || p.Own <= 1 || mask <= 1 || p.Mask == mask) return; Put(p, mask); Lend(Squad.Players); string c = Career, who = Who(p);
        Note($"{League.PosName(p.Own)} compared as {League.PosName(mask)}{(c == "" ? ", for as long as FM runs: FM didn't say which career this is" : "")}");
        if (c != "" && who != "")
        {
            if (mask == p.Own) All.Remove((c, who)); else All[(c, who)] = mask;
            try { File.WriteAllText(FilePath + ".new", PlayAsRule.Write(All)); File.Move(FilePath + ".new", FilePath, true); } catch (Exception e) { Note("the choice could not be kept: " + Hover.FirstLine(e.Message)); }
        }
        Squad.Again();
    }

    private static void Put(Squad.Player p, int mask)
    {
        p.Mask = mask; p.Template = mask <= 0 ? null : League.For(mask); p.Pos = mask <= 0 ? "" : League.PosName(mask); if (mask > 0) p.Values[League.Measures.Length] = mask;
        Now.RemoveAll(n => ReferenceEquals(n.Obj, p.Obj)); if (mask > 0 && mask != p.Own) Now.Add(new One { Obj = p.Obj, Mask = mask });
    }

    // The league's own reading of them, which the club pages find by name: the row gets the same position, and its own back when the choice goes
    private static void Lend(List<Squad.Player> squad)
    {
        int at = League.Measures.Length; foreach (var (row, was) in Lent) row[at] = was; Lent.Clear();
        foreach (var p in squad)
        {
            if (p.Mask == p.Own || !League.ByName.TryGetValue(p.Name.ToLowerInvariant(), out var k) || k.Values == null || (int)k.Values[at] != p.Own) continue;
            Lent.Add((k.Values, k.Values[at])); k.Values[at] = p.Mask;
        }
    }
}
