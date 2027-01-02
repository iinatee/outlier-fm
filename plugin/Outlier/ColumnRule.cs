using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// The columns of Outlier's own lists, chosen by the player (owner 29 Dec 2026 19:12: "I'd like to be able to right click and add/remove columns at will throughout outlier screens, such
// as this. You could use columns already available within the game for this, as well as custom columns such as in the player database."). Here, without Unity or FM types (ColumnTests):
// what a column is, which of them a list shows and in what order, how wide each is in the room there is, and the lines the choice is kept as (ColumnStore has the file).
// ColumnMenu draws the menu, PlayerCols lists the columns there are of any player, ColumnRead asks FM for them.

// How a column's value is asked for and written. Page: the list draws it itself
internal enum ColAs { Page, Text, Number, Two, Percent, Attribute, Stars, Grow, Money, Range, Left, Clubs, Missed, Sharp, Date, Score, Stat, Sum, Height }

internal sealed class ListCol
{
    public string Key = "", Name = "", Head = "", Group = "";      // Head: over the column; Name: in the menu, and under the mouse where the heading is a shorter one
    public float Want, Least, Grows;                               // how wide it is where there is room, and at the least; Grows: its share of what is left over
    public ColAs As = ColAs.Page; public string Path = "", Also = "", Sort = "";      // Path: FM's; Also: a second one of FM's it needs; Sort: the list's own way of sorting by it
    public sbyte Align = -1; public float Most;                    // Most: no wider than this once the player has chosen the columns (0: ColumnRule.Plenty)
    public bool Low;                                               // the lowest is the best: it comes first in a list sorted by it
    public string Tells = "";                                      // a line about it, under the mouse
    public string Heading => Head == "" ? Name : Head;
    public bool Stays; public int Goes;                            // Stays: never put away (ColList); Goes: waits before the others where there isn't room for all, the highest first
    public ListCol As_(float want, float least, float grows = 0) { var c = (ListCol)MemberwiseClone(); c.Want = want; c.Least = least; c.Grows = grows; return c; }
    // Where it stands in its column: figures in the middle, under a heading that is in the middle too (owner 1 Jan 2027, on 0.56.0: "Can you centre the headings."); words, faces and crests from the left on
    public sbyte Stands => Align > 0 ? (sbyte)0 : Align;
    public ListCol At(sbyte align) { var c = (ListCol)MemberwiseClone(); c.Align = align; return c; }
}

// What stands in a row under a column. Num: what the list is sorted by, where it is a figure
internal sealed class ColVal
{
    public string Text = ""; public double Num = double.NaN; public uint? Ink; public DealRule.Stars Stars;
    public string Key => Stars.Known ? Stars.Key : Text + Ink;
    public bool Any => Text is not ("" or "-") || Stars.Known;
}

// One of Outlier's lists: every column it can show, those it comes with, and the one that always stays, first
internal sealed class ColList
{
    public readonly string Id, First; public readonly ListCol[] All; public readonly string[] Standard; private readonly Dictionary<string, ListCol> _of;
    // first: the one that stays, where the list doesn't begin with it; it stands where it stood then, and the others may go before it
    public readonly bool Leads; public ColList(string id, string[] standard, IEnumerable<ListCol> all, string first = null)
    {
        Id = id; Standard = standard; First = first ?? standard[0]; Leads = First == standard[0]; var seen = new HashSet<string>(); All = all.Where(c => seen.Add(c.Key)).ToArray(); _of = All.ToDictionary(c => c.Key);      // a list's own column goes before one of the same name for any player
        foreach (string s in standard) if (!_of.ContainsKey(s)) throw new ArgumentException($"{id} has no column {s}"); _of[First].Stays = true;
    }
    public ListCol Of(string key) => key != null && _of.TryGetValue(key, out var c) ? c : null;
    public IEnumerable<string> Groups => All.Where(c => c.Key != First).Select(c => c.Group).Distinct();
}

// A column where it stands
internal readonly record struct ColAt(ListCol C, float X, float W);

internal static class ColumnRule
{
    // Where the columns stand in a room: each as wide as it would like, or all of them nearer to their least by the same share. What is left over goes to those that grow; once the names have
    // plenty, between the columns and then at the right, so that a short list doesn't leave its figures at the far side. Where even the least is too much (a smaller window than the one they were chosen in)
    // the last ones wait: they are kept, and come back with the room
    internal const float Plenty = 420, Between = 56;
    internal static float Least(IEnumerable<ListCol> cols, float gap) { float w = -gap; foreach (var c in cols) w += c.Least + gap; return w; }
    internal static bool Fits(IEnumerable<ListCol> cols, float width, float gap) => Least(cols, gap) <= width + 0.01f;
    internal static List<ColAt> Fit(IEnumerable<ListCol> all, float width, float gap, bool standard = true)
    {
        var cols = all.ToList(); while (cols.Count > 1 && !Fits(cols, width, gap)) { int most = cols.Max(c => c.Goes), i = most > 0 ? cols.FindIndex(c => c.Goes == most) : cols.FindLastIndex(c => !c.Stays); cols.RemoveAt(i < 0 ? cols.Count - 1 : i); } if (cols.Count == 0) return new();
        float gaps = gap * (cols.Count - 1), want = cols.Sum(c => c.Want), least = cols.Sum(c => c.Least), room = Math.Max(0, width - gaps); var w = new float[cols.Count];
        if (want > room) { float k = want - least < 0.01f ? 0 : Math.Clamp((room - least) / (want - least), 0, 1); for (int i = 0; i < w.Length; i++) w[i] = (float)Math.Floor(cols[i].Least + (cols[i].Want - cols[i].Least) * k); if (cols.Count == 1) w[0] = Math.Min(w[0], width); }
        else
        {
            float more = room - want, grow = cols.Sum(c => c.Grows); for (int i = 0; i < w.Length; i++) w[i] = cols[i].Want + (grow > 0 ? (float)Math.Floor(more * cols[i].Grows / grow) : 0);
            if (!standard && cols.Count > 1)
            {
                float over = 0; for (int i = 0; i < w.Length; i++) { float most = Math.Max(cols[i].Want, cols[i].Most > 0 ? cols[i].Most : Plenty); if (cols[i].Grows > 0 && w[i] > most) { over += w[i] - most; w[i] = most; } }
                gap += Math.Min(Between, (float)Math.Floor(over / (cols.Count - 1)));
            }
        }
        var o = new List<ColAt>(); float x = 0; for (int i = 0; i < w.Length; i++) { o.Add(new(cols[i], x, w[i])); x += w[i] + gap; } return o;
    }
    // The column at a place, the gap after it being its own; "" left of all or right of the last one's end
    internal static string At(IReadOnlyList<ColAt> cols, float x) { for (int i = 0; i < cols.Count; i++) if (x >= cols[i].X && x < (i + 1 < cols.Count ? cols[i + 1].X : cols[i].X + cols[i].W + 14)) return cols[i].C.Key; return ""; }

    // Where a heading that is carried lands: before which column ("": after the last), and where the line for that stands; null: where it is already. Nothing goes before a first one that stays
    internal static (string Before, float X) Lands(IReadOnlyList<Grip> all, string key, float x)
    {
        int from = -1, to = 0; for (int i = 0; i < all.Count; i++) { if (all[i].Key == key) from = i; if (x > all[i].X + all[i].W / 2) to = i + 1; } if (from < 0) return (null, 0); if (to == 0 && all[0].Stays) to = 1;
        if (to == from || to == from + 1) return (null, 0); return to < all.Count ? (all[to].Key, to == 0 ? all[0].X : (all[to - 1].X + all[to - 1].W + all[to].X) / 2) : ("", all[^1].X + all[^1].W);
    }

    // ---- sorted by a column of any player

    internal const string By = "col:";
    // turned: the other way round; what isn't known stays at the foot
    internal static List<T> Sorted<T>(IEnumerable<T> all, Func<T, ColVal> of, bool low, bool turned = false)
    {
        if (turned) low = !low;
        var l = all.Select(m => (M: m, V: of(m))).ToList(); bool figures = l.Any(q => q.V != null && !double.IsNaN(q.V.Num));
        if (!figures) { var w = l.OrderBy(q => q.V is { Any: true } ? 0 : 1); return (turned ? w.ThenByDescending(q => q.V?.Text ?? "", StringComparer.CurrentCulture) : w.ThenBy(q => q.V?.Text ?? "", StringComparer.CurrentCulture)).Select(q => q.M).ToList(); }
        var o = l.OrderBy(q => q.V == null || double.IsNaN(q.V.Num) ? 1 : 0); return (low ? o.ThenBy(q => q.V?.Num ?? 0) : o.ThenByDescending(q => q.V?.Num ?? 0)).Select(q => q.M).ToList();
    }

    // "30/6/2029", "30.06.2029", "2029-06-30", "Jun 2029": something later is a higher number. NaN: no year in it
    internal static double Day(string s)
    {
        var p = System.Text.RegularExpressions.Regex.Matches(s ?? "", @"\d+").Select(m => int.Parse(m.Value.Length > 6 ? "0" : m.Value)).ToList(); int y = p.FindIndex(n => n is > 1900 and < 2200); if (y < 0) return double.NaN;
        double year = p[y]; if (p.Count < 3) return year * 372; int a = p[y == 0 ? 2 : 0], b = p[1]; if (b > 12) (a, b) = (b, a); return year * 372 + b * 31 + a;      // (as the month goes where the day can't: only the order counts)
    }
}

// Which columns each list shows: the player's own choice, by list. A list that isn't in it stands as it comes
internal sealed class ColumnBook
{
    private sealed class Choice { public List<string> Keys; public bool Alone; }
    private readonly Dictionary<string, Choice> _all = new(); private readonly List<string> _else = new();      // _else: lines of lists this version doesn't know
    public int Version;
    private readonly Dictionary<string, List<string>> _comes = new();
    // What a list shows until something is chosen, where that isn't always the same (DataCols)
    public void Comes(ColList l, List<string> keys) => _comes[l.Id] = keys;
    private IEnumerable<string> Standard(ColList l) => _comes.TryGetValue(l.Id, out var k) ? k : l.Standard;

    public bool Own(ColList l) => _all.TryGetValue(l.Id, out var c) && c.Keys != null;
    public bool Alone(ColList l) => _all.TryGetValue(l.Id, out var c) && c.Alone;                             // the panel beside the list is put away, and the list has its room
    // Never without the name, and never empty: what isn't known any more is passed over
    public List<ListCol> Shown(ColList l)
    {
        var o = new List<ListCol>(); if (l.Leads) o.Add(l.Of(l.First)); foreach (string k in _all.TryGetValue(l.Id, out var c) && c.Keys != null ? c.Keys : Standard(l)) if (l.Of(k) is { } col && !o.Contains(col)) o.Add(col); if (!o.Contains(l.Of(l.First))) o.Insert(0, l.Of(l.First)); return o;
    }
    public bool Has(ColList l, string key) => Shown(l).Exists(c => c.Key == key);

    private List<string> Keys(ColList l) => Shown(l).Select(c => c.Key).ToList();
    private void Set(ColList l, List<string> keys)
    {
        if (!_all.TryGetValue(l.Id, out var c)) _all[l.Id] = c = new(); c.Keys = keys.SequenceEqual(Standard(l)) ? null : keys; if (c.Keys == null && !c.Alone) _all.Remove(l.Id); Version++;
    }
    // A column put in after another one ("": as the last), or taken away. The first one stays
    public bool Turn(ColList l, string key, string beside = "")
    {
        if (l.Of(key) == null || key == l.First) return false; var k = Keys(l); if (!k.Remove(key)) { int at = k.IndexOf(beside ?? ""); k.Insert(at < 0 ? k.Count : at + 1, key); } Set(l, k); return true;
    }
    public bool Can(ColList l, string key, int by) { var k = Keys(l); int i = k.IndexOf(key), from = l.Leads ? 1 : 0; return i >= from && i + by >= from && i + by < k.Count; }
    public bool Move(ColList l, string key, int by) { if (!Can(l, key, by)) return false; var k = Keys(l); int i = k.IndexOf(key); k.RemoveAt(i); k.Insert(i + by, key); Set(l, k); return true; }
    public bool Put(ColList l, string key, string before)
    {
        var k = Keys(l); if (key == before || l.Leads && (key == l.First || before == l.First) || !k.Remove(key)) return false; int at = before == "" ? k.Count : k.IndexOf(before); if (at < 0) return false; k.Insert(at, key); Set(l, k); return true;
    }
    // All of them others at once (ColumnSets)
    public bool Choose(ColList l, IEnumerable<string> keys) { var k = keys.Where(q => l.Of(q) != null).Distinct().ToList(); if (!k.Contains(l.First)) k.Insert(0, l.First); if (k.SequenceEqual(Keys(l))) return false; Set(l, k); return true; }
    public void Reset(ColList l) { if (_all.Remove(l.Id)) Version++; }
    public void Side(ColList l) { if (!_all.TryGetValue(l.Id, out var c)) _all[l.Id] = c = new(); c.Alone = !c.Alone; if (c.Keys == null && !c.Alone) _all.Remove(l.Id); Version++; }

    // A list now comes with another column in the place of one: a choice from before gets it there too. One that has both, or not the old one, stays
    public void Swap(ColList l, string old, string now)
    {
        if (!_all.TryGetValue(l.Id, out var c) || c.Keys == null || l.Of(now) == null || c.Keys.Contains(now)) return; int i = c.Keys.IndexOf(old); if (i < 0) return; var k = new List<string>(c.Keys) { [i] = now }; Set(l, k);
    }

    // "individual|name,position,rating" and "|alone" after it; the keys left out where only the panel is put away
    public string Write() => string.Concat(_all.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => p.Key + "|" + string.Join(",", p.Value.Keys ?? new()) + (p.Value.Alone ? "|alone" : "") + "\n").Concat(_else.Select(s => s + "\n")));
    public static ColumnBook Read(string text, IEnumerable<string> lists)
    {
        var b = new ColumnBook(); var known = new HashSet<string>(lists); foreach (string raw in (text ?? "").Split('\n'))
        {
            string s = raw.Trim(); if (s == "" || s[0] == '#' || s.Length > 4000) continue; var p = s.Split('|'); if (p.Length < 2 || p[0] == "") continue; if (!known.Contains(p[0])) { if (b._else.Count < 40) b._else.Add(s); continue; }
            var keys = p[1].Split(',').Select(k => k.Trim()).Where(k => k != "").Distinct().ToList(); b._all[p[0]] = new Choice { Keys = keys.Count == 0 ? null : keys, Alone = p.Length > 2 && p[2].Trim() == "alone" };
        }
        return b;
    }
}
