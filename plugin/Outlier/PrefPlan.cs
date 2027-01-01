using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.Sheet;

namespace Outlier;

// The tab "Outlier" in FM's Preferences: what goes where. After 0.30 (owner 25 Dec 2026 13:57, on the drawing screens/colour-themes/v1).
// Sorted by what a setting does (17:30 "you need to put the colours with the colours, display settings with the display"). In the look of all
// of Preferences since 0.36 (22:53 "A: Two columns, no boxes", screens/colour-themes/v4-cleaner): the pages in a list at the left as FM's Detailed
// has its sections, two columns of groups without boxes, one row to a setting with its choice at the right, one preview in place of a picture
// per setting, and what a setting does at the foot for the one under the mouse.
//   Colours: the themes, the highlight colour, saved looks; what else is coloured, and a small screen in all of it.
//   Rating colours: the ready-made sets and three players in them; the limits and colours of attributes and percentiles.
//   Display: tables, movement and frame rates, Outlier's or FM's screens; a table as it will be. Choose screens opens a list of all of them.
//   Layouts: which of six Home has, and which of eight the Continue pop-up (LayoutRule.cs).
// PrefPage puts it into FM's window and does what is clicked. No Unity or FM types here. The measures are preferences.py's.
//
// What a click says (Bx.Do): "page:1", "theme:pine", "accent:blue" ("accent:custom", "accent:hue-07"), "view:1" (of the preview), "bar:club", "tint:screen", "pitch:grass", "behind:fade", "slot:2:load" (save,
// clear), "scale:pct" (attr, training), "list" (the scale on show, back to standard), "look:clear", "mine", "step:5", "swatch:3" (from 0; -1: the set's own), "limit:5:-1", "numbers:box", "rows:tall",
// "motion:off", "frame:rectangle", "side:collapsed", "dugout:off", "menurate:144", "matchrate:60", "graphics:full", "group:2:on", "screen:HomePage", "screens", "layout:home:2", "layout:continue:0", "reset".
internal static class PrefPlan
{
    internal const string Tab = "Outlier", MatchRate = "Match frame rate", MatchRateHelp = "The most frames a second during a match. Lower is easier on the graphics card.",
        Graphics = "Match graphics", GraphicsHelp = "Lighter draws a match faster, with slightly rougher edges and softer shadows.",
        Dugout = "Dugout pop-ups", DugoutHelp = "Advice from your staff over the play. When off, it is still in the Dugout panel.";

    // FM's window has two names (27.2.1): one in a save, and one opened from the start menu, where the tab was missing until 0.53.0 (owner 29 Dec 2026 19:12: "You can't select the
    // outlier preferences tab from the game start screen"). Both are made of the same template
    internal static bool IsWindow(string panel) => panel is "PreferencesFMMenuCard" or "PreferencesFullscreenMenuCard";

    internal const int Colours = 0, Rating = 1, Shown = 2, List = 3, Layout = 4;      // the pages; List: every one of Outlier's screens, opened from Display

    internal sealed class State
    {
        public int Page;                         // one of the five above
        public int Home, Continue;               // the layouts in use
        public bool Narrow;                      // a 16:9 screen
        public bool BarClub, Tint, Screen;       // the top bar in club colour; the tint, and whether it is the club's on screen
        public bool Percent, Training;           // which scale the limits are of: neither, the attributes'
        public int Step = -1;                    // the step whose colour is being picked
        public int View;                         // the page of the preview: Views
        public int Hue = 21;                     // the highlight colour of your own that was last picked
        public bool Sure;                        // Reset was pressed once
        public int Emptied = -1;                 // the saved look whose Clear was pressed once
        public uint? Club;                       // your club's colour
        public Func<string, bool> Shows = _ => true; public bool Waiting, Unsaved;     // which screens are Outlier's from the next start; and whether that is a change
        public float X = -1, Y = -1;             // where the mouse is, in the page
        internal Scale.Ramp Ramp => Training ? Scale.Training : Percent ? Scale.Percentiles : Scale.Attributes;
        // What can be pointed at, and what is said about it at the foot; made with the page
        internal readonly List<(float X, float Y, float W, float H, string Name, string Words)> Helps = new();
        internal float K = 1, PageW, PageH;
        internal readonly List<(float X, float Y, float W, float H)> Rows = new();
        internal (float X, float Y, float W, float H) Row { get { foreach (var a in Rows) if (X >= a.X * K && X < (a.X + a.W) * K && Y >= a.Y * K && Y < (a.Y + a.H) * K) return a; return (Side + 2, 0, 0, 0); } }
        internal (string Name, string Words) Said
        {
            get { foreach (var a in Helps) if (X >= a.X * K && X < (a.X + a.W) * K && Y >= a.Y * K && Y < (a.Y + a.H) * K) return (a.Name, a.Words); return ("", ""); }
        }
    }

    // FM's own words for its eight bands of attributes, from the highest
    internal static readonly string[] Words = { "Elite", "Outstanding", "Very good", "Good", "Average", "Competent", "Reasonable", "Unsuited" };

    private const uint Quiet = Olr.Bar, Rim = Olr.Edge, Strong = Olr.EdgeStrong, Word = Olr.Text, Second = Olr.Soft, On = Olr.Action, Lift = Olr.Lifted, Pure = Olr.White;
    internal const uint Mark = Olr.Accent;

    // The least room it is laid out for; with less it is drawn smaller (Zoom), down to Least
    internal const float MinW = 1240, MinH = 600, Least = 0.55f;
    internal static float Zoom(float w, float h) => Math.Min(1, Math.Min(w / MinW, h / MinH));
    // preferences.py's
    private const float Gap = 18, Across = 36, Head = 34, Row = 38, Help = 34, Wide_ = 264, Step = 30, ListW = 206, Item = 38;

    internal static Bx Make(float w, float h, State s)
    {
        float k = Zoom(w, h);
        w /= k; h /= k;
        s.Helps.Clear(); s.Rows.Clear(); s.K = k; s.PageW = w; s.PageH = h;
        var page = new Bx { W = w, H = h };
        float bh = h - Help - 6, x = ListW + Across, cw = Whole((w - x - Across - Side) / 2), right = w - Side - cw;
        Pages(page.Add(new Bx { Key = "pages", W = ListW, H = bh, Sig = Now }), bh, s);
        if (s.Page == List) Screens(page, x, w - x - Side, bh, s);
        else if (s.Page == Shown) { Settings(new Column(page, s, x, cw), s); var r = new Column(page, s, right, cw); Example(r, "example", 6, Display.RowOf(Row - 4), s, false); Side_(r, s); r.Next("frame", "Tactics pitch", Row).Choose("Player pictures", "Rectangle suits pictures that are cut as an upright card.", Display.Frame, "frame"); r.Next("match", "Match", Row).Choose(Dugout, DugoutHelp, Display.Dugout, "dugout"); }
        else if (s.Page == Rating) { Sets(new Column(page, s, x, cw), s); Limits(new Column(page, s, right, cw), s); }
        else if (s.Page == Layout)
        {
            // as high as four of them allow, so that both lists have cards of one size
            float high = Math.Min(170, Whole((bh - Head - 10 - 3 * CardGap) / 4));
            Cards(new Column(page, s, x, cw), "home", LayoutRule.Home, s.Home, high, s.Shows("HomePage") ? null : "FM's Home is in use");
            Cards(new Column(page, s, right, cw), "continue", LayoutRule.Continue, s.Continue, high, s.Shows("ContinuePanel") ? null : "FM's pop-up is in use");
        }
        else { Skin(new Column(page, s, x, cw), s); Around(new Column(page, s, right, cw), bh, s); }
        page.Kids.Insert(0, Light(s));
        page.Add(Foot(s));
        return page.Zoom(k);
    }

    // The row under the mouse, lit as FM's own are (PrefHelp.cs): under everything, so that only it moves
    private const float Side = 8;
    internal static Bx LightOf(State s) => Light(s).Zoom(s.K);
    private static Bx Light(State s)
    {
        var a = s.Row; var t = new Bx { Key = "ground", Live = "row", X = a.X - Side - 2, Y = a.Y, W = a.W + 2 * Side + 2, H = a.H, Fill = Mark, FillA = a.H > 0 ? 0.13f : 0 };
        t.Add(new Bx { Live = "bar", W = 2, H = a.H, Fill = Mark, FillA = a.H > 0 ? 1 : 0 });
        return t;
    }

    // The line at the foot, by itself: another setting under the mouse changes nothing else (ClubView.Renew)
    // while something waits for Confirm (PrefHold.cs); the first words of it where a setting has much to say
    internal const string NotYet = "Not saved yet", Click = ". Click Confirm to keep changes.";
    internal static Bx FootOf(State s) => Foot(s).Zoom(s.K);
    private static Bx Foot(State s)
    {
        var (name, words) = s.Said; float nw = name == "" ? 0 : Wide(name, 13, true) + 4;
        var t = new Bx { Key = "help", Y = s.PageH - Help, W = s.PageW, H = Help };
        t.Add(new Bx { W = s.PageW, H = 1, Fill = Rim });
        float left = nw + (nw > 0 ? 8 : 0), room = s.PageW - left; bool all = Wide(words, 13) + 24 + 340 <= room; float uw = !s.Unsaved ? 0 : all ? 340 : 110;
        T(t, 0, 9, nw, name, 13, Word, true).Live = "name"; T(t, left, 9, room - uw - (uw > 0 ? 16 : 0), words, 13, Second).Live = "words";
        if (s.Unsaved) T(t, s.PageW - uw, 9, uw, all ? NotYet + Click : NotYet, 13, Pure, false, 1).Live = "saved";
        return t;
    }

    private static float Whole(float v) => (float)Math.Floor(v);
    // Everything of it is made again with another theme, for its pictures are not the theme's
    private static string Now => $"{Theme.Version} {Theme.ClubSet.Key} {Scale.Version} {Display.Version}";

    // Groups one under the other, each a tile: a heading with a line under it, and rows
    private sealed class Column
    {
        public readonly Bx Page; public readonly float X, W; public float Y; private readonly State _s;
        public Column(Bx page, State s, float x, float w) { Page = page; _s = s; X = x; W = w; }

        public Group Next(string key, string title, float h)
        {
            var t = Page.Add(new Bx { Key = key, X = X, Y = Y, W = W, H = Head + h, Sig = Now });
            t.Add(new Bx { Y = 2, W = Math.Min(W, Wide(title, 18, true) + 8), H = 26, Text = title.ToUpperInvariant(), Size = 18, Ink = Sheet.Head, Bold = true, Narrow = true });
            t.Add(new Bx { Y = Head - 2, W = W, H = 2, Fill = Strong });
            var g = new Group { T = t, X = X, Top = Y, W = W, S = _s }; Y += Head + h + Gap; return g;
        }
    }
    private sealed class Group
    {
        public Bx T; public float X, Top, W, At = Head; public State S; private int _n;
        // The next row's top. ink: a row that is the chosen one stands out
        public float Next(string name, string help, bool strong = false, float room = Wide_, float size = 14)
        {
            float y = At; At += Row;
            if (_n++ > 0) T.Add(new Bx { Y = y, W = W, H = 1, Fill = Rim, FillA = 0.6f });
            Outlier.Sheet.T(T, 0, y + 9, W - room - 8, name, size, strong ? Pure : Word, strong);
            if (help != null) { Say(0, y, W, Row, name, help); S.Rows.Add((X, Top + y, W, Row)); }
            return y;
        }
        public void Say(float x, float y, float w, float h, string name, string words) => S.Helps.Add((X + x, Top + y, w, h, name, words));
        public void Choose(string name, string help, Display.Setting s, string act) { var (on, of) = Of(s, act); Choose(name, help, on, of); }
        public void Choose(string name, string help, int on, params (string, string)[] of) { float y = Next(name, help); Choice(T, W - Wide_, y + 4, Wide_, Step, on, of); }
    }

    private static (int On, (string Text, string Do)[] Of) Of(Display.Setting s, string act) => (Array.FindIndex(s.Of, o => o.Key == s.Now), s.Of.Select(o => (o.Name, act + ":" + o.Key)).ToArray());

    // A setting's choices by themselves, for a row of FM's kind elsewhere (MatchPrefs.cs)
    internal static Bx Choices(Display.Setting s, string act)
    {
        var page = new Bx { W = Wide_, H = Step }; var (on, of) = Of(s, act);
        Choice(page.Add(new Bx { Key = act, W = Wide_, H = Step, Sig = Now }), 0, 0, Wide_, Step, on, of);
        return page;
    }

    private static Bx Button(Bx t, float x, float y, float w, float h, string text, string act)
    {
        var b = t.Add(new Bx { X = x, Y = y, W = w, H = h, Fill = Quiet, Edge = Strong, Round = 4, Do = act, Lit = true, Hot = Lift });
        T(b, 0, Whole((h - 2 - 19) / 2), w - 2, text, 13, Word, false, 0);
        return b;
    }

    // Two or more words of which one is chosen
    private static void Choice(Bx t, float x, float y, float w, float h, int on, params (string Text, string Do)[] of)
    {
        var box = t.Add(new Bx { X = x, Y = y, W = w, H = h, Edge = Strong, Round = 4 });
        float one = Whole((w - 2) / of.Length), size = of.Any(o => Wide(o.Text, 13, true) > one - 6) ? 12 : 13;
        for (int i = 0; i < of.Length; i++)
        {
            float cw = i < of.Length - 1 ? one : w - 2 - one * i;
            var c = box.Add(new Bx { X = i * one, W = cw, H = h - 2, Fill = i == on ? On : null, Round = 3 });
            if (i != on) { c.Do = of[i].Do; c.Lit = true; c.Hot = Lift; }
            if (i > 0 && i != on && i - 1 != on) box.Add(new Bx { X = i * one, W = 1, H = h - 2, Fill = Strong });
            T(c, 0, Whole((h - 2 - 19) / 2), cw, of[i].Text, size, i == on ? Pure : Second, i == on, 0);
        }
    }

    // ---- the list at the left ------------------------------------------------------------------------------------------------------

    private static readonly string[] Named = { "Colours", "Rating colours", "Display", "Layouts" };
    private static readonly int[] PageOf = { Colours, Rating, Shown, Layout };
    private static void Pages(Bx t, float h, State s)
    {
        t.Add(new Bx { X = ListW - 1, W = 1, H = h, Fill = Rim });
        for (int i = 0; i < Named.Length; i++)
        {
            bool on = PageOf[i] == (s.Page == List ? Shown : s.Page);
            var b = t.Add(new Bx { Y = i * Item, W = ListW - 1, H = Item, Fill = on ? Lift : null });
            if (on) b.Add(new Bx { W = 3, H = Item, Fill = Mark });
            if (!on || s.Page == List) { b.Do = "page:" + PageOf[i]; b.Lit = true; b.Hot = Lift; }
            T(b, 20, 9, ListW - 30, Named[i], 14, on ? Pure : Second, on);
        }
        Button(t, 0, h - 34, ListW - 20, 32, s.Sure ? "Press again to reset" : s.Page == List ? "Outlier everywhere" : "Reset this page", "reset");
        s.Helps.Add((0, h - 34, ListW - 20, 32, s.Page == List ? "Outlier everywhere" : "Reset this page", s.Page switch
        {
            List => "Every screen in Outlier's version again.",
            Colours => "All colours on this page as Outlier comes. Saved looks stay.",
            Rating => "The colour set and all limits as Outlier comes. Saved looks stay.",
            Layout => "Both layouts as Outlier comes: Matchday and Full.",
            _ => "Tables, movement and frame rates as Outlier comes. The screens stay as chosen.",
        }));
    }

    // ---- Colours -------------------------------------------------------------------------------------------------------------------

    private static void Skin(Column c, State s)
    {
        const float gap = 8, card = 50, chip = 34; float cw = Whole((c.W - 2 * gap) / 3);
        int rows = (Theme.All.Length + 2) / 3;
        var g = c.Next("themes", "Colour theme", 10 + rows * (card + gap) - gap);
        for (int i = 0; i < Theme.All.Length; i++)
        {
            var set = Theme.All[i]; bool on = Theme.Choice == set.Key; var of = set.Neutral == null ? Theme.ClubSet : set;
            float x = i % 3 * (cw + gap), y = Head + 10 + i / 3 * (card + gap);
            var b = g.T.Add(new Bx { X = x, Y = y, W = cw, H = card, Fill = on ? On : null, Edge = on ? Mark : Rim, Round = 6 });
            if (!on) { b.Do = "theme:" + set.Key; b.Lit = true; b.Hot = Lift; b.HotEdge = Mark; }
            // its panels, with its highlight colour on them
            b.Add(new Bx { X = 12, Y = 11, W = 34, H = 26, Fill = Theme.Raw(of.Neutral[2]), Edge = Theme.Raw(of.Neutral[7]), Round = 4 }).Add(new Bx { X = 5, Y = 5, W = 22, H = 14, Fill = Theme.Raw(of.Accent[3]), Round = 2 });
            T(b, 56, 14, cw - 60, set.Name, 14, on ? Pure : Word, on);
            g.Say(x, y, cw, card, set.Name, set.Neutral == null ? "Panels, buttons and menus in your club's colour." : "Panels, buttons and menus in this colour.");
        }

        // the theme's, the ready-made ones, and one of your own from the strip under them
        const int across = 5; const float strip_ = 20; float one = Whole((c.W - (across - 1) * gap) / across), tick = c.W / Theme.Hues; int lines = (Theme.Accents.Length + 1 + across) / across, mine = Theme.CustomOf(Theme.Accent);
        g = c.Next("accent", "Highlight colour", 10 + lines * (chip + gap) + strip_);
        for (int i = 0; i <= Theme.Accents.Length + 1; i++)
        {
            bool custom = i > Theme.Accents.Length, on = custom ? mine >= 0 : i == 0 ? Theme.Accent == null : Theme.Accent == Theme.Accents[i - 1];
            var a = custom ? Theme.Custom(mine >= 0 ? mine : s.Hue) : i == 0 ? null : Theme.Accents[i - 1]; var of = (a ?? Theme.Based).Accent;
            float x = i % across * (one + gap), y = Head + 10 + i / across * (chip + gap);
            var b = g.T.Add(new Bx { X = x, Y = y, W = one, H = chip, Fill = Theme.Raw(of[2]), Edge = on ? Pure : Theme.Raw(of[3]), Round = 5 });
            if (!on) { b.Do = "accent:" + (custom ? "custom" : a?.Key ?? "theme"); b.Lit = true; b.Hot = Theme.Raw(of[3]); b.HotEdge = Pure; }
            T(b, 0, 7, one - 2, a?.Name ?? "Theme", 13, Theme.Raw(of[6]), on, 0);
            g.Say(x, y, one, chip, a?.Name ?? "Theme", custom ? "Headings, buttons and picked rows in a colour of your own: press one in the strip below." : a == null ? "Headings, buttons and picked rows in the theme's own colour." : "Headings, buttons and picked rows in this colour, on any theme.");
        }
        for (int i = 0; i < Theme.Hues; i++)
        {
            float x = Whole(i * tick), y = Head + 10 + lines * (chip + gap), tw = Whole((i + 1) * tick) - x; var of = Theme.Custom(i).Accent;
            var b = g.T.Add(new Bx { X = x, Y = y, W = tw, H = strip_, Fill = Theme.Raw(of[4]), Edge = i == mine ? Pure : null });
            if (i != mine) { b.Do = "accent:" + Theme.Custom(i).Key; b.Lit = true; b.Hot = Theme.Raw(of[5]); }
            g.Say(x, y, tw, strip_, "Custom", "Headings, buttons and picked rows in this colour, on any theme.");
        }

        g = c.Next("looks", "Saved looks", Display.Slots * Row);
        for (int i = 0; i < Display.Slots; i++)
        {
            string line = Display.Looks[i]; const float bw = 92, strip = 60;
            if (line == "")
            {
                float ey = g.Next($"Look {i + 1}", "Keeps everything on this page, and the rating colours.", false, bw); Button(g.T, c.W - bw, ey + 4, bw, Step, "Save here", $"slot:{i}:save"); continue;
            }
            var (theme, set) = Display.Named(line); string full = $"{theme}, {set}"; float room = 2 * bw + gap + strip + 14, y;
            y = g.Next(Wide(full, 14) <= c.W - room - 8 ? full : theme, $"{full}. Load puts all its colours back. Clear makes room for another.", false, room);
            var d = Display.Read(line); var of = Theme.All.FirstOrDefault(t => t.Key == (d.TryGetValue("theme", out var k) ? k : "")) ?? Theme.Own; if (of.Neutral == null) of = Theme.ClubSet;
            var high = d.TryGetValue("accent", out var ak) ? Theme.AccentOf(ak) : null; var rgb = Display.Rgb(line);
            Strip(g.T, c.W - room + 4, y + 12, strip, 14, new[] { of.Neutral[2], (high ?? of).Accent[3], rgb[1], rgb[4], rgb[7] });
            Button(g.T, c.W - 2 * bw - gap, y + 4, bw, Step, "Load", $"slot:{i}:load"); Button(g.T, c.W - bw, y + 4, bw, Step, s.Emptied == i ? "Clear it?" : "Clear", $"slot:{i}:clear");
        }
    }

    private static void Around(Column c, float bh, State s)
    {
        var g = c.Next("around", "Pages", 4 * Row);
        g.Choose("Top bar", "The bar at the top of every screen, in the theme's colour or your club's.", s.BarClub ? 1 : 0, ("Theme", "bar:theme"), ("Your club", "bar:club"));
        g.Choose("Page background", "The page behind the panels. Club fade is your club's colour from the top down.", Display.Behind, "behind");
        g.Choose("Club tint", "A little club colour behind every page, of your club or of the club on screen.", !s.Tint ? 0 : s.Screen ? 2 : 1, ("Off", "tint:off"), ("Your club", "tint:yours"), ("On screen", "tint:screen"));
        g.Choose("Pitch colour", "The pitch in Tactics, roles and line-ups.", Array.FindIndex(Theme.Pitches, p => p.Key == Theme.Pitch), Theme.Pitches.Select(p => (p.Name, "pitch:" + p.Key)).ToArray());

        float ph = Math.Min(290, bh - c.Y - Head - 10), w = c.W;
        g = c.Next("preview", "Preview", ph + 10); g.T.Sig += $" {s.BarClub} {s.Tint} {s.Club} {s.View}";
        uint club = s.Club ?? Theme.ClubSet.Accent[3];
        var t = g.T.Add(new Bx { Y = Head + 10, W = w, H = ph, Fill = s.Tint ? Theme.Raw(Theme.Tinted(club)) : Olr.Deep, Edge = Rim, Round = 6, Clip = true }); w -= 2; ph -= 2;
        const float bar = 36; string how = Display.Behind.Now;
        if (how != "plain") t.Add(new Bx { Y = bar, W = w, H = ph - bar, Sig = how + club, Draw = p =>
        {
            // as the page has it: the light of olr-bd-wash.png (backdrop.py) in this colour
            if (how == "fade") { const int n = 48; float one = (ph - bar) / n; for (int i = 0; i < n; i++) p.Rect(0, i * one, w, one, Theme.Raw(Theme.Faded(club)), (float)Math.Exp(-Math.Pow((i / (double)n + 0.05) / 0.75, 2))); return; }
            for (float x = 24; x < w; x += 24) p.Rect(x, 0, 1, ph - bar, Olr.Text, 0.07f);
            for (float y = 24; y < ph - bar; y += 24) p.Rect(0, y, w, 1, Olr.Text, 0.07f);
        } });
        var top = t.Add(new Bx { W = w, H = bar, Fill = s.BarClub ? Theme.Raw(club) : Olr.Lifted }); uint ink = s.BarClub && Light(club) ? Olr.OnFill : Pure;
        float tx = 8;
        for (int i = 0; i < Views.Length; i++)
        {
            bool on = i == s.View; float tw = Wide(Views[i], 13, true) + 20; var tab = top.Add(new Bx { X = tx, W = tw, H = bar });
            T(tab, 0, 8, tw, Views[i], 13, ink, on, 0); if (on) tab.Add(new Bx { X = 8, Y = bar - 3, W = tw - 16, H = 3, Fill = s.BarClub ? ink : Mark });
            else { tab.Do = "view:" + i; tab.Lit = true; tab.Hot = s.BarClub ? null : Olr.Bar; }
            g.Say(1 + tx, Head + 11, tw, bar, Views[i], "The preview with this page open."); tx += tw;
        }
        var go = top.Add(new Bx { X = w - 92, Y = 5, W = 80, H = 26, Fill = On, Edge = Mark, EdgeA = 0.5f, Round = 4, Do = "view:" + (s.View + 1) % Views.Length + ":next", Lit = true, Hot = Olr.Main }); T(go, 0, 3, 78, "Continue", 13, Pure, false, 0);
        g.Say(1 + w - 92, Head + 16, 80, 26, "Continue", "The next page of the preview.");
        const float edge = 16; float inner = ph - bar - 2 * edge, py = bar + edge;
        Bx Panel(float x, float pw, string title)
        {
            var panel = t.Add(new Bx { X = x, Y = py, W = pw, H = inner, Fill = Olr.Tile, Edge = Rim, Round = 6 });
            panel.Add(new Bx { X = 14, Y = 7, W = Wide(title, 16, true) + 8, H = 23, Text = title.ToUpperInvariant(), Size = 16, Ink = Sheet.Head, Bold = true, Narrow = true });
            return panel;
        }
        if (s.View == 2) { Week(Panel(edge, w - 2 * edge, "This week"), w - 2 * edge, inner); return; }
        float pitch = Whole(Math.Min(w * (s.View == 1 ? 0.4f : 0.28f), inner * (s.View == 1 ? 0.95f : 0.72f))), left = w - pitch - 3 * edge;
        var grass = t.Add(new Bx { X = w - edge - pitch, Y = py, W = pitch, H = inner, Sig = "pitch" + Theme.Pitch, Draw = p => Grass(p, pitch, inner) });
        if (s.View == 0) { Players(Panel(edge, left, "First team"), 14, 36, left - 30, Math.Min(5, (int)((inner - 40) / 32)), 32, s, false, 1); return; }
        Eleven(Panel(edge, left, "Formation"), left, inner, grass, pitch);
    }

    internal static readonly string[] Views = { "Squad", "Tactics", "Training" };

    // The preview's Tactics: the positions in their colours, on the pitch and in a list
    private static readonly (string Name, uint Ink, (float X, float Y)[] At)[] Lines =
    {
        ("Strikers", Olr.Forward, new[] { (.22f, .20f), (.5f, .13f), (.78f, .20f) }), ("Midfielders", Olr.Midfield, new[] { (.28f, .44f), (.72f, .44f), (.5f, .57f) }),
        ("Defenders", Olr.Defence, new[] { (.13f, .70f), (.37f, .76f), (.63f, .76f), (.87f, .70f) }), ("Goalkeeper", Olr.Keeper, new[] { (.5f, .91f) }),
    };
    private static void Eleven(Bx t, float w, float h, Bx grass, float pitch)
    {
        const float dot = 14; float row = Math.Min(32, (h - 44) / Lines.Length), y = 38;
        T(t, w - 74, 9, 60, "4-3-3", 14, Word, true, 1);
        foreach (var (name, ink, at) in Lines)
        {
            if (y > 38) t.Add(new Bx { X = 14, Y = y, W = w - 30, H = 1, Fill = Rim, FillA = 0.6f });
            float mid = y + Whole((row - 20) / 2); t.Add(new Bx { X = 14, Y = mid + 4, W = 12, H = 12, Fill = ink, Round = 6 });
            T(t, 34, mid, w - 90, name, 14, Word); T(t, w - 46, mid, 30, at.Length.ToString(Inv), 14, Second, true, 1); y += row;
            foreach (var (x, up) in at) grass.Add(new Bx { X = Whole(x * pitch - dot / 2), Y = Whole(up * h - dot / 2), W = dot, H = dot, Fill = ink, Edge = Pure, Round = dot / 2 });
        }
    }

    // The preview's Training: a week, its match day picked
    private static readonly (string Day, string First, string Then)[] Days =
    {
        ("Mon", "Recovery", "Rest"), ("Tue", "Passing", "Pressing"), ("Wed", "Physical", "Finishing"), ("Thu", "Tactical", "Corners"), ("Fri", "Preview", "Rest"), ("Sat", "Match", null), ("Sun", "Rest", "Rest"),
    };
    private static void Week(Bx t, float w, float h)
    {
        const float gap = 5; float one = Whole((w - 28 - 6 * gap) / 7), high = Math.Min(64, (h - 72) / 2 - gap);
        for (int i = 0; i < Days.Length; i++)
        {
            var (day, first, then) = Days[i]; float x = 14 + i * (one + gap); bool match = then == null;
            T(t, x, 38, one, day, 12, match ? Pure : Second, match, 0);
            void Session(string what, float y, float sh)
            {
                bool rest = what == "Rest"; var b = t.Add(new Bx { X = x, Y = y, W = one, H = sh, Fill = match ? On : rest ? null : Lift, Edge = match ? Mark : Rim, Round = 4 });
                T(b, 0, Whole((sh - 2 - 17) / 2), one - 2, what, 11, match ? Pure : rest ? Second : Word, match, 0);
            }
            if (match) Session(first, 62, 2 * high + gap); else { Session(first, 62, high); Session(then, 62 + high + gap, high); }
        }
    }

    private static bool Light(uint c) => 0.299 * (c >> 16 & 255) + 0.587 * (c >> 8 & 255) + 0.114 * (c & 255) > 150;

    private static void Grass(IPen p, float w, float h)
    {
        uint ground = Theme.PitchOf(Theme.Pitch), line = Theme.Raw(Theme.Blend(ground, 0xFFFFFF, 0.42));
        p.Rect(0, 0, w, h, Theme.Raw(ground), 1);
        void L(float a, float b, float c, float d) => p.Line(5 + a * (w - 10), 5 + b * (h - 10), 5 + c * (w - 10), 5 + d * (h - 10), line, 1, 1);
        L(0, 0, 1, 0); L(1, 0, 1, 1); L(1, 1, 0, 1); L(0, 1, 0, 0); L(0, .5f, 1, .5f);
        foreach (int e in new[] { 0, 1 }) { float g = e == 0 ? .16f : .84f; L(.22f, e, .22f, g); L(.22f, g, .78f, g); L(.78f, g, .78f, e); }
        p.Ring(w / 2, h / 2, w * 0.16f, line, 1, 1);
    }

    // ---- three players, as the tables show them ------------------------------------------------------------------------------------

    private static readonly (string Name, int[] V, int[] P)[] Squad =
    {
        ("J. Bellamy", new[] { 17, 12, 15 }, new[] { 92, 48, 81 }), ("T. Osei", new[] { 9, 18, 6 }, new[] { 22, 95, 12 }), ("M. Lindqvist", new[] { 13, 11, 20 }, new[] { 64, 41, 100 }),
        ("R. Aldana", new[] { 14, 8, 16 }, new[] { 70, 33, 86 }), ("K. Brandt", new[] { 4, 10, 19 }, new[] { 8, 55, 97 }), ("P. Novak", new[] { 11, 15, 7 }, new[] { 52, 78, 28 }),
    };

    private static readonly int[,] Sessions = { { 745, 812, 768 }, { 688, 705, 721 }, { 830, 779, 801 }, { 660, 732, 695 }, { 612, 648, 672 }, { 715, 742, 690 } };      // training's ratings

    // picked: the row that is a picked one, -1 none
    private static void Players(Bx t, float x, float y, float w, int n, float row, State s, bool percent, int picked = -1, bool training = false)
    {
        var r = training ? Scale.Training : percent ? Scale.Percentiles : Scale.Attributes; const float col = 54; bool box = Display.Numbers.Is("box") && !percent;
        for (int i = 0; i < n; i++)
        {
            var (name, v, share) = Squad[i % Squad.Length]; float ry = y + i * row, mid = ry + Whole((row - 20) / 2);
            if (i == picked) t.Add(new Bx { X = x - 8, Y = ry, W = w + 16, H = row, Fill = Olr.Picked, Round = 3 }); else if (i > 0 && i != picked + 1) t.Add(new Bx { X = x, Y = ry, W = w, H = 1, Fill = Rim, FillA = 0.6f });
            T(t, x, mid, w - 3 * col - 8, name, 14, Word);
            for (int j = 0; j < 3; j++)
            {
                if (training) { int of = Sessions[i % Squad.Length, j]; uint tc = Theme.Raw(r.Plain(r.Step(of))); var pill = t.Add(new Bx { X = x + w - (3 - j) * (col + 6) + 5, Y = ry + Whole((row - 22) / 2), W = 50, H = 22, Fill = tc, Round = 4 }); T(pill, 0, 1.5f, 50, (of / 100.0).ToString("0.00", Inv), 13, MatchDayPlan.Ink(tc, Olr.OnFill), true, 0); continue; }
                int one = percent ? share[j] : v[j]; uint c = Theme.Raw(r.Plain(r.Step(one))); float cx = x + w - (3 - j) * col;
                if (box) { float bh = Math.Min(24, row - 4); var b = t.Add(new Bx { X = cx + (col - 34) / 2, Y = ry + Whole((row - bh) / 2), W = 34, H = bh, Fill = c, Round = 4 }); T(b, 0, Whole((bh - 20) / 2), 34, one.ToString(Inv), 14, Olr.OnFill, true, 0); }
                else T(t, cx, mid, col, one.ToString(Inv), 14, c, true, 0);
            }
        }
    }

    private static void Example(Column c, string key, int n, float row, State s, bool percent, bool training = false)
    {
        var g = c.Next(key, key == "sample" ? "Example players" : "Preview", 10 + n * row + 12);
        var t = g.T.Add(new Bx { Y = Head + 10, W = c.W, H = n * row + 12, Fill = Olr.Deep, Edge = Rim, Round = 6 });
        Players(t, 14, 5, c.W - 30, n, row, s, percent, -1, training);
    }

    // ---- Rating colours ------------------------------------------------------------------------------------------------------------

    private static string About(string set) => set switch
    {
        "gradient" => "Eight colours from red to green", "clear" => "Red, orange, yellow and green, two steps each", "best" => "Colour only for the highest and the lowest",
        "cb" => "Orange to blue, for red-green colour blindness", "one" => "One colour, lighter as it gets higher", "medals" => "Bronze, silver and gold for the highest", _ => "Outlier's first colours, from grey to gold",
    };

    private static void Sets(Column c, State s)
    {
        var r = s.Ramp; var g = c.Next("sets", "Colour set", (Scale.Presets.Length + 1) * Row);
        foreach (var set in Scale.Presets.OrderBy(p => p.Key != "gradient").Append(null))
        {
            bool on = set == null ? r.Edited : r.Base == set && !r.Edited;
            var rgb = set != null ? Enumerable.Range(0, Scale.Steps).Select(i => r.Of(set, i)).ToArray() : (r.Edited ? Enumerable.Range(0, Scale.Steps).Select(r.Plain).ToArray() : r.MineRgb());
            string name = set?.Name ?? "My own", help = set == null ? "The colours you changed in the list at the right." : About(set.Key) + ", for attributes, percentiles, match and training ratings, form and condition.";
            var row = g.T.Add(new Bx { Y = g.At + 1, W = c.W, H = Row - 1, Fill = on ? On : null, Round = 4 });
            if (!on && rgb != null) { row.Do = set == null ? "mine" : "look:" + set.Key; row.Lit = true; row.Hot = Lift; }
            float y = g.At; if (y > Head) g.T.Add(new Bx { Y = y, W = c.W, H = 1, Fill = Rim, FillA = 0.6f }); g.At += Row; g.Say(0, y, c.W, Row, name, help);
            T(row, 10, 8, c.W - Wide_ - 28, name, 14, on ? Pure : Word, on);
            if (rgb == null) T(row, c.W - Wide_ - 10, 9, Wide_, "Change a colour in the list", 13, Second, false, 1); else Strip(row, c.W - Wide_ - 10, 12, Wide_, 12, rgb);
        }
        Example(c, "sample", 3, Row - 4, s, s.Percent, s.Training);
    }

    private static void Strip(Bx t, float x, float y, float w, float h, uint[] rgb)
    {
        float one = w / rgb.Length;
        t.Add(new Bx { X = x, Y = y, W = w, H = h, Draw = p => { for (int i = 0; i < rgb.Length; i++) p.Rect(i * one, 0, one - 1, h, Theme.Raw(rgb[i]), 1); }, Sig = string.Join(",", rgb) });
    }

    private static void Limits(Column c, State s)
    {
        var r = s.Ramp; const float chip = 40, sign = 28, num = 62;
        var g = c.Next("limits", "Limits and colours", (Scale.Steps + 1) * Row); float w = c.W, right = w - chip - 12, left = right - 2 * sign - num;
        if (r.Moved || r.Edited) { Button(g.T, w - 130, 0, 130, 26, "Reset this list", "list"); g.Say(w - 130, 0, 130, 26, "Reset this list", "Standard limits and the set's colours, for the list on show only."); }
        g.Choose("Ratings", s.Training ? "How each player trains. Match ratings have the colours of percentiles." : "Which ratings the list below is for. A colour set is always for all three.", s.Training ? 2 : s.Percent ? 1 : 0, ("Attributes", "scale:attr"), ("Percentiles", "scale:pct"), ("Training", "scale:training"));
        for (int step = Scale.Steps - 1; step >= 0; step--)
        {
            string name = s.Percent || s.Training ? r.Names[step] : Words[Scale.Steps - 1 - step];
            float y = g.Next(name, s.Percent ? "Press the colour to choose another." : step == 0 ? "Everything under the limit above it. Press the colour to choose another." : "Move where it begins with minus and plus. Press the colour to choose another.", false, w - left);
            if (!s.Percent)
            {
                if (!s.Training || step > 0) T(g.T, left + sign, y + 9, num, s.Training ? r.Start(step) : r.Names[step], 14, Word, true, 0);
                if (step > 0) foreach (int by in new[] { -1, 1 })
                {
                    bool can = r.CanLimit(step, by);
                    var b = g.T.Add(new Bx { X = by < 0 ? left : right - sign, Y = y + 5, W = sign, H = sign, Round = 4 });
                    if (can) { b.Do = $"limit:{step}:{by}"; b.Lit = true; b.Hot = Lift; }
                    b.Add(new Bx { W = sign, H = sign, Draw = p => { p.Rect(9, 13, 10, 2, can ? Word : Strong, 1); if (by > 0) p.Rect(13, 9, 2, 10, can ? Word : Strong, 1); }, Sig = can ? "1" : "0" });
                }
            }
            bool open = s.Step == step; uint col = Theme.Raw(r.Plain(step));
            g.T.Add(new Bx { X = w - chip, Y = y + 9, W = chip, H = 21, Fill = col, Edge = open ? Pure : Olr.Deep, Round = 4, Do = "step:" + step, Lit = true, Hot = col, HotEdge = Pure });
        }
        if (s.Step < 0) return;

        const int across = 12; const float gap = 6, high = 30; float one = Whole((w - (across - 1) * gap) / across);
        g = c.Next("pick", "Colour for " + r.Names[s.Step], 10 + 2 * high + gap);
        Button(g.T, w - 80, 0, 80, 26, "Done", "step:" + s.Step); if (r.Own(s.Step) >= 0) Button(g.T, w - 80 - 8 - 110, 0, 110, 26, "Undo colour", "swatch:-1");
        for (int k = 0; k < Scale.Swatches.Length; k++)
        {
            bool on = r.Own(s.Step) == k; uint col = Theme.Raw(Scale.Swatches[k]);
            g.T.Add(new Bx { X = k % across * (one + gap), Y = Head + 10 + k / across * (high + gap), W = one, H = high, Fill = col, Edge = on ? Pure : Olr.Deep, Round = 4, Do = "swatch:" + k, Lit = true, Hot = col, HotEdge = Pure });
        }
    }

    // ---- Display -------------------------------------------------------------------------------------------------------------------

    private const string Next_ = "Changes apply when FM is next started.";

    private static void Settings(Column c, State s)
    {
        var g = c.Next("tables", "Tables", 2 * Row);
        g.Choose("Attributes", "How an attribute is shown in lists and on the player page.", Display.Numbers, "numbers");
        g.Choose("Row height", "How high the rows of tables are, on every page.", Display.Rows, "rows");
        g = c.Next("movement", "Movement", 4 * Row);
        g.Choose("Animations", "Fades and small animations between screens.", Display.Motion, "motion");
        g.Choose("Menu frame rate", "The most frames a second outside a match. Never more than your monitor shows.", Display.MenuRate, "menurate");
        g.Choose(MatchRate, MatchRateHelp, Display.MatchRate, "matchrate");
        g.Choose(Graphics, GraphicsHelp, Display.Graphics, "graphics");
        g = c.Next("screens", "Outlier screens", (Display.Screens.Length + 1) * Row);
        if (s.Waiting) T(g.T, c.W - 300, 5, 300, Next_, 13, Pure, false, 1);
        for (int i = 0; i < Display.Screens.Length; i++)
        {
            var (name, of) = Display.Screens[i]; int on = of.Count(o => s.Shows(o.Key));
            g.Choose(on > 0 && on < of.Length ? $"{name} ({on} of {of.Length})" : name, Screens_(of.Select(o => o.Name).ToArray()), on == of.Length ? 0 : on == 0 ? 1 : -1, ("Outlier", $"group:{i}:on"), ("FM", $"group:{i}:off"));
        }
        float y = g.Next("Each screen by itself", "Outlier's or FM's version, screen by screen. " + Next_, false, 130); Button(g.T, c.W - 130, y + 4, 130, Step, "Choose screens", "screens");
    }

    // As many as the line at the foot holds; "Choose screens" has them all
    private static string Screens_(string[] all) { int n = all.Length; string Said() => string.Join(", ", all.Take(n)) + (n < all.Length ? $" and {all.Length - n} more." : "."); while (n > 1 && Said().Length > 140) n--; return Said(); }

    // The list of main pages. What it costs at 16:9 is said where it is picked (SideSize.cs)
    private static void Side_(Column c, State s)
    {
        var g = c.Next("side", "Side list", Row);
        g.Choose("Main pages", "Collapsed shows icons and opens as you point at it." + (s.Narrow ? " Expanded makes the whole screen a little smaller." : "") + " Changes as this window closes.",
            Display.SideWhole(s.Narrow) ? 0 : 1, ("Expanded", "side:expanded"), ("Collapsed", "side:collapsed"));
    }

    // ---- Layouts -------------------------------------------------------------------------------------------------------------------

    private const float CardGap = 8;
    // Two across: a small picture of each, its name and a line about it. off: Outlier's version isn't in use, so none of them shows
    private static void Cards(Column c, string act, LayoutRule.Choice of, int now, float high, string off)
    {
        int rows = (of.Names.Length + 1) / 2; float cw = Whole((c.W - CardGap) / 2), pw = cw - 2, ph = high - 2 - 50;
        var g = c.Next(act, of.Title, 10 + rows * (high + CardGap) - CardGap);
        if (off != null) T(g.T, c.W - 240, 5, 240, off, 13, Pure, false, 1);
        for (int i = 0; i < of.Names.Length; i++)
        {
            bool on = i == now; float x = i % 2 * (cw + CardGap), y = Head + 10 + i / 2 * (high + CardGap);
            var b = g.T.Add(new Bx { X = x, Y = y, W = cw, H = high, Fill = on ? On : null, Edge = on ? Mark : Rim, Round = 6, Clip = true });
            if (!on) { b.Do = $"layout:{act}:{i}"; b.Lit = true; b.Hot = Lift; b.HotEdge = Mark; }
            var pic = b.Add(new Bx { W = pw, H = ph, Fill = Olr.Deep });
            foreach (var p in LayoutRule.Sketch(of, i))
                pic.Add(new Bx { X = p.X * pw / 100, Y = p.Y * ph / 44, W = p.W * pw / 100, H = p.H * ph / 44, Round = 2, Fill = p.How == 2 ? on ? Mark : Olr.MainEdge : p.How == 1 ? Olr.Picked : Olr.Bar });
            T(b, 12, ph + 6, pw - 20, of.Names[i], 14, on ? Pure : Word, true); T(b, 12, ph + 26, pw - 16, of.Hints[i], 12, on ? Word : Second);
            g.Say(x, y, cw, high, of.Names[i], of.Hints[i] + ".");
        }
    }

    // Every one of Outlier's screens
    private static void Screens(Bx page, float x, float w, float h, State s)
    {
        const float pair = 104; float cw = Whole((w - 2 * Across) / 3); Column c = null;
        for (int i = 0; i < Display.Screens.Length; i++)
        {
            if (i % 2 == 0) c = new Column(page, s, i == 4 ? x + w - cw : x + i / 2 * (cw + Across), cw);
            var (name, of) = Display.Screens[i]; var g = c.Next("group" + i, name, of.Length * Row);
            foreach (var one in of)
            {
                float y = g.Next(one.Name, "Outlier's version of it or FM's. " + Next_, false, pair, 13);
                Choice(g.T, cw - pair, y + 4, pair, Step, s.Shows(one.Key) ? 0 : 1, ("Outlier", "screen:" + one.Key), ("FM", "screen:" + one.Key));
            }
        }
        var t = page.Add(new Bx { Key = "back", X = c.X, Y = c.Y, W = cw, H = 62 });
        T(t, 0, 0, cw, Next_, 13, s.Waiting ? Pure : Second); Button(t, cw - 130, 28, 130, 32, "Back to Display", "page:2");
    }
}
