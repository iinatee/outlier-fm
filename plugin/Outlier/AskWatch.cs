using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// For the log: has FM gone quiet? (the owner's 0.12.0 session, 23 Dec 04:49:56: after a Continue most asks that need names beside
// them stayed unanswered for 20 s, among thousands that were answered as ever, and nothing said so.) So it goes by kind of ask,
// not by number: a kind (its path) FM has answered before in this session, asked again and not answered once. What is asked in
// one stretch of 10 s is judged at the end of the next, so an answer that takes a moment is no silence. Asks let go of at once
// (Early: a card closed, a page left) don't count; those a page gave up on do. One line when it begins, with the kinds, and one when it ends. No Unity here: it is tested.
internal sealed class AskWatch
{
    internal const float Every = 10f;
    internal const double Early = 2.0;       // seconds within which an ask let go of says nothing about FM
    private const int Many = 15, Few = 6, Most = 8;      // kinds unanswered: enough alone; enough where they are a third of all; lines

    internal sealed class Kind { public string Path; public bool Named; public int Sent, Came, Dropped; }

    private Dictionary<(string, bool), Kind> _now = new(), _before = new();
    private readonly HashSet<(string, bool)> _known = new(), _quiet = new();   // answered once this session; gone quiet in the silence under way
    private float _turnAt = -1f, _since = -1f;
    private int _said;

    // The kind an ask belongs to in this stretch. named: asked with names beside it
    public Kind Of(string path, bool named)
    {
        if (!_now.TryGetValue((path, named), out var k)) _now[(path, named)] = k = new Kind { Path = path, Named = named };
        return k;
    }

    // Called every frame; a line for the log, or null
    public string Turn(float now)
    {
        if (_turnAt < 0f) _turnAt = now + Every;
        if (now < _turnAt) return null;
        _turnAt = now + Every;
        var asked = _before.Values.Where(k => k.Sent > k.Dropped && _known.Contains((k.Path, k.Named))).ToList();
        var open = asked.Where(k => k.Came == 0).ToList();
        foreach (var k in _before.Values) if (k.Came > 0) _known.Add((k.Path, k.Named));
        (_before, _now) = (_now, _before);
        _now.Clear();
        bool quiet = open.Count >= Many || open.Count >= Few && open.Count * 3 >= asked.Count;
        // it ends with the kinds that went quiet, not with others that were answered all along
        int again = asked.Count(k => _quiet.Contains((k.Path, k.Named))), came = asked.Count(k => k.Came > 0 && _quiet.Contains((k.Path, k.Named)));
        if (quiet) foreach (var k in open) _quiet.Add((k.Path, k.Named));
        if (quiet && _since < 0f)
        {
            _since = now - 2 * Every;
            if (_said++ >= Most) return null;
            return $"asks: FM left {open.Count} of {asked.Count} kinds unanswered that it answered before ({open.Count(k => k.Named)} of them asked with names beside them), from about {2 * Every:0} s ago: "
                + string.Join(", ", open.OrderByDescending(k => k.Sent).Take(12).Select(k => k.Path)) + (open.Count > 12 ? "..." : "");
        }
        if (quiet || _since < 0f || again < Few || came * 2 < again) return null;
        float lasted = now - 2 * Every - _since;
        _since = -1f; _quiet.Clear();
        return _said > Most ? null : $"asks: FM answers those again, after about {lasted:0} s";
    }
}
