using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// What Cancel puts back on the roles and the player instructions (CardCancel.cs), without FM or Unity. FM gives every choice to the
// tactic at once, so the choices are written down before the first press, and Cancel makes those that differ again, the way the user
// would: whose roles these are first (the position's or the player's own), then the role, then the instructions. A role brings
// instructions of its own, so what differs after each step is looked at afresh.
internal sealed class CancelRule
{
    internal enum Step { Whose, Role, Instruction }

    // Key: which list on the card. At: the choice that is set, -1 for none. Of: how many there are. Free: whether the user may choose
    internal readonly record struct Choice(string Key, Step Step, int At, int Of, bool Free);

    private readonly Dictionary<string, (int At, int Of)> _was = new();

    public bool Known => _was.Count > 0;

    public bool Has(string key) => _was.ContainsKey(key);

    public void Clear() => _was.Clear();

    // At a press, before it does anything. A list FM had not filled at the press before is taken now
    public void Look(IEnumerable<Choice> now)
    {
        foreach (var c in now) if (c.Of > 0) _was.TryAdd(c.Key, (c.At, c.Of));
    }

    // What to set now; nothing when all is as it was
    public List<Choice> Next(IReadOnlyList<Choice> now)
    {
        foreach (var step in new[] { Step.Whose, Step.Role, Step.Instruction })
        {
            var todo = now.Where(c => c.Step == step && c.Free && _was.TryGetValue(c.Key, out var w) && w.At >= 0 && w.At != c.At && w.At < c.Of)
                          .Select(c => c with { At = _was[c.Key].At }).ToList();
            if (todo.Count > 0) return todo;
        }
        return new List<Choice>();
    }

    // What differs from how it was, whether it can be set or not: none was chosen, the list is shorter now, or it is not the user's to
    // choose any more. Asked when Next has nothing more to set, so that Cancel never says "as it was" when it isn't
    public List<Choice> Left(IReadOnlyList<Choice> now) =>
        now.Where(c => c.Of > 0 && _was.TryGetValue(c.Key, out var w) && w.At != c.At).Select(c => c with { At = _was[c.Key].At }).ToList();

    // A list that was written down stands empty, or is gone: FM has made it anew and not filled it yet
    internal bool Empty(IReadOnlyList<Choice> now) => _was.Keys.Any(k => !now.Any(n => n.Key == k && n.Of > 0));

    // While Cancel works: may the next step be taken? asked: what the last step set. still: how long nothing on the card has changed; looks:
    // how often it was looked at since that step. A choice FM has taken needs no waiting, but whose roles these are, and a role, change
    // other choices after them, so those get a few frames more. One FM hasn't taken gets the time it had before 0.17.
    internal const float Rest = 0.35f, After = 0.06f;
    internal static bool May(IReadOnlyList<Choice> asked, IReadOnlyList<Choice> now, float still, int looks)
    {
        if (asked.Count == 0) return true;
        if (!asked.All(a => now.Any(n => n.Key == a.Key && n.At == a.At))) return still >= Rest;
        return asked.All(a => a.Step == Step.Instruction) ? looks >= 2 : looks >= 3 && still >= After;
    }

    // The card on its way out, and how clear it still is when `t` of that is done: quick at first, so that the press is answered at once
    internal const float FadeOut = 0.11f;
    internal static float Seen(float t) => t <= 0 ? 1f : t >= 1 ? 0f : (1f - t) * (1f - t);
}
