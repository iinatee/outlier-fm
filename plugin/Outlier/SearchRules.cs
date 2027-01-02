using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx;
using SI.Bindable;
using SI.Core;
using SI.Translation;

namespace Outlier;

// What FM says of the attributes a search has: their names, how each is compared, with what, and whether its box is ticked. Read on Edit
// Search (EditSearchGroups) and of the search that is on, behind Player Database (SearchGroups).
// FM doesn't tell an ask that was open of what is picked in one of its drop-downs (seen in the runs of 0.49.0): so it is asked anew after
// each press, and what is known stays until the new answers are all here.
internal sealed class SearchRules
{
    private sealed class One { public string Name, How = "", Flag = "", Value, To; public bool? On; public int Rule; }
    private One[] _now, _next; private string _is;
    internal Func<int, string> Chosen = _ => null;               // by FM's number of a rule, how it is compared where FM's word is from before a choice (EditSearchCompare)
    private readonly List<(Bindings.Key, Bindings.ValueChangedCallback)> _asks = new();
    private float _askedAt;
    private static bool _told;
    private static bool _noHow, _noOn, _noValue;                 // what FM didn't say of any of them last time: not waited for
    private const float Late = 1.5f;

    internal int Version { get; private set; }                   // up with everything that reads otherwise than before
    internal int Reads { get; private set; }                     // up with each reading, also one that says the same
    internal bool Known => _now != null;                         // all that was asked last time is here, or FM had its time
    internal bool Asking => _next != null;
    internal int Count => _now?.Length ?? -1;

    internal void Ask(Il2CppSystem.Collections.IList rules, float now)
    {
        Fm.Release(_asks);
        int n = rules == null ? 0 : Fm.N(rules);
        var all = _next = new One[n]; _askedAt = now;
        for (int i = 0; i < n; i++)
        {
            var o = all[i] = new One();
            if (Fm.AsTyped(rules[i]) is not { } rule) { o.Name = ""; continue; }
            o.Rule = rule.Get()?.GetHashCode() ?? 0;
            void To(string what, Action<TypedValue> sink) => _asks.Add(Fm.Request(rule, what, v => { if (v != null && ReferenceEquals(all, _next)) sink(v); }));
            To("Name", v => { if (Fm.Text(v.AsString() ?? "") is { Length: > 0 } s) o.Name = s; });
            To("Enabled", v => o.On = ClubAsk.Yes(v));
            // the words as the drop-down in FM's row draws them; the choice itself has them too
            To("SelectedCompareFlag.Text", v => { if (Words(v) is { Length: > 0 } s) o.How = s; });
            To("SelectedCompareFlag", v => { if (Words(v) is { Length: > 0 } s) o.Flag = s; if (!_told) { _told = true; Out.Line("searchgroups: how FM has a comparison: " + Cut(Fm.Describe(v))); } });
            To("MinValue.Name", v => { if (Fm.Text(v.AsString() ?? "") is { Length: > 0 } s) o.Value = s; });
            To("MaxValue.Name", v => { if (Fm.Text(v.AsString() ?? "") is { Length: > 0 } s) o.To = s; });
        }
    }

    internal void Look(float now)
    {
        if (_next == null) return;
        bool all = _next.All(Whole);
        if (!all && now - _askedAt < Late || !all && now - _askedAt < 2 * Late && _next.Any(o => o.Name == null)) return;
        if (_next.Length > 0) { _noHow = _next.All(o => o.How + o.Flag == "" || How(o) == AttributeGroups.Way.Unknown); _noOn = _next.All(o => o.On == null); _noValue = _next.All(o => o.Value == null); }
        string says = Is(_next); bool same = _now != null && _is == says; _is = says;
        _now = _next; _next = null; Fm.Release(_asks);
        Reads++; if (!same) Version++;
    }

    private bool Whole(One o) => o.Name == "" || o.Name != null && (o.On != null || _noOn) && (o.Value != null || _noValue) && How(o) is var how && (how != AttributeGroups.Way.Unknown || _noHow) && (how != AttributeGroups.Way.Between || o.To != null);
    private string Is(One[] all) => string.Join("|", all.Select(o => $"{o.Name}:{o.How}:{o.Flag}:{Chosen(o.Rule)}:{o.Value}:{o.To}:{o.On}"));
    private AttributeGroups.Way How(One o) => AttributeGroups.HowOf(Chosen(o.Rule)) is var said && said != AttributeGroups.Way.Unknown ? said : AttributeGroups.HowOf(o.How) is var how && how != AttributeGroups.Way.Unknown ? how : AttributeGroups.HowOf(o.Flag);
    private static int? Num(string s) => AttributeGroups.MatchOf(s) is { } n ? n.Need : null;

    internal List<AttributeGroups.Says> Says() => _now.Select(o => new AttributeGroups.Says(o.Name ?? "", How(o), Num(o.Value), Num(o.To), o.On)).ToList();

    internal void Drop() { Fm.Release(_asks); _now = _next = null; }

    private static string Cut(string s) => s.Length > 500 ? s[..500] : s;

    // The words of a value of FM's: a text, the number of one in its language files, or the text a row of a drop-down has
    internal static string Words(TypedValue v)
    {
        string s = Word(v);
        if (s != "") return s;
        try
        {
            if (v?.Get()?.TryCast<Record>() is not { } row) return "";
            foreach (var kv in row) if (Fm.PropName(kv.Key) is "Text" or "DisplayValue" or "Name" && Word(kv.Value) is { Length: > 0 } t) return t;
        }
        catch { }
        return "";
    }

    // FM's own number beside the words of a choice
    internal static int? Id(TypedValue v)
    {
        try { if (v?.Get()?.TryCast<Record>() is { } row) foreach (var kv in row) if (Fm.PropName(kv.Key) == "ID" && Fm.Num(kv.Value) is { } n) return (int)n; } catch { }
        return null;
    }

    private static string Word(TypedValue v)
    {
        var o = v?.Get();
        if (o == null) return "";
        try { if (o.GetIl2CppType()?.Name == nameof(TranslationID)) return Fm.Text(o.Unbox<TranslationID>().GetTranslatedString() ?? ""); } catch { }
        string s = Fm.Text(v.AsString() ?? "");
        return s.StartsWith("SI.", StringComparison.Ordinal) || s.StartsWith("Il2Cpp", StringComparison.Ordinal) ? "" : s;
    }

    // "2 / 4" of a choice of FM's "Match", or its figure. null: neither, or under 1 (EditSearchMatch)
    internal static int? Match(TypedValue v) => (AttributeGroups.MatchOf(Words(v)) is { } n ? n.Need > 0 ? n.Need : null : Fm.Num(v) is { } d && d is > 0 and < 100 ? (int)d : null);
}

// The groups of searches, kept in BepInEx's config folder: outlier-search-groups.txt, a line a search, the newest first. FM keeps its searches
// without them. Deleting the file gives every search FM's own "Match" again. Log: "searchgroups:".
internal static class GroupStore
{
    private const int Most = 80;
    private static string FilePath => Path.Combine(Paths.ConfigPath, "outlier-search-groups.txt");
    private static List<AttributeGroups> _all;
    private static AttributeGroups _now;                         // what Edit Search shows, not yet kept
    private static int _notes;
    internal static int Version { get; private set; }
    private static void Note(string s) { if (_notes++ < 12) Out.Line("searchgroups: " + s); }

    private static List<AttributeGroups> All
    {
        get
        {
            if (_all != null) return _all;
            _all = new();
            try { if (File.Exists(FilePath)) _all = File.ReadAllLines(FilePath).Select(AttributeGroups.Read).Where(g => g != null).Take(Most).ToList(); }
            catch (Exception e) { Note("the groups could not be read: " + Settings.FirstLine(e.Message)); }
            if (_all.Count > 0) Note($"{_all.Count} searches with groups kept from before");
            return _all;
        }
    }

    internal static bool Any => _now != null || All.Count > 0;

    // The groups this search was made with; null: FM's search as it stands
    internal static AttributeGroups Find(IReadOnlyList<AttributeGroups.Says> fm, int? match) =>
        _now != null && _now.Same(fm, match) ? _now : All.FirstOrDefault(g => g.Same(fm, match)) is { } kept ? AttributeGroups.Read(kept.Keep()) : null;

    internal static void Shown(AttributeGroups g)
    {
        string line = g.Rules.Count == 0 ? null : g.Keep();
        if (line == _now?.Keep()) return;
        _now = line == null ? null : AttributeGroups.Read(line); Version++;
    }

    // What is shown is kept: the page closes, or something beside its attributes is pressed ("Save or load", "Apply")
    internal static void Keep()
    {
        if (_now == null) return;
        string line = _now.Keep(); var says = _now.Rules.Select(r => new AttributeGroups.Says(r.Name, r.How, r.Value, r.To, r.On)).ToList(); int match = _now.Match;
        bool had = All.Count > 0 && All[0].Keep() == line;
        if (had || _now.Plain && !All.Any(g => g.Same(says, match))) return;
        All.RemoveAll(g => g.Same(says, match));
        if (!_now.Plain) All.Insert(0, AttributeGroups.Read(line));
        if (All.Count > Most) All.RemoveRange(Most, All.Count - Most);
        Version++;
        try { File.WriteAllLines(FilePath + ".new", All.Select(g => g.Keep())); File.Move(FilePath + ".new", FilePath, true); Note($"kept: {_now.InWords()} (FM is asked for {match})"); }
        catch (Exception e) { Note("the groups could not be kept: " + Settings.FirstLine(e.Message)); }
    }

    internal static void Gone() { if (_now == null) return; _now = null; Version++; }
}
