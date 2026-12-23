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
}
