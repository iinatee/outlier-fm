using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// What lies over the match page: one player's own match, as drawn (Fm Skin/screens/matchday-overhaul/v2, drawing 3; Nathan 23 Dec 2026 22:34:
// "Players should show game analysis when clicked"), and the whole live table. In the menus' units as the page. A click beside it closes it.
internal static class MatchNowCard
{
    internal const float W = 1242, H = 532, TableW = 470;
    private const uint Body = 0x131B25, Rim = 0x3A4757;
    private const float MapW = 360, MapH = 233, MapY = 142, RowY = 144, RowH = 24.6f;

    // null: what was asked for isn't there (any more)
    // tell: with the buttons for what he can be told, which open FM's own menu of him in the squad bar
    internal static Bx Build(NowFacts f, string what, float w, float h, bool tell = true)
    {
        var card = what == "table" ? Table(f, h) : what.StartsWith("man:", StringComparison.Ordinal) && f.Man(what[4..]) is { } m ? Man(f, m, tell) : null;
        if (card == null) return null;
        var page = new Bx { W = w, H = h };
        page.Add(new Bx { Key = "shade", W = w, H = h, Fill = 0x080B0F, FillA = 0.62f, Do = "close" });
        card.X = MathF.Round((w - card.W) / 2); card.Y = MathF.Round(Math.Max(8, (h - card.H) * 0.45f)); page.Add(card);
        return page;
    }

    private static Bx Card(float w, float h, uint edge)
    {
        var c = new Bx { Key = "card", W = w, H = h, Fill = Body, Edge = Rim, Round = 10, Do = "card" };
        c.Add(new Bx { X = 0, Y = 0, W = w - 2, H = 3, Fill = edge, Round = 2 });
        return c;
    }

    private static Bx Table(NowFacts f, float h)
    {
        if (f.Table.Count == 0) return null;
        float row = Math.Min(27, (h - 16 - 84) / f.Table.Count); var c = Card(TableW, 68 + 17 + f.Table.Count * row, 0x9DB3CC);
        MatchNowPlan.Head(c, 20, 18, TableW - 42, "Live table", "As it stands now"); MatchNowPlan.TableRowsOf(c, f, 0, f.Table.Count, 20, 48, TableW - 42, row, Math.Min(15, row * 0.66f));
        return c;
    }

    // ---- a player's match ------------------------------------------------------------------------------------------------------------------------------------

    internal readonly record struct Line(string Name, int At, int Of, char How, bool Less);
    private static readonly Line[] Back = {
        new("Passes", NowRule.Pass, NowRule.PassOf, 'n', false), new("Progressive passes", NowRule.Forward, -1, 'n', false), new("Key passes", NowRule.Key, -1, 'n', false), new("Expected goals", NowRule.Xg, -1, 'g', false),
        new("Lost the ball", NowRule.Lost, -1, 'n', true), new("Tackles won", NowRule.Tackle, NowRule.TackleOf, 'n', false), new("Interceptions", NowRule.Cut, -1, 'n', false), new("Headers won", NowRule.Air, NowRule.AirOf, 'n', false),
        new("Clearances", NowRule.Clear, -1, 'n', false), new("Pressures", NowRule.Press, -1, 'n', false), new("Fouls", NowRule.Foul, -1, 'n', true), new("Distance", NowRule.Km, -1, 'k', false) };
    private static readonly Line[] Front = {
        Back[0], Back[1], Back[2], Back[3], new("Shots on target", NowRule.OnGoal, NowRule.Shot, 'n', false), new("Dribbles", NowRule.Past, -1, 'n', false), Back[4], Back[5], Back[7], Back[9], Back[10], Back[11] };
    private static readonly Line[] Keeper = { new("Saves", NowRule.Saves, NowRule.Faced, 'n', false), Back[0], Back[1], Back[4], Back[6], Back[7], Back[8], Back[11] };
    internal static Line[] Lines(NowMan m) => Spots.Line(m.Pos).Row switch { 0 => Keeper, >= 5 => Front, _ => Back };

    // How he stands among all that are on the pitch: 1 the best; 0 where there is nothing to rank
    internal static (int Rank, float Bar) Rank(NowFacts f, NowMan m, int at, bool less)
    {
        double v = m.V[at]; if (double.IsNaN(v)) return (0, 0);
        var all = f.Home.Men.Concat(f.Away.Men).Append(m).Distinct().Select(x => x.V[at]).Where(x => !double.IsNaN(x)).ToList(); double most = all.Max();
        if (less) return (1 + all.Count(x => x < v), most > 0 ? (float)(1 - v / (most * 1.25)) : 1);
        return v <= 0 ? (0, 0) : (1 + all.Count(x => x > v), (float)(v / most));
    }
    internal static uint RankInk(int r, int of) => r <= 0 ? MatchNowPlan.Mute : r == 1 ? 0x17CF7Au : r <= of * 0.2 ? 0x46B84Bu : r <= of * 0.34 ? 0x93C23Au : r <= of * 0.56 ? 0xE8C22Eu : 0xF19A2Bu;

    // since when he plays
    internal static string Time(NowFacts f, NowMan m)
    {
        bool on = f.Of(m.Home).Men.Contains(m);                               // still there: whatever FM keeps as the minute he went off isn't one
        if (m.On > 0) return !on && m.Off > m.On ? $"on for {m.Off - m.On} minutes" : $"on since the {NowRule.Nth(m.On)} minute";
        if (m.Off > 0 && !on) return $"off in the {NowRule.Nth(m.Off)} minute";
        return f.Minute > 1 ? $"all {f.Minute} minutes" : "from the start";
    }

    // Where a map of his has its weight, in words; along and across 0 to 1, attack to the right with his left at the top
    internal static string Where(double along, double across)
    {
        string side = across < 0.36 ? "left" : across > 0.64 ? "right" : "", part = along < 0.12 ? "goal" : along < 0.36 ? "defence" : along < 0.62 ? "midfield" : "attack";
        return part == "goal" ? "Mostly in goal." : side == "" ? $"Mostly in the middle of {part}." : $"Mostly on the {side} of {part}.";
    }
    internal static (double Along, double Across) Middle(float[] grid, int across, int along, bool turned)
    {
        double all = 0, x = 0, y = 0;
        for (int a = 0, i = 0; a < across; a++) for (int l = 0; l < along; l++, i++) { float v = grid[i]; if (!(v > 0)) continue; all += v; x += v * (l + 0.5); y += v * (a + 0.5); }
        if (all <= 0) return (0.5, 0.5);
        x /= all * along; y /= all * across;
        return turned ? (1 - x, 1 - y) : (x, y);
    }

    // The three he passed to most
    internal static string Most(NowNet n, int no)
    {
        int me = n?.Men.FindIndex(q => q.No == no) ?? -1; if (me < 0 || me >= n.From.Count || n.From[me] == null) return "";
        var to = n.From[me].Where(q => q.Scale > 0 && q.To >= 0 && q.To < n.Men.Count && n.Men[q.To].Name != "").OrderByDescending(q => q.Scale).Take(3).Select(q => n.Men[q.To].Name).ToList();
        return to.Count == 0 ? "" : to.Count == 1 ? $"Most to {to[0]}." : $"Most to {string.Join(", ", to.Take(to.Count - 1))} and {to[^1]}.";
    }

    // the same in the narrow face of the headings
    private static float Broad(string s, float size) => Sheet.Wide(s, size, true) * 0.88f + 4;
    private static float Room(string s, float size, bool bold = false) => Sheet.Wide(s, size, bold) * 1.04f + 3;

    private static Bx Man(NowFacts f, NowMan m, bool tell)
    {
        var s = f.Of(m.Home); uint club = MatchNowPlan.Mark(f, m.Home); var c = Card(W, H, club); bool ours = m.Home == f.OursHome, on = s.Men.Contains(m); int of = f.Home.Men.Count + f.Away.Men.Count;
        c.Add(new Bx { X = 0, Y = 3, W = W - 2, H = 100, Pic = Glow(s.One) });
        // who
        c.Add(new Bx { X = 23, Y = 19, W = 68, H = 68, Face = m.P, Round = 34 });
        if (m.P.Ref != null) c.Add(new Bx { X = 106, Y = 28, W = Sheet.FaceIcon, H = 22, Icon = m.P });
        string name = m.P.Is ? m.P.Name : m.Says; float big = 29, right = 260, room = W - 130 - right - 60; while (big > 18 && Broad(name, big) > room * 0.62f) big--;
        float wide = Broad(name, big), x = 128;
        c.Add(new Bx { X = x, Y = 21, W = wide, H = 36, Text = name, Size = big, Ink = Sheet.White, Bold = true, Narrow = true }); x += wide + 8;
        Sheet.Pill(c, x, 39, 52, 21, NowRule.Place(m.Pos), Spots.Colour(m.Pos), 12); x += 64;
        c.Add(new Bx { X = x, Y = 28, W = Math.Max(60, W - right - x), H = 22, Text = $"{m.No}, {s.Short}, {Time(f, m)}", Size = 15, Ink = MatchNowPlan.Mute, Live = "time" });
        // how he is
        x = 106;
        if (m.Doing != "") { float q = Room(m.Doing, 14.5f); c.Add(new Bx { X = x, Y = 60, W = q, H = 22, Text = m.Doing, Size = 14.5f, Ink = MatchNowPlan.Soft }); x += q + 18; }
        if (m.Fit > 0)
        {
            float q = Room("Condition", 14.5f), v = (float)Math.Clamp(m.Fit > 100 ? m.Fit / 100 : m.Fit, 0, 100); uint ink = v >= 80 ? 0x46B84Bu : v >= 65 ? 0x93C23Au : v >= 50 ? 0xE8C22Eu : 0xF19A2Bu;
            c.Add(new Bx { X = x, Y = 60, W = q, H = 22, Text = "Condition", Size = 14.5f, Ink = MatchNowPlan.Mute }); x += q + 6;
            c.Add(new Bx { X = x, Y = 67.5f, W = 90, H = 7, Fill = MatchNowPlan.Track, Round = 3.5f }); c.Add(new Bx { X = x, Y = 67.5f, W = 0.9f * v, H = 7, Fill = ink, Round = 3.5f, Live = "fit" }); x += 98;
            c.Add(new Bx { X = x, Y = 60, W = 48, H = 22, Text = $"{v:0}%", Size = 14.5f, Ink = MatchNowPlan.Soft, Live = "fits" }); x += 64;
        }
        if (m.Mood != "")
        {
            float q = Room("Body language", 14.5f); int tone = DayRule.Tone(m.Mood, m.MoodLevel, true);
            c.Add(new Bx { X = x, Y = 60, W = q, H = 22, Text = "Body language", Size = 14.5f, Ink = MatchNowPlan.Mute }); x += q + 5;
            c.Add(new Bx { X = x, Y = 60, W = Math.Min(Room(m.Mood, 14.5f), W - right - x), H = 22, Text = m.Mood, Size = 14.5f, Ink = tone > 0 ? MatchNowPlan.Up : tone < 0 ? 0xF19A2Bu : MatchNowPlan.Soft });
        }
        // his mark among all who are on, and the way to the next man
        float end = W - 26; bool other = on && s.Men.Count > 1;
        if (other)
        {
            int i = s.Men.IndexOf(m), n = s.Men.Count;
            MatchNowPlan.Button(c, end - 60, 37, "\u2039", "man:" + s.Men[(i + n - 1) % n].Id, false, 28); MatchNowPlan.Button(c, end - 28, 37, "\u203a", "man:" + s.Men[(i + 1) % n].Id, false, 28); end -= 76;
        }
        if (m.Rating > 0)
        {
            string r = m.Rating.ToString("0.0", Sheet.Inv); float q = r.Length * 24 + 8; var rated = f.Home.Men.Concat(f.Away.Men).Where(z => z.Rating > 0).ToList();
            c.Add(new Bx { X = end - q, Y = 22, W = q, H = 58, Text = r, Size = 46, Ink = Sheet.RatingInk(m.Rating), Bold = true, Narrow = true, Align = 1, Live = "mark" }); end -= q + 8;
            c.Add(new Bx { X = end - 90, Y = 32, W = 90, H = 18, Text = "Rating", Size = 13, Ink = MatchNowPlan.Mute, Align = 1 });
            if (rated.Count > 1 && on) c.Add(new Bx { X = end - 90, Y = 50, W = 90, H = 18, Text = $"{NowRule.Nth(1 + rated.Count(z => z.Rating > m.Rating))} of {rated.Count}", Size = 13, Ink = MatchNowPlan.Mute, Align = 1, Live = "rank" });
        }
        c.Add(new Bx { X = 24, Y = 104, W = W - 50, H = 1, Fill = MatchNowPlan.Rule });
        const float a = 24, b = a + MapW + 26, d = b + MapW + 30; float dw = W - 26 - d; string who = m.Says;
        // where he was
        float t = MapW - Room("Attacking this way", 13) - 34; string title = $"Where {who} played"; if (MatchNowPlan.Caps(title) > t) title = "Heat map";
        MatchNowPlan.Head(c, a, 116, MapW, title); MatchNowPlan.Way(c, a, 118, MapW, m.Home);
        s.Heat.Grids.TryGetValue(m.No, out var grid); var one = new TeamHeatPlan(); if (grid != null) one.Add(grid, s.Heat.Across, s.Heat.Along);
        // a team that FM gives turned round is turned as a whole: the keeper says so, and one man alone can't
        var strong = grid == null ? null : one.Strength(); if (strong != null && one.Turned != s.Heat.Turned) Array.Reverse(strong);
        var field = MatchNowPlan.Field(c, a, MapY, MapW, MapH, strong == null ? null : MatchNowPlan.Picture(strong, s.Heat.Across, s.Heat.Along, club, m.Home, $"man{m.Id}-{s.Heat.Round}-{club:X6}"));
        if (strong == null) field.Add(new Bx { Y = MapH / 2 - 34, W = MapW, H = 20, Text = s.Heat.None ? "FM has no heat map of this match" : "Not read from FM yet", Size = 14, Ink = MatchNowPlan.Mute, Align = 0 });
        if (grid != null) { var (l, q) = Middle(grid, s.Heat.Across, s.Heat.Along, s.Heat.Turned); c.Add(new Bx { X = a, Y = 382, W = MapW, H = 40, Text = Where(l, q), Size = 14, Ink = MatchNowPlan.Soft, Wrap = true, Live = "where" }); }
        // whom he passed to
        string two = $"Who {who} passed to"; if (MatchNowPlan.Caps(two) > MapW) two = "Passes to";
        MatchNowPlan.Head(c, b, 116, MapW, two); MatchNowPlan.Net(c, b, MapY, MapW, MapH, f, m.Home, m.No, 9.5f);
        string good = m.V[NowRule.PassOf] > 0 && m.V[NowRule.Pass] >= 0 ? $"{m.V[NowRule.Pass]:0} of {m.V[NowRule.PassOf]:0} found their man. " : "";
        c.Add(new Bx { X = b, Y = 382, W = MapW, H = 77, Text = (good + Most(s.Net, m.No)).Trim(), Size = 14, Ink = MatchNowPlan.Soft, Wrap = true, Live = "to" });
        // his figures against everybody's
        string three = $"{who}\u2019{(who.EndsWith("s", StringComparison.Ordinal) ? "" : "s")} match", says = $"Bar: against the best of {of}"; if (MatchNowPlan.Caps(three) + Room(says, 13) > dw - 10) three = "The match";
        MatchNowPlan.Head(c, d, 116, dw, three, says);
        var lines = Lines(m);
        for (int i = 0; i < lines.Length; i++)
        {
            var q = lines[i]; float y = RowY + i * RowH, mid = y + 12; double v = m.V[q.At]; var (rank, bar) = Rank(f, m, q.At, q.Less); uint ink = RankInk(rank, Math.Max(of, 1)); bool some = v > 0;
            string text = NowRule.Write(v, q.How) + (q.How == 'k' && !double.IsNaN(v) ? " km" : "") + (q.Of >= 0 && m.V[q.Of] > 0 && m.V[q.Of] >= v ? $" of {m.V[q.Of]:0}" : "");
            c.Add(new Bx { X = d, Y = y + 1, W = 156, H = 22, Text = q.Name, Size = 14, Ink = MatchNowPlan.Soft });
            c.Add(new Bx { X = d + 156, Y = y + 1, W = 86, H = 22, Text = text, Size = 14.5f, Ink = some ? Sheet.White : MatchNowPlan.Mute, Bold = true, Live = "v" + i });
            float bw = dw - 244 - 52; c.Add(new Bx { X = d + 244, Y = mid - 3.5f, W = bw, H = 7, Fill = MatchNowPlan.Track, Round = 3.5f });
            c.Add(new Bx { X = d + 244, Y = mid - 3.5f, W = bw * Math.Clamp(bar, 0, 1), H = 7, Fill = ink, Round = 3.5f, Live = "b" + i });
            c.Add(new Bx { X = d + dw - 48, Y = y + 1, W = 48, H = 22, Text = double.IsNaN(v) ? "" : rank == 0 ? "\u2013" : NowRule.Nth(rank), Size = 14, Ink = ink, Align = 1, Live = "r" + i });
        }
        // what he can be told
        c.Add(new Bx { X = 24, Y = 462, W = W - 50, H = 1, Fill = MatchNowPlan.Rule });
        if (ours && on && tell)
        {
            float bx = 24; string shout = $"Shout to {who}"; if (Room(shout, 14, true) > 260) shout = "Shout";
            foreach (var (label, act) in new[] { ("Player instructions", "say:inst:"), (shout, "say:shout:"), ("Tweak the role", "say:tweak:"), ("Substitute", "say:sub:") }) bx = MatchNowPlan.Button(c, bx, 482, label, act + m.No) + 10;
        }
        const string leave = "Click outside to close. The match goes on behind."; float lw = Room(leave, 14); c.Add(new Bx { X = W - 26 - lw, Y = 487, W = lw, H = 20, Text = leave, Size = 14, Ink = MatchNowPlan.Mute, Align = 1 });
        return c;
    }

    // The club's colour behind the name, strongest at the top
    private static Dots Glow(uint c)
    {
        const int n = 24, m = 16; var o = new byte[n * m * 4];
        for (int r = 0; r < m; r++) for (int i = 0; i < n; i++) { double y = (r + 0.5) / m, x = (i + 0.5) / n; int k = (r * n + i) * 4; o[k] = (byte)(c >> 16); o[k + 1] = (byte)(c >> 8); o[k + 2] = (byte)c; o[k + 3] = (byte)(255 * 0.30 * y * y * (1 - 0.6 * x)); }
        return new Dots { W = n, H = m, Rgba = o, Key = $"glow{c:X6}" };
    }
}
