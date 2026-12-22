using System;
using System.Collections.Generic;

namespace Outlier;

// Key Findings laid out for the width it has (16:9 check 2, 20 Dec 2026, dump c2kf: the screen's content is 1,671 units
// wide at 16:9 and about 2,252 at 21:9). Pure, so it is tested without the game: the build asks it how to lay out each
// part for its width, and the 21:9 screen comes out as it was (every rule below starts from what fits there).
internal static class KfFit
{
    // ---- the findings: panels a row

    // The 21:9 screen's five finding panels were 437 units wide, and a pizza's side names fit in that. Beside the main page
    // list (Rail.cs) they are 398: under OwnSize a pizza is fitted to its panel, its longest names on two lines where that
    // keeps it larger (FindingPizza). At 16:9 five panels of 322 are too narrow for either: three and two.
    public const float MinFinding = 390f, OwnSize = 430f;
    public static float PanelW(int perRow, float width) => width <= 0f ? 0f : (width - (perRow - 1) * Gap) / perRow;
    public const float Gap = 16f;   // between panels and between rows of panels

    // How many finding panels share a row, for content this wide: all of them where each keeps MinFinding; else as few
    // rows as that needs, the panels spread evenly over them (five at 16:9: three and two). Width 0 (not known): one row.
    public static int PerRow(int n, float width)
    {
        if (n <= 1 || width <= 0f) return Math.Max(n, 1);
        int fit = Math.Max(1, (int)((width + Gap) / (MinFinding + Gap)));
        if (fit >= n) return n;
        int rows = (n + fit - 1) / fit;
        return (n + rows - 1) / rows;
    }

    // ---- row 1: the team profile (pizza and tables) beside the summary

    public const float PizzaW = 440f, PizzaGap = 12f, TableGap = 14f, RowGap = 16f;
    public const float PanelPadX = 42f;     // a panel's 20 + 20 padding and 1 + 1 border
    public const float TablePadX = 22f;     // a table's 10 + 10 padding and 1 + 1 border
    public const float MinSummary = 480f;   // the summary's strongest and weakest chips on one line each
    public static readonly (float V, float A, float D) WideCols = (60f, 60f, 24f), NarrowCols = (52f, 58f, 18f);

    // The profile panel's width (0: the usual 1.6 : 1 split with the summary, as at 21:9) and its tables' value, average
    // and dot columns, for content this wide, this many tables beside the pizza and the widest of their names. Where the
    // split leaves a name less than it needs (16:9: 85 of about 125), the value columns narrow and the profile takes the
    // width its pizza and tables need, the summary the rest (at least MinSummary).
    public static (float ProfileW, (float V, float A, float D) Cols) Profile(float width, int tables, float nameNeed)
    {
        if (width <= 0f || tables <= 0) return (0f, WideCols);
        // both panels grow from their padding and border (flex basis 0), the profile 1.6 to the summary's 1
        float inner = (width - RowGap - 2f * PanelPadX) * 1.6f / 2.6f;
        float each = (inner - PizzaW - PizzaGap - (tables - 1) * TableGap) / tables;
        if (each - TablePadX - WideCols.V - WideCols.A - WideCols.D >= nameNeed) return (0f, WideCols);
        float need = PanelPadX + PizzaW + PizzaGap + (tables - 1) * TableGap
                     + tables * (TablePadX + nameNeed + NarrowCols.V + NarrowCols.A + NarrowCols.D);
        return ((float)Math.Ceiling(Math.Min(need, width - RowGap - MinSummary)), NarrowCols);
    }

    // ---- the squad data view

    // Its pinned heads while it scrolls (Nathan 21 Dec 23:02: a group's heading stood crammed against the column heads, the
    // next group's right under it). Which group's heading is pinned under the column heads: the last one whose own heading
    // has come up to where the rows left above it show no text any more (they end a gap above it, and the last SwapFoot
    // units of a row are its foot). From there the pinned heading is the new group's and that group's own heading in the
    // table is hidden: there is one heading at a time, always whole, never two under each other.
    // tops: each group heading's place in the table; at: the table's top against the top of the view (negative: scrolled).
    public const float PinHeadH = 30f, PinGroupH = 28f, GroupGap = 12f, SwapFoot = 9f;
    public static int PinnedGroup(float at, IReadOnlyList<float> tops)
    {
        int cur = 0;
        for (int i = 1; i < tops.Count; i++)
            if (at + tops[i] <= PinHeadH + PinGroupH + GroupGap + SwapFoot) cur = i; else break;
        return cur;
    }

    // Where the thin lines between the table's parts go, from its right edge: before the key measures, before the season's
    // figures, before STANDS OUT and before WEAK SPOT (not where STANDS OUT is so narrow that an unrated player's note
    // runs over both) and TEMPLATE. The parts are set apart by lines, not by boxes (Nathan 21 Dec 23:02).
    // The one before AGE stands right of that column's edge (Nathan 21 Dec 23:56: "2nd divider from the left could be
    // slightly to the right"; 22 Dec 01:36, with it 8 units in: "Better, divider slightly further right"). Measured in his
    // picture: a last percentile of two figures ends 4 units before the edge, a player's age starts 26 before the column's
    // end. The line is halfway between them, 17 from each; the word AGE then starts 10 after it, a 100 ends 10 before it.
    public const float NoteW = 260f;
    public static float AgeRule(float ageW) => Math.Max(0f, (ageW - 30f) / 2f);
    public static List<float> Rules(SquadSet set)
    {
        var at = new List<float>();
        float right = 0f;
        for (int i = set.Cols.Count - 1; i > 0; i--)
        {
            right += set.Cols[i].W;
            string id = set.Cols[i].Id, before = set.Cols[i - 1].Id;
            if (id == "low" && before == "top" && set.Cols[i - 1].W < NoteW) continue;
            if (before == "key") at.Add(right - AgeRule(set.Cols[i].W));
            else if (id == "key" || id == "top" || id == "low" || id == "template") at.Add(right);
        }
        return at;
    }

    public const float KeyW = 128f;   // one key measure: value, percentile bar and percentile
    public const float PlayerMin = 120f;

    // A column of the squad data view: its id and width (the player's is 0: it takes what is left).
    public readonly struct Col
    {
        public readonly string Id;
        public readonly float W;
        public Col(string id, float w) { Id = id; W = w; }
    }

    public sealed class SquadSet
    {
        public List<Col> Cols;
        public int KeyN;      // key measures shown
        public int TopN;      // STANDS OUT items shown
        public float TopItem; // each STANDS OUT item's width
        public float KeyCell = KeyW;   // each key measure's width
        public string Steps;  // what was given up, for the log ("" : nothing)

        public bool Has(string id) => Cols.Exists(c => c.Id == id);
        public float W(string id) => Cols.Find(c => c.Id == id).W;
        public float Fixed { get { float s = 0; foreach (var c in Cols) s += c.W; return s; } }
    }

    // The squad data view's columns for a table this wide inside (0: not known, all of them) whose longest name needs
    // playerNeed (picture and padding included). All of them where they fit (21:9: about 2,208 for 1,882 and the name);
    // else, in this order, until the name fits: TEMPLATE goes (each group's row names the template, and a lens shows in
    // the panel's head), APPS goes (MINS stays), AGE, MINS, AV RAT and SCORE narrow to their headers, STANDS OUT's two
    // items and WEAK SPOT narrow to their texts (the measures' names are at most "Interceptions"), STANDS OUT shows its
    // first item only, and the key measures go from five to four, then three.
    // template false (21 Dec: no lens on, so the column only repeated each group's heading): it isn't there to begin with,
    // and on a wide screen its room goes to the measures and the two verdict columns, not to a gap after the names.
    public static SquadSet Squad(float avail, float playerNeed, int keyN = 5, bool template = true)
    {
        var w = new Dictionary<string, float>
        {
            ["pos"] = 84f, ["key"] = keyN * KeyW, ["age"] = 56f, ["apps"] = 64f, ["mins"] = 76f, ["rating"] = 76f,
            ["score"] = 86f, ["top"] = 400f, ["low"] = 230f, ["template"] = 170f,
        };
        var order = new List<string> { "pos", "player", "key", "age", "apps", "mins", "rating", "score", "top", "low", "template" };
        if (!template) { order.Remove("template"); w.Remove("template"); }
        var set = new SquadSet { KeyN = keyN, TopN = 2, TopItem = 196f };
        var gave = new List<string>();
        float need = Math.Max(playerNeed, PlayerMin);
        float Sum() { float s = 0; foreach (var id in order) if (id != "player") s += w[id]; return s; }
        bool Fits() => avail <= 0f || Sum() + need <= avail;
        void Drop(string id) { order.Remove(id); w.Remove(id); }
        var steps = new (string What, Action Do)[]
        {
            ("template", () => Drop("template")),
            ("apps", () => Drop("apps")),
            ("numbers narrowed", () => { w["age"] = 50f; w["mins"] = 66f; w["rating"] = 68f; w["score"] = 66f; }),
            ("stands out and weak spot narrowed", () => { set.TopItem = 124f; w["top"] = 2 * 124f + 24f; w["low"] = 170f; }),
            ("one stands-out item", () => { set.TopN = 1; w["top"] = set.TopItem + 36f; }),
            ("four key measures", () => { set.KeyN = Math.Min(set.KeyN, 4); w["key"] = set.KeyN * KeyW; }),
            ("three key measures", () => { set.KeyN = Math.Min(set.KeyN, 3); w["key"] = set.KeyN * KeyW; }),
        };
        foreach (var (what, act) in steps)
        {
            if (Fits()) break;
            act();
            gave.Add(what);
        }
        if (!template && gave.Count == 0 && avail > 0f)
        {
            float spare = Math.Max(0f, avail - Sum() - need);
            float key = Math.Min(26f, spare * 0.4f / keyN), item = Math.Min(24f, spare * 0.2f / 2f), low = Math.Min(30f, spare * 0.1f);
            set.KeyCell = KeyW + key; w["key"] = keyN * set.KeyCell;
            set.TopItem += item; w["top"] += 2f * item; w["low"] += low;
        }
        set.Cols = order.ConvertAll(id => new Col(id, id == "player" ? 0f : w[id]));
        set.Steps = string.Join(", ", gave);
        return set;
    }
}
