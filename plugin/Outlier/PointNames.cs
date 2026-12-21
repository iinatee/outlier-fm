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
//  * At the cap a quarter goes: first the oldest spare records of known players, then the entries read longest ago.
//  * FM's bindings (the asks) are let go oldest first once answered; one still waiting is kept until its entry goes.
//
// 0.10.4 (0.10.0 run: a frame of 23 ms for a player tile, 5 ms before 0.9.9): FM makes new records every time a page is
// shown, and every one was asked about again, two asks a dot. A new record that FM calls equal to one in the table is the
// same player: it gets that one's entry and nothing is asked. Forget() ends that when FM's data may have moved on.
internal sealed class PointNames<TAsk>
{
    internal sealed class Who
    {
        internal IntPtr Key;
        internal object Ref;   // the first record; later equal ones are in _spare
        internal LinkedListNode<Who> At;
        internal int Hash;
        public string Player, Team;
        internal readonly List<TAsk> Asks = new(2);
    }

    private readonly Dictionary<IntPtr, Who> _by = new();
    private readonly LinkedList<Who> _order = new();   // oldest first
    private readonly Dictionary<int, Who> _equal = new();
    private readonly Queue<(IntPtr Key, object Ref)> _spare = new();   // held: their addresses stay theirs
    private readonly Func<object, object, bool> _same;
    private readonly int _cap, _askCap;
    private readonly Action<List<TAsk>> _release;
    private int _askLimit;

    public PointNames(int cap, int askCap, Action<List<TAsk>> release, Func<object, object, bool> same = null) { _same = same; _cap = cap; _askCap = _askLimit = askCap; _release = release; }

    public int Count => _by.Count;
    public int Asks { get; private set; }
    public int Shared { get; private set; }

    // From here on a new record is asked about even if an older one is equal to it.
    public void Forget() => _equal.Clear();

    // The point's entry; isNew: just made, its name is to be asked for. hash: of the record's contents (0: not known).
    public Who Of(IntPtr key, object record, out bool isNew, Func<int> hash = null)
    {
        isNew = !_by.TryGetValue(key, out var w);
        if (!isNew) return w;
        int hc = hash == null || _same == null ? 0 : hash();
        if (hc != 0 && _equal.TryGetValue(hc, out w) && _same(record, w.Ref))
        {
            isNew = false;
            Shared++;
            _order.Remove(w.At);   // just read: it goes last
            _order.AddLast(w.At);
            _spare.Enqueue((key, record));
        }
        else
        {
            w = new Who { Hash = hc, Key = key, Ref = record };
            w.At = _order.AddLast(w);
            if (hc != 0) _equal[hc] = w;
        }
        _by[key] = w;
        if (_by.Count > _cap) Drop(Math.Max(1, _cap / 4), w);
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

    private void Drop(int n, Who keep)
    {
        for (; n > 0 && _spare.Count > 0; n--) _by.Remove(_spare.Dequeue().Key);
        List<TAsk> go = null;
        for (; n > 0 && _order.First != null && _order.First.Value != keep; n--)
        {
            var w = _order.First.Value;
            _order.RemoveFirst();
            _by.Remove(w.Key);
            if (_equal.TryGetValue(w.Hash, out var e) && e == w) _equal.Remove(w.Hash);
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
