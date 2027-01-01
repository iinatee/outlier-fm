using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.Sheet;

namespace Outlier;

// The menu a right click on one of Outlier's lists opens (owner 29 Dec 2026 19:12: "right click and add/remove columns at will"): what can be done with the column that was pointed at, and
// every column there is, by kind, with a tick before those in the list. It stays open while columns are ticked, and goes with a press beside it.
// A list's page has a ColPick, sends every press that begins with "cols:" to Press, and adds Draw's tile last. No Unity types here (ColumnTests).
internal sealed class ColPick { public bool Open; public float X, Y; public string Col = "", Group = "", Last = ""; }      // Col: the column the right click was on; Group: the kind looked at; Last: the one ticked last, which the next one goes after

internal static class ColumnMenu
{
    internal const float W = 510, H = 470, RowH = 29, GroupW = 184; private const float TopH = 78, FootH = 48;

    // True: something of the list or the menu is another now. what: after "cols:"
    internal static bool Press(string what, ColumnBook book, ColList list, ColPick p, Func<float, string> at = null)
    {
        int c = what.IndexOf(':'); string verb = c < 0 ? what : what.Substring(0, c), of = c < 0 ? "" : what.Substring(c + 1);
        switch (verb)
        {
            case "open":
            {
                // where the pointer was, in the page: "812:64"
                var q = of.Split(':'); if (q.Length != 2 || !float.TryParse(q[0], System.Globalization.NumberStyles.Float, Inv, out p.X) || !float.TryParse(q[1], System.Globalization.NumberStyles.Float, Inv, out p.Y)) return false;
                p.Open = true; p.Last = ""; p.Col = at?.Invoke(p.X) ?? ""; if (list.Of(p.Col) == null) p.Col = ""; if (p.Group == "" || !Groups(list).Contains(p.Group)) p.Group = list.Of(p.Col) is { } col && col.Key != list.First ? col.Group : Groups(list)[0]; return true;
            }
            case "button": if (p.Open) { p.Open = false; return true; } return Press("open:" + of, book, list, p);
            case "stay": return false;
            case "close": p.Open = false; return true;
            case "group": p.Group = of; return true;
            case "turn": if (!book.Turn(list, of, book.Has(list, p.Last) ? p.Last : p.Col)) return false; if (book.Has(list, of)) p.Last = of; if (p.Col == of && !book.Has(list, of)) p.Col = ""; return true;
            case "drop": p.Open = false; book.Turn(list, of); return true;
            case "left": return book.Move(list, of, -1);
            case "right": return book.Move(list, of, 1);
            case "put": { p.Open = false; int q = of.IndexOf('>'); return q > 0 && book.Put(list, of.Substring(0, q), of.Substring(q + 1)); }
            // a ready-made set, as many of it as there is room for ("3:name,age,wage")
            case "set": { int q = of.IndexOf(':'); if (q < 0 || !book.Choose(list, of.Substring(q + 1).Split(','))) return false; p.Col = p.Last = ""; return true; }
            case "reset": book.Reset(list); p.Col = p.Last = ""; return true;
            case "side": book.Side(list); return true;
        }
        return false;
    }

    internal static List<string> Groups(ColList l) { var all = l.Groups.ToList(); var o = PlayerCols.Groups.Where(all.Contains).Concat(all.Where(g => !PlayerCols.Groups.Contains(g))).ToList(); if (ColumnSets.Of(l).Count > 0) o.Insert(0, ColumnSets.Group); return o; }

    // room: how wide the list's columns can be together; where: the places in the page a right click opens it at; side: what the panel beside the list is called ("player details"), "" where there is none
    internal static Bx Draw(float w, float h, ColumnBook book, ColList list, ColPick p, float room, float gap, string side = "", Func<float, float, bool> where = null)
    {
        if (!p.Open) return null; var on = book.Shown(list); float mh = Math.Min(H, h - 16), x = Math.Clamp(p.X, 8, Math.Max(8, w - W - 8)), y = Math.Clamp(p.Y + 6, 8, Math.Max(8, h - mh - 8));
        var page = new Bx { Key = "menu", W = w, H = h, Do = "cols:close", Alt = "cols:open", AltAt = (ax, ay) => (ax < x || ax > x + W || ay < y || ay > y + mh) && where?.Invoke(ax, ay) == true }; var b = page.Add(new Bx { X = x, Y = y, W = W, H = mh, Fill = Olr.Bar, Edge = Olr.EdgeStrong, Round = 8, Do = "cols:stay" }); const float iw = W - 2;

        // the column pointed at
        var col = list.Of(p.Col); bool own = col != null && col.Key != list.First && on.Contains(col);
        RecruitDraw.Head2(b, 14, 10, own ? col.Name : "Columns");
        if (own)
        {
            float bx = 14; void Act(string s, string act, bool can) { float bw = Wide(s, 13) + 24; if (can) RecruitDraw.Button(b, bx, 39, bw, s, act, h: 28); else { var q = b.Add(new Bx { X = bx, Y = 39, W = bw, H = 28, Edge = Olr.Edge, Round = 4 }); T(q, 0, 4, bw - 2, s, 13, Mute, false, 0); } bx += bw + 8; }
            Act("Remove column", "cols:drop:" + col.Key, true); Act("Move left", "cols:left:" + col.Key, book.Can(list, col.Key, -1)); Act("Move right", "cols:right:" + col.Key, book.Can(list, col.Key, 1));
        }
        else T(b, 14, 43, iw - 28, "Tick what to show, or take a set. Drag a heading to move it.", 13, Soft);
        Hair(b, 0, TopH - 1, iw, 0.12f);

        // the kinds, how many of each are in the list; then the columns of the one looked at
        float bh = mh - 2 - TopH - FootH; var groups = Groups(list); string group = groups.Contains(p.Group) ? p.Group : groups[0]; float gh = (float)Math.Floor(Math.Min(RowH, (bh - 8) / groups.Count));
        for (int i = 0; i < groups.Count; i++)
        {
            string g = groups[i]; bool here = g == group; int n = on.Count(c => c.Group == g && c.Key != list.First); var r = b.Add(new Bx { X = 5, Y = TopH + 4 + i * gh, W = GroupW - 9, H = gh, Round = 4, Fill = here ? Olr.Picked : null, Do = here ? null : "cols:group:" + g, Lit = !here });
            float top = (float)Math.Floor((gh - 19) / 2); T(r, 9, top, GroupW - 48, g, 13, here ? White : Txt, here); if (n > 0) T(r, GroupW - 37, top, 20, n.ToString(Inv), 12.5f, here ? White : Head, true, 1);
        }
        b.Add(new Bx { X = GroupW, Y = TopH, W = 1, H = bh, Fill = Line, FillA = 0.12f });
        var all = list.All.Where(c => c.Group == group && c.Key != list.First).ToList(); float lw = iw - GroupW - 9; bool full = false; var can = all.Select(c => { bool ok = on.Contains(c) || ColumnRule.Fits(on.Append(c), room, gap); full |= !ok; return ok; }).ToList();
        if (group == ColumnSets.Group)
        {
            var sets = ColumnSets.Of(list).Select(q => (q.Name, Keys: ColumnSets.Fitting(list, q.Keys, room, gap))).ToList(); string now = string.Join(",", on.Select(c => c.Key)); full = false;
            b.Add(new Bx
            {
                X = GroupW + 5, Y = TopH + 4, W = lw, H = bh - 8, Scrolls = true, Sig = "cols " + group, Rows = sets.Count, RowH = RowH, Holds = TrainingPeople.Said(sets.Select(q => q.Name + string.Join(",", q.Keys) + (string.Join(",", q.Keys) == now))),
                Row = i =>
                {
                    var (name, keys) = sets[i]; bool here = string.Join(",", keys) == now; var r = new Bx { Y = i * RowH, W = lw - 10, H = RowH, Round = 4, Do = here ? "cols:stay" : $"cols:set:{i}:{string.Join(",", keys)}", Lit = !here, Fill = here ? Olr.Picked : null, TipTitle = name, Tip = new() { ("", string.Join(", ", keys.Where(k => k != list.First).Select(k => list.Of(k).Name))) } };
                    string n = $"{keys.Count - 1} columns"; float nw = Wide(n, 12) + 4; T(r, 10, 5, lw - 10 - 28 - nw, name, 13, here ? White : Txt, here); T(r, lw - 18 - nw, 6, nw, n, 12, Mute, false, 1); return r;
                },
            });
        }
        else b.Add(new Bx
        {
            X = GroupW + 5, Y = TopH + 4, W = lw, H = bh - 8, Scrolls = true, Sig = "cols " + group, Rows = all.Count, RowH = RowH, Holds = TrainingPeople.Said(all.Select((c, i) => c.Key + on.Contains(c) + can[i])),
            Row = i =>
            {
                var c = all[i]; bool has = on.Contains(c), ok = can[i]; var r = new Bx { Y = i * RowH, W = lw - 10, H = RowH, Round = 4, Do = ok ? "cols:turn:" + c.Key : "cols:stay", Lit = ok };
                var t = r.Add(new Bx { X = 8, Y = 7, W = 15, H = 15, Round = 3, Edge = has ? Olr.Accent : ok ? Olr.EdgeStrong : Olr.Edge, Fill = has ? Olr.Accent : null, Sig = has ? "tick" : "" }); if (has) t.Draw = d => d.Path(new[] { 3f, 7f, 6f, 10f, 11f, 4f }, Olr.Bar, 1, 2);
                float hw = c.Heading == c.Name ? 0 : Wide(c.Heading, 12) + 4; T(r, 32, 5, lw - 10 - 40 - hw - (hw > 0 ? 8 : 0), TrainingPlan.Fitted(c.Name, lw - 10 - 44 - hw - (hw > 0 ? 8 : 0)), 13, ok ? has ? White : Txt : Mute); if (hw > 0) T(r, lw - 18 - hw, 6, hw, c.Heading, 12, Mute, false, 1);
                return r;
            },
        });

        // the way back, and more room
        float fy = mh - 2 - FootH; Hair(b, 0, fy, iw, 0.12f); float fx = iw - 12;
        void Foot(string s, string act) { float bw = Wide(s, 13) + 24; fx -= bw; RecruitDraw.Button(b, fx, fy + 10, bw, s, act, h: 28); fx -= 8; }
        if (book.Own(list)) Foot("Reset columns", "cols:reset"); if (side != "") Foot((book.Alone(list) ? "Show " : "Hide ") + side, "cols:side");
        if (full)
        {
            float tx = 14 + Wide((own ? col.Name : "Columns").ToUpperInvariant(), 16, true) * 0.86f + 18, tw = iw - 14 - tx; string s = side != "" && !book.Alone(list) ? $"No room for more: hide the {side.Substring(side.LastIndexOf(' ') + 1)}, or remove one" : "No room for more: remove one first"; if (Wide(s, 12.5f) > tw) s = "No room for more";
            T(b, tx, 13, tw, s, 12.5f, Olr.Amber, false, 1);
        }
        return page;
    }

    // Over a column: its heading, on a ground of its own, lit under the mouse: a press sorts by it, and it can be taken and put somewhere else (ColumnDrag; owner 1 Jan 2027: "All columns should be
    // slightly highlighted and show a hover cursor when actionable"). The whole name is under the mouse where the heading is a short one
    internal const float HeadH = 20, Side = 4;
    internal static void Heading(Bx t, ColAt c, float x, float y, string sort, string sorted, float size = 12, bool stays = false)
    {
        bool on = sort != null && sorted == sort; var b = Ground(t, c.C, x - Side, y - 1, c.W + 2 * Side, sort == null ? null : "sort:" + (on ? "" : sort), stays, sort != null, on);
        b.Add(new Bx { X = Side, Y = 1, W = c.W, H = 18, Text = c.C.Heading, Size = size, Align = c.C.Align, Ink = on ? White : Txt, Bold = on });
    }
    // The ground alone, where the words are the page's; and the tile knows where it stands
    internal static Bx Ground(Bx t, ListCol c, float x, float y, float w, string act, bool stays, bool sorts, bool on = false)
    {
        bool acts = !stays || act != null; var b = t.Add(new Bx { X = x, Y = y, W = w, H = HeadH, Round = 4, Fill = on ? Olr.Picked : acts ? Olr.White : null, FillA = on ? 1 : 0.06f, Lit = acts, Do = act, Hand = acts, Hot = Olr.White, HotA = 0.16f });
        (t.Grips ??= new()).Add(new(c.Key, c.Name, x, w, act, stays)); t.GripY = y; t.GripH = HeadH;
        if (acts || c.Heading != c.Name || c.Tells != "")
        {
            b.TipTitle = c.Name; b.Tip = new(); if (c.Tells != "") b.Tip.Add(("", c.Tells)); b.Tip.Add(("", (sorts, stays) switch { (true, true) => "Click to sort", (true, _) => "Click to sort, drag to move", (_, false) => "Drag to move", _ => c.Group }));
        }
        return b;
    }

    // "Columns", and "Reset" before it while the list isn't as it comes; right: where they end. Returns where the room before them ends. px, py: where the tile stands in the page
    internal static float Buttons(Bx t, ColumnBook book, ColList list, float right, float y, float px, float py, float h = 27, bool up = false)
    {
        float w = Wide("Columns", 13) + 24, x = right - w; var b = RecruitDraw.Button(t, x, y, w, "Columns", $"cols:button:{px + x:0}:{(up ? py + y - H - 8 : py + y + h - 2):0}", h: h); b.TipTitle = "Columns"; b.Tip = new() { ("", "Add, remove or move them, or take a ready-made set. A right click on the list does the same") }; if (!book.Own(list)) return x - 8;
        float rw = Wide("Reset", 13) + 24; x -= 8 + rw; b = RecruitDraw.Button(t, x, y, rw, "Reset", "cols:reset", h: h); b.TipTitle = "Reset columns"; b.Tip = new() { ("", "Back to the columns the list comes with") }; return x - 8;
    }
}
