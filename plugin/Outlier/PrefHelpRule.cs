using System.Collections.Generic;

namespace Outlier;

// Which setting of FM's Preferences the mouse is on, and which of FM's explanations belongs to it (PrefHelp.cs). No Unity types: E is an element.
internal static class PrefHelpRule
{
    internal interface ITree<E> where E : class
    {
        E Parent(E e);
        List<E> Names(E e);                    // the names of settings in it (preferences.py `NAME`), itself one of them if it is one
        List<E> Abouts(E e);                   // the explanations in it (`ABOUT`)
    }

    // From the element under the mouse up to `top`: the first name met is the setting's. The first explanation met is its own if it stands with the same
    // name, or if no name is nearer to it than what holds both (one line for all the rows of a group). An explanation that has a name of its own nearby is a
    // neighbour's, and of several none is said.
    internal static (E Name, E About) Of<E>(ITree<E> t, E at, E top) where E : class
    {
        E name = null, about = null, holds = null;
        for (E e = at; e != null && name == null; e = Equals(e, top) ? null : t.Parent(e)) if (t.Names(e) is { Count: > 0 } n) name = n[0];
        for (E e = at; e != null && about == null; e = Equals(e, top) ? null : t.Parent(e)) if (t.Abouts(e) is { Count: > 0 } a) { if (a.Count > 1) return (name, null); (about, holds) = (a[0], e); }
        if (name == null || about == null) return (name, null);
        E by = about; while (by != null && !Equals(by, holds) && t.Names(by).Count == 0) by = t.Parent(by);
        return by != null && (Equals(by, holds) || Equals(t.Names(by)[0], name)) ? (name, about) : (name, null);
    }
}
