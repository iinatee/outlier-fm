using System;
using System.Collections.Generic;

namespace Outlier;

// 0.9.9: whose dot a graph's point is, by the address of FM's record of it. No Unity or FM types here (tested in Outlier.Tests).
//
// Until 0.9.8 the names lay in one table that was emptied whole at 4,000: a page of 25 player tiles is 1,400 dots, FM makes
// new records for all of them at every tick in the visuals band, and the third fill went past the limit half way, so the
// tiles read just before it lost their names and called every one of our players "Ours".
//  * A point holds its own entry (Who), so its name stays as long as the graph does, whatever goes from the table.
//  * An entry holds FM's record: the record's address can't be given to another player while the entry is in the table.
//  * At the cap the oldest quarter goes, never what was just read.
//  * FM's bindings (the asks) are let go oldest first once answered; one still waiting is kept until its entry goes.
internal sealed class PointNames<TAsk>
{
    internal sealed class Who
    {
        public IntPtr Key;
        public object Ref;
        public string Player, Team;
        internal readonly List<TAsk> Asks = new(2);
    }

    private readonly Dictionary<IntPtr, Who> _by = new();
    private readonly LinkedList<Who> _order = new();   // oldest first
    private readonly int _cap, _askCap;
    private readonly Action<List<TAsk>> _release;
    private int _askLimit;

    public PointNames(int cap, int askCap, Action<List<TAsk>> release) { _cap = cap; _askCap = _askLimit = askCap; _release = release; }

    public int Count => _by.Count;
    public int Asks { get; private set; }

    // The point's entry; isNew: just made, its name is to be asked for.
    public Who Of(IntPtr key, object record, out bool isNew)
    {
        isNew = !_by.TryGetValue(key, out var w);
        if (!isNew) return w;
        if (_by.Count >= _cap) DropOldest(Math.Max(1, _cap / 4));
        w = new Who { Key = key, Ref = record };
        _by[key] = w;
        _order.AddLast(w);
        return w;
    }

    public void Asked(Who w, TAsk ask)
    {
        w.Asks.Add(ask);
        Asks++;
        if (Asks <= _askLimit) return;
        List<TAsk> go = null;
        foreach (var o in _order)
        {
            if (Asks <= _askCap / 4) break;
            if (o.Asks.Count > 0 && !string.IsNullOrEmpty(o.Player) && !string.IsNullOrEmpty(o.Team)) Take(o, ref go);
        }
        _askLimit = Math.Max(_askCap, Asks + _askCap / 4);   // many still waiting: the table is not walked again at every ask
        if (go != null) _release(go);
    }

    private void DropOldest(int n)
    {
        List<TAsk> go = null;
        for (; n > 0 && _order.First != null; n--)
        {
            var w = _order.First.Value;
            _order.RemoveFirst();
            _by.Remove(w.Key);
            Take(w, ref go);
            w.Ref = null;
        }
        if (go != null) _release(go);
    }

    private void Take(Who w, ref List<TAsk> go)
    {
        if (w.Asks.Count == 0) return;
        (go ??= new()).AddRange(w.Asks);
        Asks -= w.Asks.Count;
        w.Asks.Clear();
    }
}
