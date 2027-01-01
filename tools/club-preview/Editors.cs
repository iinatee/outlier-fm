using System.Collections.Generic;
using System.Linq;
using Outlier;

// The in-game editor's panel (EditorPlan.cs) in both widths: a club, its kits, a player, a member of staff
static class Editors
{
    internal static EdSection S(string name, int lines = -1) => new() { Name = name, Ref = name, Lines = lines };
    internal static EdSection With(string name, params EdSection[] beside) { var s = S(name); s.Beside.AddRange(beside); return s; }

    internal static List<EdSection> Club() => new() { S("Details"), With("Finances", S("General"), S("Other Income", 9), S("Debt and Loans", 1)),
        With("Transfer Clauses", S("Instalments", 0), S("Conditional Fees", 16), S("Sell On Clauses", 4), S("Other Clauses", 0), S("Buy Back Clauses", 2)), S("Affiliated Clubs", 3), S("Relationships", 12) };
    internal static List<EdSection> Kits() => new[] { "Home Kit", "Away Kit", "Third Kit", "Gk Home Kit", "Gk Away Kit", "Gk Third Kit" }.Select(n => { var s = S(n, 5); s.Parts.AddRange(new[] { "Shirt", "Text", "Icon", "Shorts", "Socks" }); return s; }).ToList();
    internal static List<EdSection> Attributes() => new() { S("Key Attributes"), S("Hidden Attributes"), S("Positions"), S("Player Traits", 2), S("Fitness"), S("Trained At", 1), S("Bans", 0), S("Injuries", 1) };
    internal static List<EdSection> Player() => new() { S("Details"), S("Additional Languages", 6), S("Other Nationalities", 1), S("Favourite People", 4), S("Favourite Clubs", 2), S("Disliked People", 0), S("Disliked Clubs", 1), S("Relationships", 8) };
    internal static List<EdSection> Staff() => new() { S("Key Attributes"), S("Hidden Attributes"), S("Staff Roles"), S("Formations"), S("Tactical Styles", 2) };

    internal static IEnumerable<(string, Bx)> Pages()
    {
        foreach (float w in new[] { 2034f, 1623f })
            foreach (var (name, all, kits, chosen) in new[] { ("club", Club(), false, "s2"), ("kits", Kits(), true, "s0"), ("player", Player(), false, "s1"), ("staff", Staff(), false, "s0"), ("attributes", Attributes(), false, "s0") })
                yield return ($"editor-{name}-{(w > 1800 ? "219" : "169")}", EditorPlan.Build(EditorPlan.Groups(all, kits), chosen, w));
    }
}
