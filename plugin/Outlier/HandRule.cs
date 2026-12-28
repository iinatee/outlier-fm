using System;

namespace Outlier;

// 0.13, Hand's rules: who takes a click, and so what the mouse shows over the things lying on it. No Unity types here (tests).
internal static class HandRule
{
    internal enum Role
    {
        None,       // takes no click: whatever is above it may
        Clicks,     // a click here does something
        Current,    // a switch's side or a tab that is open already: FM shows the plain arrow
    }

    // FM puts HasSIClickable on what listens for a click (SIClickable); the others are Unity's own kinds.
    internal static readonly string[] Takers = { "HasSIClickable", "unity-button", "unity-toggle", "unity-radio-button" };
    internal static readonly string[] Open = { "buttongroup__button--active", "navigation-tab-default-default--active-true" };

    // has: whether the element carries a class. idle: asked for a taker only, whether nothing happens on a (left) click after all
    internal static Role Of(Func<string, bool> has, Func<bool> idle)
    {
        bool takes = false;
        foreach (string c in Takers) if (has(c)) { takes = true; break; }
        if (!takes || idle()) return Role.None;
        foreach (string c in Open) if (has(c)) return Role.Current;
        return Role.Clicks;
    }

    // Outlier's menus and panels that stand on the panel's root lie outside FM's style sheets: no class says anything there.
    // top: the name of the root's child they are in
    internal static bool Outside(string top) => top != null && top.StartsWith("olr-", StringComparison.Ordinal);
}
