using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.Sheet;

namespace Outlier;

// A team meeting in the dressing room and a press conference in the press room (owner 2 Jan 2027, of 0.60.0: "Can these feel more personal, like the dressing room meetings. Do something
// similar with press conferences."; 13:52 "Build both as drawn", Fm Skin/screens/player-interactions/v10-in-their-rooms).
//
//  * Everybody has a place: each player his locker, each journalist a chair at the desks, with the face, the name and how he takes it. A reaction is one of five in the same place, as in
//    the team talk (MatchGridDressing.cs); FM's own word for it is under the mouse. Those who changed with the last answer come on one after the other, and the count goes up with them.
//  * In the middle: who speaks at the left and you at the right, each in a frame, what is said over what can be said, and your last words under you. When it is over, what came of it.
//  * The table, the matches and all that was said so far are a press away, at the foot of the panel.
//  * An answer makes none of the lockers and chairs again: what changes with it is a part of its own, over them.
// The rooms themselves, in your club's colours, stand behind the page (MatchRooms.cs). No Unity or FM types (pictures: tools/club-preview, "meeting-team", "press-room").
internal static partial class MatchGrid
{
    private const uint Brass = 0xB08D57, Seat = 0x10141B; private const float DeskBack = 0.231f, DeskFront = 0.44f, UnderDesks = 0.463f, Lockers = 390;

    // One of those in the room
    private sealed class There { public Named P = new(); public string Mood = "", From = ""; public int Level = -1; public bool Speaks; public int Turn; }
    // FM's scale for a talk goes from 0 to 8: the last of it, or a word as strong, is very positive
    private static readonly string[] Strong = { "very", "extremely", "delighted", "thrilled", "ecstatic", "overjoyed", "elated", "fired", "inspired" };
    internal static int Took(string mood, int level, bool meets)
    {
        if (Unmoved.Contains(mood ?? "")) return -1; int tone = meets ? MeetRule.Tone(mood, level) : DayRule.Tone(mood, level, false); if (tone == 0) return 2; if (tone == -2) return 3; if (tone < 0) return 4; string s = mood.Trim(); return level is >= 8 and < 22 || Strong.Any(w => s.StartsWith(w, StringComparison.OrdinalIgnoreCase)) ? 0 : 1;
    }
    // "Bruno G." is no "G."
    private static string Last(string name) => OfferFigures.Surname(name) is { Length: > 2 } s ? s : name;
    // In which order their reactions come on: those who changed with the last answer, or all of them the first time
    private static void Turns(List<There> all, bool meets) { bool any = all.Any(q => StageRule.Moved(q.From, q.Mood)); int n = 0; foreach (var q in all) q.Turn = Took(q.Mood, q.Level, meets) >= 0 && (!any || StageRule.Moved(q.From, q.Mood)) ? n++ : -1; }
    private static float After(List<There> all, There q, bool brisk) => q.Turn < 0 ? 0 : q.Turn * Math.Min(brisk ? PopBrisk : PopStep, 1f / Math.Max(1, all.Count));
    private static void Reaction(Bx page, string key, float x, float y, float w, float h, List<There> all, There q, bool meets, bool brisk) { if (Took(q.Mood, q.Level, meets) is >= 0 and var way) Pill(page, key, x, y, w, h, way, q.P.Name, StageRule.Moved(q.From, q.Mood) ? new() { ("Reaction", q.Mood), ("Before your answer", q.From) } : new() { ("Reaction", q.Mood) }, After(all, q, brisk)); }

    // How the lockers stand: rows, how many in one, how wide each is and how high its picture is
    internal static (int Rows, int Cols, float W, float Pic) Placed(int n, float w)
    {
        int rows = n <= 13 ? 1 : 2; float Wide(int cols) => MathF.Floor(Math.Min(rows == 1 ? 208 : 176, (w - 2 * Side - (cols - 1) * 6) / cols)); while (rows < 4 && Wide((n + rows - 1) / rows) < 100) rows++;
        int c = Math.Max(1, (n + rows - 1) / rows); float tw = Wide(c), most = rows switch { 1 => 156, 2 => 116, 3 => 57, _ => 27 }; return (rows, c, tw, R(Math.Min(most, tw * 0.75f)));
    }

    private static Bx TeamRoom(MeetFacts r, float w, float h, bool still)
    {
        var f = r.Day; var page = new Bx { W = w, H = h, Kids = new() }; var all = r.In.Select(q => new There { P = q.P, Mood = q.Mood, From = q.From, Level = q.Level, Speaks = q.Speaks }).ToList(); Turns(all, true);
        int n = all.Count; var (rows, cols, tw, ih) = Placed(n, w); const float gap = 6, top = 10; float ph = rows > 3 ? 60 : 66, th = ih + ph, from = rows == 1 ? top + R((Lockers - 14 - th) / 2) : top; bool slim = tw < 124; float inset = slim ? 3 : 7;
        for (int i = 0; i < n; i++)
        {
            int row = i / cols, here = Math.Min(cols, n - row * cols); var q = r.In[i]; float x = R((w - here * (tw + gap) + gap) / 2 + i % cols * (tw + gap)), y = from + row * (th + gap);
            var of = Known(("Position", q.Plays), ("Role", q.Sort), ("Influence", q.Standing), ("Playing time", DayRule.Mood(q.Glad)), ("Personality", q.Nature)); bool mark = q.Plays != "";
            var c = page.Add(new Bx { Key = "m" + i, X = x, Y = y, W = tw, H = th, Fill = Olr.Well, FillA = 0.96f, Round = 5, Clip = true, TipTitle = of.Count > 0 ? q.P.Name : null, Tip = of.Count > 0 ? of : null }); c.Add(new Bx { W = tw, H = tw * 0.75f, Art = "room-locker" + i * 7 % 5 % 2 });
            float face = Math.Min(ih - Math.Min(13, ih * 0.1f), 180); c.Add(new Bx { X = R((tw - face) / 2 + (tw - face) * 0.28f), Y = ih - face, W = face, H = face, Face = q.P, Cut = true }); c.Add(new Bx { Y = ih, W = tw, H = ph, Fill = Olr.Well }); c.Add(new Bx { Y = ih, W = tw, H = 2, Fill = Brass });
            string s = Last(q.P.Name); float at = mark ? 29 : 9, room = tw - at - 5, z = Sized(s, room, 19); if (mark) Icon(c, 9, ih + 18, q.P); HomePlan.Big(c, at, ih + 18 - z * 0.7f, room, s, z);
            c.Add(new Bx { X = inset, Y = th - 33, W = tw - 2 * inset, H = 26, Fill = White, FillA = Took(q.Mood, q.Level, true) >= 0 ? 0 : 0.05f, Round = 13, Live = "s" }); Reaction(page, "r" + i, x + inset, y + th - 33, tw - 2 * inset, 26, all, all[i], true, f.Brisk);
            if (q.Speaks) Lit(page, x, y, tw, th, 5);
        }
        Hall(page, f, r, r.Room, all, Lockers + 10, w, h, still); return page;
    }

    // A chair at the desks for each: the second row is the one before the camera
    private static Bx PressHall(RoomFacts r, float w, float h, bool still)
    {
        var f = r.Day; var page = new Bx { W = w, H = h, Kids = new() }; var all = r.Writers.Select(q => new There { P = q.P, Mood = q.Mood, From = q.From, Level = q.Level, Speaks = q.Asks }).ToList(); Turns(all, false);
        int n = all.Count, back = n > (w < LeastW ? 4 : 5) ? n / 2 : 0;
        for (int k = 0; k < 2; k++)
        {
            int m = k == 0 ? back : n - back; if (m == 0) continue; float gap = m > 6 ? 10 : 22, desk = R(h * (k == 0 ? DeskBack : DeskFront)) + 8, ch = k == 0 ? 116 : 128, cw = MathF.Floor(Math.Min(k == 0 ? 282 : 304, (w - 2 * Side - (m - 1) * gap) / m)), x0 = R((w - m * cw - (m - 1) * gap) / 2); bool tall = cw < 232;
            for (int i = 0; i < m; i++)
            {
                int j = (k == 0 ? 0 : back) + i; var q = r.Writers[j]; float x = x0 + i * (cw + gap), y = desk - ch, pic = tall ? R(ch * 0.47f) : ch; string tip = q.Paper;
                var c = page.Add(new Bx { Key = "w" + j, X = x, Y = y, W = cw, H = ch, Fill = Olr.Well, FillA = 0.97f, Round = 6, Clip = true, TipTitle = tip != "" ? q.P.Name : null, Tip = tip != "" ? new() { ("Media", tip) } : null });
                float pw = tall ? cw : ch, sw = Math.Max(pw, pic) * 1.6f; c.Add(new Bx { W = pw, H = pic, Fill = Seat, Clip = true }).Add(new Bx { X = (pw - sw) / 2, Y = 5, W = sw, H = sw * 0.6875f, Art = "seat" }); float face = tall ? pic - 5 : ch - 18; c.Add(new Bx { X = R((pw - face) / 2), Y = pic - face, W = face, H = face, Face = q.P, Cut = true });
                if (tall)
                {
                    c.Add(new Bx { Y = pic, W = cw, H = ch - pic, Fill = Olr.Well }); c.Add(new Bx { Y = pic, W = cw, H = 2, Fill = Brass }); string s = HomePlan.Slim(q.P.Name, 15) * 1.02f <= cw - 12 ? q.P.Name : Last(q.P.Name); float z = Sized(s, cw - 12, 16); HomePlan.Big(c, 6, pic + 16 - z * 0.7f, cw - 12, s, z, White, 0); Edged(page, j, x, y, cw, ch, q.Asks);
                    Reaction(page, "r" + j, x + 4, y + ch - 30, cw - 8, 25, all, all[j], false, f.Brisk);
                }
                else
                {
                    float tx = ch + 10, tw = cw - tx - 10, z = Sized(q.P.Name, tw, 20); c.Add(new Bx { X = ch, W = 2, H = ch, Fill = Brass }); HomePlan.Big(c, tx, ch * 0.22f - z * 0.7f, tw, q.P.Name, z); if (Room(q.Paper, 10.5f) <= tw) ReportPlan.Fit(c, tx, ch * 0.34f, tw, q.Paper, 13.5f, Soft); Edged(page, j, x, y, cw, ch, q.Asks);
                    Reaction(page, "r" + j, x + tx - 2, y + ch - 38, tw + 4, 28, all, all[j], false, f.Brisk);
                }
            }
        }
        Hall(page, f, null, r, all, R(h * UnderDesks), w, h, still); return page;
    }
    private static void Edged(Bx page, int i, float x, float y, float w, float h, bool asks) { if (asks) Lit(page, x, y, w, h, 6); }
    private static void Lit(Bx page, float x, float y, float w, float h, float round) { if (page.Kids.Exists(k => k.Key == "speaks")) return; page.Add(new Bx { Key = "speaks", X = x, Y = y, W = w, H = h, Edge = Olr.Accent, Round = round }).Add(new Bx { W = w - 2, H = h - 2, Edge = Olr.Accent, Round = round - 1 }); }

    // What both have in the middle
    private static void Hall(Bx page, DayFacts f, MeetFacts meet, RoomFacts r, List<There> all, float my, float w, float h, bool still)
    {
        var boss = r.Boss; var past = meet != null ? meet.Past : r.Past.SelectMany(q => new[] { (q.By, Said: q.Asked, Mine: false), (By: boss, q.Said, Mine: true) }).ToList(); past = past.Where(q => !string.IsNullOrEmpty(q.Said)).ToList();
        // the last thing said stays over what came of it
        Named who = f.Asker; string words = f.Question, under = f.Paper; if (words == "" && f.Done && past.Count > 0 && !past[^1].Mine) { words = past[^1].Said; if (past[^1].By.Is && past[^1].By.Name != who.Name) { who = past[^1].By; under = ""; } }
        float pw = R(Math.Clamp(w * 0.43f, 860, 980)), px = R((w - pw) / 2); const float card = 204, air = 10; float fw = card - 2 * air, lx = px - 14 - card, rx = px + pw + 14; bool you = boss.Is && who.Name == boss.Name;
        float Framed(string key, Named he, string small, string mood, int level, float x)
        {
            int way = Took(mood, level, meet != null); float ch = air + fw + 10 + 24 + (small != "" ? 20 : 0) + (way >= 0 ? 36 : 0) + 6; var b = page.Add(new Bx { Key = key, X = x, Y = my, W = card, H = ch, Fill = Olr.Well, FillA = 0.94f, Edge = Rim, Round = 9 }); b.Add(new Bx { X = air - 1, Y = air - 1, W = fw, H = fw, Fill = Olr.Lifted, Round = 6 }); b.Add(new Bx { X = air - 1, Y = air - 1, W = fw, H = fw, Face = he, Cut = true });
            float y = air + fw + 20; Called(b, 12, y, card - 24, he.Name, 17, White); y += 12; if (small != "") { ReportPlan.Fit(b, 12, y, card - 34, small, 13, Soft); y += 22; } if (way >= 0) Pill(page, key + "r", x + 11, my + y + 5, card - 22, 26, way, he.Name, new() { ("Reaction", mood) }, 0); return ch;
        }
        if (who.Is && !you) Framed("asker", who, under, f.AskerSaid, f.AskerLevel, lx); float yh = boss.Is ? Framed("you", boss, f.Us.H.Team.Is ? f.Us.H.Team.Name : "", "", -1, rx) : 0;
        float foot = h - 12 - 34, sh; string last = meet != null ? Yours(meet) : r.Yours(r.Past.Count > 0 ? r.Past[^1].Said : null);
        if (last != "" && boss.Is)
        {
            float bw = Math.Min(330, w - rx - 10), iw = (bw - 36) * 0.97f, most = Math.Max(40, h - 12 - my - yh - 17 - 36), z = 15.5f; while (z > 12 && ReportPlan.High(ReportPlan.Lines(last, z, iw), z) > Math.Min(108, most)) z -= 0.5f; string cut = ReportPlan.Within(last, z, iw, Math.Max(1, (int)((most - 1) / (z * 1.5f)))); float bh = ReportPlan.High(ReportPlan.Lines(cut, z, iw), z), y = my + yh + 3;
            var b = page.Add(new Bx { Key = "yours", X = rx, Y = y, W = bw, H = bh + 50, TipTitle = cut != last ? "You said" : null, Tip = cut != last ? new() { ("", last) } : null }); b.Add(new Bx { X = 84, W = 32, H = 16, Sig = "up", Draw = p => p.Area(new[] { 0f, 15, 16, 0, 32, 15 }, Olr.Picked, 1) }); b.Add(new Bx { Y = 14, W = bw, H = bh + 36, Fill = Olr.Picked, Round = 10 }); T(b, 16, 20, 120, "You said", 13, Title); b.Add(new Bx { X = 16, Y = 42, W = bw - 32, H = bh, Text = cut, Size = z, Ink = White, Wrap = true, Mid = true });
        }

        // what is said, pointing at him; under it what can be said, or what came of it
        float at = my;
        if (words != "")
        {
            float z = 21; while (z > 14 && ReportPlan.High(ReportPlan.Lines(words, z, (pw - 44) * 0.97f), z) > 72) z -= 0.5f; float th = ReportPlan.High(ReportPlan.Lines(words, z, (pw - 44) * 0.97f), z), bh = th + 20; var b = page.Add(new Bx { Key = "question", X = px - 13, Y = at, W = pw + 13, H = bh }); if (who.Is && !you) b.Add(new Bx { Y = bh / 2 - 15, W = 15, H = 30, Sig = "left", Draw = p => p.Area(new[] { 15f, 0, 0, 15, 15, 30 }, Olr.Lifted, 1) });
            b.Add(new Bx { X = 13, W = pw, H = bh, Fill = Olr.Lifted, Round = 10 }); b.Add(new Bx { X = 35, Y = 10, W = pw - 44, H = th, Text = words, Size = z, Ink = White, Wrap = true, Mid = true }); at += bh + 8;
        }
        sh = foot - 8 - at; const float bar = 45, top = 37; var s = page.Add(new Bx { Key = "say", X = px, Y = at, W = pw, H = sh, Fill = Olr.Well, FillA = 0.94f, Edge = Rim, Round = 9 }); bool sums = meet != null && meet.Ended.Count > 0;
        HomePlan.Big(s, 16, 9, 400, f.Done ? meet != null ? "The meeting has ended" : "No more questions" : "Your answers", 18).Live = "head";
        if (f.Of > 0)
        {
            int now = Math.Clamp(f.Asked, 1, f.Of); float bw = Math.Min(40, (260 - 4 * (f.Of - 1)) / f.Of); if (bw < 3) bw = 0; float bars = bw > 0 ? f.Of * (bw + 4) - 4 + 12 : 0; T(s, pw - 18 - bars - 130, 11, 130, $"Question {now} of {f.Of}", 14, White, false, 1).Live = "of";
            if (bw > 0) for (int i = 0; i < f.Of; i++) s.Add(new Bx { X = pw - 18 - bars + 12 + i * (bw + 4), Y = 19, W = bw, H = 4, Round = 2, Fill = i + 1 < now || f.Done ? BlueRim : i + 1 == now ? White : Olr.EdgeStrong, Live = "q" + i });
        }
        else if (r.Mood != "") T(s, pw - 318, 11, 300, "Atmosphere: " + r.Mood, 14, Soft, false, 1).Live = "air";
        Hr(s, 0, top - 1, pw - 2); Hr(s, 0, sh - bar, pw - 2); float room = sh - top - bar;
        if (f.Done)
        {
            if (sums) Outcome(page, meet, px + 16, at + top + 4, pw - 32, room - LeaveRoom - 4); else if (past.Count > 1) { var t = page.Add(new Bx { Key = "past", X = px + 8, Y = at + top - HeadH, W = pw - 16, H = room - LeaveRoom + HeadH }); Spoken(t, past, boss, pw - 16, room - LeaveRoom + HeadH); }
            Leaves(page, f, meet != null ? "Leave Meeting" : "Leave Press Conference", px, sums || past.Count > 1 ? at + sh - bar - LeaveH - 12 : at + top + Alone(room), pw);
        }
        else Questioned(page, f, px + 16, at + top, pw - 32, room, true);
        // at its foot: what was said, what there is to know, and FM's further actions
        float by = at + sh - bar + 8, bx = px + 14; void Press(string key, string said, string act) { float bw = Room(said, 14) + 32; var b = page.Add(new Bx { Key = key, X = bx, Y = by, W = bw, H = ActH, Fill = Olr.Bar, Edge = Olr.EdgeStrong, Round = 4, Do = "menu:" + act, Lit = true, Hot = Olr.Rule }); T(b, 0, ActH / 2 - 10.8f, bw - 2, said, 14, Ink, false, 0); bx += bw + 8; }
        Press("factsb", "Table and matches", FactsOpen); if (past.Count > 0) Press("saidb", meet != null ? "Conversation so far" : "Previous answers", SaidOpen); if (f.Acts) Action(page, f, px + pw - 14, by);

        // how all took it: the five always in the same order and places
        var sum = page.Add(new Bx { Key = "sum", X = px, Y = foot, W = pw, H = 34, Fill = Olr.Well, FillA = 0.94f, Edge = Rim, Round = 17 }); float fifth = pw / 5;
        for (int i = 0; i < 5; i++)
        {
            int way = i; var those = all.Where(q => Took(q.Mood, q.Level, meet != null) == way).ToList(); const float z = 14; float ww = Room(Ways[i], z), sx = R(i * fifth + (fifth - 57 - ww) / 2); bool some = those.Count > 0; sum.Add(new Bx { X = sx - 1, Y = 7, W = 18, H = 18, Live = "f" + i, Sig = some ? "on" : "off", Draw = p => WayFace(p, way, 9, some ? 1 : 0.35f) }); T(sum, sx + 56, 16 - z * 0.72f, ww + 2, Ways[i], z, some ? White : Nought).Live = "w" + i; if (i > 0) sum.Add(new Bx { X = i * fifth, Y = 8, W = 1, H = 17, Fill = Rim });
            var c = page.Add(new Bx { Key = "c" + i, X = px + sx + 22, Y = foot + 4, W = 30, H = 26 }); HomePlan.Big(c, 0, 13 - 18 * 0.7f, 30, those.Count.ToString(Inv), 18, some ? White : Nought, 0); var turns = those.Where(q => q.Turn >= 0).Select(q => 0.1f + After(all, q, f.Brisk)).OrderBy(v => v).ToArray(); if (turns.Length > 0) { c.Kids[^1].Steps = turns; c.Counts = true; }
        }

        // what stood round it until now, over the room
        if (f.Open is FactsOpen or SaidOpen)
        {
            page.Add(new Bx { Key = "shade", W = w, H = h, Fill = Olr.Deep, FillA = 0.93f, Do = "menu:" }); float right, high;
            if (f.Open == FactsOpen)
            {
                float a = Math.Min(560, (w - 2 * 60 - Gap) / 2), x = R((w - 2 * a - Gap) / 2), b = h - Top - Foot - 20; high = 14; League(page, r, x, high, a, b); float nx = x + a + Gap, half = R((b - Gap) / 2); bool played = f.Last.Count > 0; Coming(page, r, nx, high, a, played ? half : b); if (played) Lately(page, f, nx, high + half + Gap, a, b - half - Gap); right = nx + a;
            }
            else { float bw = Math.Min(900, w - 120), bh = Math.Min(h * 0.7f, 60 + past.Count * 71), x = R((w - bw) / 2); high = R((h - bh) / 2); int n = r.Past.Count; Spoken(Panel(page, "told", x, high, bw, bh, meet != null ? "Conversation so far" : "Previous answers", meet != null ? null : n == 1 ? "1 question" : $"{n} questions"), past, boss, bw - 2, bh - 2); right = x + bw; }
            Shut(page.Add(new Bx { Key = "shut", X = right + 10, Y = high, W = 34, H = 34, Fill = Olr.Bar, Edge = Olr.EdgeStrong, Round = 5 }), 1, 1, "menu:", 30);
        }
        Calmly(page, still, f.Brisk); if (f.Open != "" && f.Open is not (FactsOpen or SaidOpen) && f.More.Count > 0) page.Add(Acts(f, w, h, default, (px, 0, pw + 2, by - 4 + 14 + ActH + 6)));
    }
}
