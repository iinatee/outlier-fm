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
// shown, and every one was asked about again, two asks a dot. A new record of a player (or club) already in the table gets
// that one's entry and nothing is asked. Forget() ends that when FM's data may have moved on.
// 0.10.13: told by the player and club inside the record; the record itself holds the tile's figures too and is never equal
// to another (0.10.12 in the owner's game: 4,999 asked for, 0 known).
internal sealed class PointNames<TAsk>
{
    internal sealed class Who
    {
        internal IntPtr Key;
        internal object Ref;   // the first record; later ones of the same player are in _spare
        internal LinkedListNode<Who> At;
        internal object Id;
        public string Player, Team;
        internal readonly List<TAsk> Asks = new(2);
    }

    private readonly Dictionary<IntPtr, Who> _by = new();
    private readonly LinkedList<Who> _order = new();   // oldest first
    private readonly Dictionary<object, Who> _equal = new();
    private readonly Queue<(IntPtr Key, object Ref)> _spare = new();   // held: their addresses stay theirs
    private readonly int _cap, _askCap;
    private readonly Action<List<TAsk>> _release;
    private int _askLimit;

    public PointNames(int cap, int askCap, Action<List<TAsk>> release) { _cap = cap; _askCap = _askLimit = askCap; _release = release; }

    public int Count => _by.Count;
    public int Asks { get; private set; }
    public int Shared { get; private set; }

    // From here on a new record is asked about even if its player is known.
    public void Forget() => _equal.Clear();

    // The point's entry; isNew: just made, its name is to be asked for. id: who the record is of (null: not known).
    public Who Of(IntPtr key, object record, out bool isNew, Func<object> id = null)
    {
        isNew = !_by.TryGetValue(key, out var w);
        if (!isNew) return w;
        var known = id?.Invoke();
        if (known != null && _equal.TryGetValue(known, out w))
        {
            isNew = false;
            Shared++;
            _order.Remove(w.At);   // just read: it goes last
            _order.AddLast(w.At);
            _spare.Enqueue((key, record));
        }
        else
        {
            w = new Who { Id = known, Key = key, Ref = record };
            w.At = _order.AddLast(w);
            if (known != null) _equal[known] = w;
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
            if (w.Id != null && _equal.TryGetValue(w.Id, out var e) && e == w) _equal.Remove(w.Id);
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
