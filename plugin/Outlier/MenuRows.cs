using System;
using System.Linq;
using SI.Bindable;
using SI.Core;

namespace Outlier;

// The entries of one of FM's menus (an action's "Items"), read from the records they are. FM makes the first ones flat (Text, ID, ChildList), but every entry of a list below them is wrapped:
// what it says and does stands in one more record in it, "RowData", with its own ChildList beside that one (read in FM's code, 27.2.1). Whoever is asked for "Text" of such an entry hears
// nothing: to 0.56.0 each trait, and each shortlist to add to, was a nameless row
internal static class MenuRows
{
    private static int _told;
    // Reads an entry and all below it. False where something in it has no name, or it neither does nor opens anything, so that FM may be asked for it as well
    internal static bool Fill(NxgnItem i, TypedValue v, int deep = 0)
    {
        try { In(i, v?.Get()?.TryCast<Record>(), deep, 0); } catch (Exception e) { if (_told++ < 4) Out.Line("menu rows: " + Hover.FirstLine(e.Message)); return false; }
        return Named(i) && (i.Under.Count > 0 || i.Event != 0 || i.Off);
    }
    private static bool Named(NxgnItem i) => i.Text != "" && i.Under.All(Named);
    private static void In(NxgnItem i, Record r, int deep, int wraps)
    {
        if (r == null || wraps > 2) return; string keys = "";
        foreach (var kv in r)
        {
            string key = Fm.PropName(kv.Key); var v = kv.Value; keys += " " + key;
            switch (key)
            {
                case "RowData": In(i, v?.Get()?.TryCast<Record>(), deep, wraps + 1); break;
                case "Text": case "DisplayValue": if (i.Text == "") i.Text = NowRule.Plain(ClubAsk.Str(v) ?? "") ?? ""; break;
                case "Disabled": i.Off = ClubAsk.Yes(v); break;
                case "ID": i.Id = Whole(ClubAsk.Number(v)); break;
                case "Event": i.Event = Whole(ClubAsk.Number(v)); break;
                case "ActionData": i.Data = v?.Get() == null ? null : Fm.Rewrap(v); break;
                case "ChildList":
                    if (deep > 3 || i.Under.Count > 0 || Fm.AsList(v) is not { } kids) break;
                    for (int n = 0; n < Fm.N(kids) && n < 200; n++) { var u = new NxgnItem(); i.Under.Add(u); Fill(u, Fm.AsTyped(kids[n]), deep + 1); }
                    break;
            }
        }
        if (wraps == 0 && i.Text == "" && _told++ < 4) Out.Line($"menu rows: an entry without a name, {deep} deep:{keys}");
    }
    // (an action's and an event's number: FM has them without a sign)
    internal static uint Whole(double n) => n is > 0 and <= uint.MaxValue ? (uint)n : n is < 0 and >= int.MinValue ? unchecked((uint)(int)n) : 0;
}
