using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// What can be chosen in one of FM's actions, as its menu has it, and which of it a decision on a player takes (FmOrder.cs). No FM types (tests: OrderRuleTests).
// "Add To Shortlist" and "Add to Not Interested List" do nothing themselves: FM asks for how long there, in a list (Indefinitely, 1 Month, 3 Months, ...). Our press on that
// button opened the list and left, so FM never heard of it (run of 0.59.0). The first in the list is the one without an end
internal static class OrderRule
{
    // FM is still telling it: nothing there yet, no words, or neither what it does nor what it opens
    internal static bool Comes(List<NxgnItem> l) => l.Count == 0 || l.Exists(Comes);
    private static bool Comes(NxgnItem i) => i.Text == "" || !i.Off && i.Event == 0 && i.Under.Count == 0 || i.Under.Exists(Comes);

    // Whether there is more than one thing to do it with: several shortlists, and not only how long
    internal static bool Asks(List<NxgnItem> l) => l.Count > 1 || l.Exists(i => i.Under.Exists(u => u.Under.Count > 0));

    // The entry to send, null where FM lets nothing be done. open: the name of what is open in FM, for where several are offered
    internal static NxgnItem Pick(List<NxgnItem> l, string open = "")
    {
        if (open != "" && l.Find(i => string.Equals(i.Text.Trim(), open.Trim(), StringComparison.OrdinalIgnoreCase)) is { } by && Of(by) is { } its) return its;
        return l.Select(Of).FirstOrDefault(x => x != null);
        NxgnItem Of(NxgnItem i) => i.Off ? null : i.Under.Count > 0 ? Pick(i.Under, open) : i.Goes ? i : null;
    }

    // The entry of one shortlist, by its name, at whatever depth FM has it. Nothing where FM names it in none: another list's is never taken for it
    internal static NxgnItem Named(List<NxgnItem> l, string name)
    {
        if (name.Trim() == "") return null;
        foreach (var i in l) { if (i.Off) continue; if (NxgnRule.Same(i.Text, name)) { var its = i.Under.Count > 0 ? Pick(i.Under) : i.Goes ? i : null; if (its != null) return its; } if (Named(i.Under, name) is { } below) return below; }
        return null;
    }
    // The entry to send for a shortlist that was chosen. open: it is the one that is open in FM, so that an action that names no shortlist is for it. Where FM offers several things and none has
    // the name, nothing: another shortlist is never filled, or emptied, by guess
    internal static NxgnItem Chosen(List<NxgnItem> l, string name, bool open) => Named(l, name) ?? (open && !Asks(l) ? Pick(l) : null);

    // How many have gone onto a shortlist, or off it, by how many it had and has. -1: FM hasn't said
    internal static int Moved(int had, int has, bool off) => had < 0 || has < 0 ? -1 : Math.Max(0, off ? had - has : has - had);
}
