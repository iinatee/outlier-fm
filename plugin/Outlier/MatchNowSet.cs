using System;
using System.Collections.Generic;
using System.Linq;
using SI.Bindable;
using UnityEngine;

namespace Outlier;

// Staff advice about one of theirs that is set already (0.21.5 offered "Do it" for a man who was being marked tightly, as Team News no longer does since
// 0.21.4): what is set for each of them is asked of the match's tactic, and only while such a piece of advice is the one in the dugout's tile.
internal static partial class MatchNow
{
    internal sealed class Told4 { public readonly Named P = new(); public readonly int[] Set = { -1, -1, -1, -1 }; }

    internal sealed class SetFor
    {
        private readonly Feed<Told4> _men; private readonly Pulse _list; private readonly ClubAsk _tactic = new(Part) { Stays = true };
        public SetFor(Match m)
        {
            ClubAsk.Place at = m.At; _list = new Pulse(Part, "who has instructions", 5f, m.At);
            _men = new("instructions against theirs", 3f, () => at, (a, u, row) => { var o = new Told4(); a.Named(row, "Player", o.P); for (int i = 0; i < 4; i++) { int k = i; u.Num(row, OppoRule.Kinds[k].Path, n => o.Set[k] = (int)n); } return o; });
            bool had = false;
            _tactic.Ask(m.V, "Tactic", v =>
            {
                if (had || v.Get() == null || Fm.Rewrap(v) is not { } t) return; had = true; at = ClubAsk.PlaceOf(null, m.Ours, null, null, null, ("match", m.V), ("tactic", t));
                _list.List(t, "NextOppositionInstructions.OppositionPredictedLineupInstructions", l => _men.Come(l), at, 14);
            }, false, m.At);
        }
        public void Tick(Match m, float now, long until, bool seen) { _tactic.Pump(until); _list.Tick(now, until, m, seen); _men.Tick(now, until, m, seen); }
        public bool Known => _men.Rows.Count > 0;
        public bool Has(string tip) => OppoRule.Follows(tip, _men.Rows.Select(o => (o.P.Name, o.Set))) == true;
        public void End() { _tactic.End(); _list.End(); _men.End(); }
    }

    // Whether what the dugout asks for is so already. null: not read yet, for a second and a half at the most. Once read it is kept, and read on only while it is asked for
    private static bool? IsSet(Match m, string tip)
    {
        if (OppoRule.Asks(tip) == null) { m.SetAt = -1; return false; }
        float now = Time.realtimeSinceStartup; m.Set ??= new SetFor(m); if (m.SetAt < 0) m.SetAt = now; m.Set.Tick(m, now, Idle.ForPage(1), true);
        return m.Set.Known || now - m.SetAt > 1.5f ? m.Set.Has(tip) : null;
    }
}
