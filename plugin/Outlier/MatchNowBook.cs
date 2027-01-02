using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// The match page's memory. FM gives a match in lists that come again and again, each time with nothing in it at first; what has been said once
// stays here until something else is said, so nothing on the page is ever blank between two of them (owner 23 Dec 2026 22:34: "The menu keeps
// flashing when playing the match"). It also keeps when each thing happened: FM's own list of incidents may be empty while a match is on. No
// Unity or FM types here (tests: MatchNowTests.cs).

// What FM has said about a player in one of its lists: NaN, "" and null where it hasn't
internal sealed class NowSaid
{
    public int No, Pos, Rec = -1; public Named P = new(); public string Shirt = "", Mood = "", Doing = "", Plays = "";
    public readonly double[] V = Enumerable.Repeat(double.NaN, NowRule.Count).ToArray();
    public double Rating = double.NaN, Total = double.NaN, Goals = double.NaN, Assists = double.NaN, On = double.NaN, Off = double.NaN, Fit = double.NaN, Sharp = double.NaN, MoodLevel = double.NaN;
    public bool? Yellow, Red, Hurt; public int Harm;
    public object Row, Who;                                                   // FM's own of it, and of the player
}

internal sealed class NowBook
{
    private readonly NowFacts _f;
    private readonly Dictionary<int, NowMan>[] _men = { new(), new() };
    private readonly Dictionary<(bool Home, int No, NowKind What), int> _had = new();
    private readonly List<(bool Home, int No, NowKind What, int Nth, int Minute)> _when = new();
    private readonly List<NowEvent> _told = new();
    private readonly HashSet<int>[] _on = new HashSet<int>[2];                // the eleven as last seen, by number
    private readonly Dictionary<int, int>[] _came = { new(), new() }, _went = { new(), new() };      // the minutes seen here; FM's own stand before them
    private readonly HashSet<int>[] _onSaid = { new(), new() }, _offSaid = { new(), new() };           // whose minute FM gave

    public NowBook(NowFacts f) { _f = f; }

    // The eleven as FM has them now. Fewer than seven, or one without his number yet: that list isn't all there
    public bool Pitch(bool home, IReadOnlyList<NowSaid> rows)
    {
        foreach (var r in rows) if (r.No > 0) Take(home, r);
        if (rows.Count < 7 || rows.Any(r => r.No <= 0)) return false;
        var s = _f.Of(home); var all = _men[home ? 0 : 1];
        var nos = rows.Select(r => r.No).ToList(); _made.RemoveAll(q => q.Home == home && (nos.Contains(q.On) || !nos.Contains(q.Off) || _f.Minute > q.At + 5)); foreach (var q in _made) if (q.Home == home) nos[nos.IndexOf(q.Off)] = q.On;      // FM's list is behind
        var on = nos.Select(n => all[n]).Distinct().OrderBy(NowRule.Stands).ThenBy(m => m.No).ToList();
        s.Men.Clear(); s.Men.AddRange(on.Take(11));
        s.Rest.Clear(); s.Rest.AddRange(all.Values.Except(s.Men).OrderBy(m => m.No));
        Swapped(home, s.Men.Select(m => m.No).ToHashSet());
        return true;
    }

    // A match that is over, all of a side's men at once: who began it and who came on (PastRule.Sort)
    public void Whole(bool home, IReadOnlyList<NowSaid> rows, HashSet<int> began, HashSet<int> unsaid)
    {
        foreach (var r in rows) if (r.No > 0) Take(home, r); var s = _f.Of(home); var all = _men[home ? 0 : 1].Values; foreach (var m in all) m.Came = unsaid.Contains(m.No);
        s.Men.Clear(); s.Men.AddRange(all.Where(m => began.Contains(m.No)).OrderBy(NowRule.Stands).ThenBy(m => m.No)); s.Rest.Clear(); s.Rest.AddRange(all.Where(m => !began.Contains(m.No)).OrderBy(m => m.No));
    }

    // Where the tactic has them, by number: with the ball and without. A man who comes on keeps what the one before him had until it is said of him. True: they stand in another order now
    public bool Lie(bool home, IEnumerable<(int No, int With, int Without)> places)
    {
        var all = _men[home ? 0 : 1]; foreach (var (no, with, without) in places) if (no > 0 && all.TryGetValue(no, out var m) && NowRule.Lies(m.Pos, with, without) is { } side) m.Lies = side;
        var s = _f.Of(home); var l = s.Men.OrderBy(NowRule.Stands).ThenBy(m => m.No).ToList(); if (l.SequenceEqual(s.Men)) return false; s.Men.Clear(); s.Men.AddRange(l); return true;
    }

    // A change known to be made before FM's list of those on the pitch has it: he stands in the other's place, and that list doesn't take it back while it still is the old one
    private readonly List<(bool Home, int Off, int On, int At)> _made = new();
    public bool Made(bool home, int off, int on)
    {
        var s = _f.Of(home); var all = _men[home ? 0 : 1]; int at = s.Men.FindIndex(m => m.No == off); if (at < 0 || !all.TryGetValue(on, out var comes) || s.Men.Contains(comes) || comes.Red) return false;
        var goes = s.Men[at]; s.Men[at] = comes; s.Rest.Remove(comes); s.Rest.Add(goes); s.Rest.Sort((a, b) => a.No.CompareTo(b.No));
        if (goes.Pos != 0) comes.Pos = goes.Pos; comes.Lies ??= goes.Lies; if (comes.Role == "") (comes.Role, comes.RoleId) = (goes.Role, goes.RoleId); _made.Add((home, off, on, _f.Minute)); Swapped(home, s.Men.Select(m => m.No).ToHashSet()); return true;
    }
    // The same from FM's own minutes, for a change nobody was seen to wait for, theirs too: who came on and isn't there, for as many who went off or are in FM's bar no more
    private void Changed(bool home, IReadOnlyList<NowSaid> rows)
    {
        var s = _f.Of(home); if (s.Men.Count < 7 || rows.Count < 14) return; var nos = rows.Select(r => r.No).ToHashSet(); if (nos.Contains(0)) return;
        var on = s.Rest.Where(m => m.On > 0 && !(m.Off > 0) && !m.Red && nos.Contains(m.No)).ToList(); var off = s.Men.Where(m => !m.Red && (m.Off > 0 || !nos.Contains(m.No))).ToList(); if (on.Count == 0 || on.Count != off.Count) return;
        for (int i = 0; i < on.Count; i++) { var goes = off.FirstOrDefault(q => q.Pos != 0 && q.Pos == on[i].Pos) ?? off[0]; off.Remove(goes); Made(home, goes.No, on[i].No); }
    }

    // Somebody new for somebody gone is a change of players. One gone alone, or one more, is FM's list still filling, or a red card
    private void Swapped(bool home, HashSet<int> now)
    {
        int i = home ? 0 : 1; var was = _on[i]; if (was == null) { _on[i] = now; return; }
        var came = now.Except(was).ToList(); var gone = was.Except(now).ToList();
        if (came.Count == 0) { if (now.Count > was.Count) _on[i] = now; return; }
        if (gone.Count < came.Count) { if (now.Count >= was.Count) _on[i] = now; return; }
        _on[i] = now; int at = Math.Max(1, _f.Minute);
        foreach (int no in came) _came[i].TryAdd(no, at);
        foreach (int no in gone) if (!(_men[i].TryGetValue(no, out var m) && m.Red)) _went[i].TryAdd(no, at);
        Timed(i);
    }
    private void Timed(int i)
    {
        // one change has one minute (the run of 0.53.0: on 11', off 10'): FM gives it for who comes on, counted from one, and hardly ever for who went off
        int Said(Dictionary<int, int> with, HashSet<int> said, int at, Func<NowMan, int> of) { foreach (var (no, then) in with) if (then == at && said.Contains(no) && _men[i].TryGetValue(no, out var m) && Math.Abs(of(m) - at) <= 2) return of(m); return 0; }
        foreach (var (no, at) in _came[i]) if (!_onSaid[i].Contains(no) && _men[i].TryGetValue(no, out var m)) { int fm = Said(_went[i], _offSaid[i], at, q => q.Off); if (fm > 0) m.On = fm; else if (m.On <= 0) m.On = at; }
        foreach (var (no, at) in _went[i]) if (!_offSaid[i].Contains(no) && _men[i].TryGetValue(no, out var m)) { int fm = Said(_came[i], _onSaid[i], at, q => q.On); if (fm > 0) m.Off = fm; else if (m.Off <= 0) m.Off = at; }
    }

    // All of a side's: their marks, who came on and who went off
    public void Squad(bool home, IReadOnlyList<NowSaid> rows) { foreach (var r in rows) if (r.No > 0) Take(home, r); Changed(home, rows); }

    private void Take(bool home, NowSaid r)
    {
        var all = _men[home ? 0 : 1];
        if (!all.TryGetValue(r.No, out var m)) all[r.No] = m = new NowMan { No = r.No, Home = home };
        if (r.P.Is || r.P.Ref != null && !m.P.Is) m.P = r.P;
        if (r.Shirt != "") m.Shirt = r.Shirt;
        if (r.Pos != 0) m.Pos = r.Pos;
        if (r.Rec >= 0) m.Rec = r.Rec; if (r.Who != null) m.Who = r.Who;
        for (int i = 0; i < m.V.Length; i++) if (!double.IsNaN(r.V[i])) m.V[i] = r.V[i];
        // the mark on FM's squad bar; that of its list of figures, which may be another, only where there is none
        if (NowRule.Mark(r.Rating) is > 0 and var mark) { m.Rating = mark; m.Marked = true; } else if (!m.Marked && NowRule.Mark(r.Total) is > 0 and var total) m.Rating = total;
        if (r.On > 0 || r.Off > 0) { int side = home ? 0 : 1; bool news = false; if (r.On > 0) { news |= _onSaid[side].Add(r.No) || m.On != (int)r.On; m.On = (int)r.On; } if (r.Off > 0) { news |= _offSaid[side].Add(r.No) || m.Off != (int)r.Off; m.Off = (int)r.Off; } if (news) Timed(side); }
        if (!double.IsNaN(r.Fit)) m.Fit = r.Fit; if (!double.IsNaN(r.Sharp)) m.Sharp = r.Sharp;
        if (!double.IsNaN(r.MoodLevel)) m.MoodLevel = (int)r.MoodLevel;
        if (r.Mood != "") { if (m.Mood != "" && m.Mood != r.Mood) m.Stirs++; m.Mood = r.Mood; }      // Stirs: how often it has changed while it was looked at
        if (r.Doing != "") m.Doing = r.Doing;
        if (r.Plays != "") m.Plays = r.Plays;
        if (r.Hurt == true) m.Hurt = true; if (r.Harm > 0) (m.Hurt, m.Harm) = (true, r.Harm);
        if (r.Goals >= 0) { m.Goals = (int)r.Goals; Count(home, m, NowKind.Goal, m.Goals); }
        if (r.Assists >= 0) m.Assists = (int)r.Assists;
        if (r.Yellow is { } y) { m.Yellow = y; Count(home, m, NowKind.Yellow, y ? 1 : 0); }
        if (r.Red is { } d) { m.Red = d; Count(home, m, NowKind.Red, d ? 1 : 0); }
    }

    // One more than there was happened just now; what there was as we first looked happened some time before
    private void Count(bool home, NowMan m, NowKind what, int n)
    {
        var k = (home, m.No, what); bool first = !_had.TryGetValue(k, out int had);
        if (!first && n == had) return;
        if (n < had) _when.RemoveAll(w => w.Home == home && w.No == m.No && w.What == what && w.Nth > n);      // taken back
        for (int i = had + 1; i <= n; i++) _when.Add((home, m.No, what, i, first && _f.Minute > 1 ? -1 : Math.Max(1, _f.Minute)));
        _had[k] = n;
    }

    // The same match, known from an earlier look at it: the minutes of what this one found done already
    public void Before(NowBook was)
    {
        for (int i = 0; i < 2; i++)
        {
            foreach (var (no, at) in was._came[i]) _came[i].TryAdd(no, at); foreach (var (no, at) in was._went[i]) _went[i].TryAdd(no, at);
            _onSaid[i].UnionWith(was._onSaid[i]); _offSaid[i].UnionWith(was._offSaid[i]);
            if (was._on[i] is { } then) { var now = _on[i]; _on[i] = then; if (now != null) Swapped(i == 0, now); }
            Known(i, was._men[i], was._f.Of(i == 0).Men); Timed(i);
        }
        foreach (var w in was._when)
        {
            if (w.Minute < 0) continue; int at = _when.FindIndex(q => q.Home == w.Home && q.No == w.No && q.What == w.What && q.Nth == w.Nth);
            if (at >= 0) { if (_when[at].Minute < 0) _when[at] = w; continue; }
            var k = (w.Home, w.No, w.What); if (_had.TryGetValue(k, out int had) && had < w.Nth) continue;      // taken back since
            _when.Add(w); _had[k] = Math.Max(had, w.Nth);
        }
    }

    // Who had gone off before this look at the match began is in none of FM's lists any more (0.22.0: off in the 11th minute, missing at full time)
    private void Known(int i, Dictionary<int, NowMan> was, IReadOnlyList<NowMan> then)
    {
        var all = _men[i];
        foreach (var (no, old) in was)
        {
            if (!all.TryGetValue(no, out var m)) { all[no] = old; continue; }
            if (!m.P.Is) m.P = old.P; if (m.Shirt == "") m.Shirt = old.Shirt; if (m.Pos == 0) m.Pos = old.Pos; m.Lies ??= old.Lies; if (m.Rec < 0) m.Rec = old.Rec; m.Who ??= old.Who;
            for (int k = 0; k < m.V.Length; k++) if (double.IsNaN(m.V[k])) m.V[k] = old.V[k];
            if (!(m.Rating > 0)) { m.Rating = old.Rating; m.Marked = old.Marked; }
            if (m.Off <= 0) m.Off = old.Off; if (m.On <= 0) m.On = old.On; if (m.Role == "") (m.Role, m.RoleId) = (old.Role, old.RoleId); if (m.Plays == "") m.Plays = old.Plays;
            if (double.IsNaN(m.Fit)) m.Fit = old.Fit; if (double.IsNaN(m.Sharp)) m.Sharp = old.Sharp; if (m.Mood == "") (m.Mood, m.MoodLevel) = (old.Mood, old.MoodLevel); m.Hurt |= old.Hurt; if (m.Harm == 0) m.Harm = old.Harm;
        }
        // nobody is on the pitch as far as FM's new lists say yet: those who were, until they do
        var s = _f.Of(i == 0); if (s.Men.Count == 0 && then.Count > 0) s.Men.AddRange(then.Select(m => all[m.No])); if (s.Men.Count > 0) { s.Rest.Clear(); s.Rest.AddRange(all.Values.Except(s.Men).OrderBy(m => m.No)); }
    }

    // FM's list of what happened to one side
    public void Told(bool home, IEnumerable<NowEvent> l) { _told.RemoveAll(e => e.Home == home); _told.AddRange(l.Where(e => e.Minute >= 0 && e.Who != "")); }

    // FM's own word for what it lists; what it doesn't, from the players; the changes from the minutes they came on
    public void Events()
    {
        var all = new List<NowEvent>(_told);
        foreach (bool home in new[] { true, false })
        {
            foreach (var g in _when.Where(w => w.Home == home).GroupBy(w => (w.No, w.What)))
            {
                var m = _men[home ? 0 : 1][g.Key.No];
                // a second yellow card is a red one in FM's list
                int known = _told.Count(e => e.Home == home && e.Who == m.Says && (e.Kind == g.Key.What || g.Key.What == NowKind.Goal && e.Kind == NowKind.Pen));
                foreach (var w in g.OrderBy(w => w.Nth).Skip(known)) if (w.Minute >= 0) all.Add(new NowEvent { Home = home, Minute = w.Minute, Kind = w.What, Who = m.Says });
            }
            all.AddRange(NowRule.Changes(_f.Of(home), home)); NowRule.Assisted(all, home, _men[home ? 0 : 1].Values);
        }
        _f.Events.Clear(); _f.Events.AddRange(all.OrderBy(e => e.Minute));
    }
}
