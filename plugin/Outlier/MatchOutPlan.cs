using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using static Outlier.Sheet;

namespace Outlier;

// The way out of a page that isn't the match's own, opened over a match or in the screens around one (owner 24 Dec 2026 21:04, on 0.24.0: "There is no option to close
// out from windows accessed via the player hover."). FM has two kinds of page for most of what a link leads to: a card with a cross for a match (FM's layer CardBody)
// and a whole page for everywhere else (ReportBody), which is left by FM's bar on top. During a match that bar isn't there. Contract and Fitness have no card, so in
// a match they are whole pages without a way out. MatchOut.cs puts a line over such a page, in the room FM keeps free under the match's bar: what it is, and Close.
// No Unity or FM types here (tests: MatchOutTests.cs).
internal static class MatchOutRule
{
    // The four pages of the match itself on that layer, and FM's buttons for them in the match's bar
    private static readonly Dictionary<string, string> Tools = new() { ["MatchTactics"] = "Tactics", ["MatchSetPiecesTool"] = "SetPieces", ["MatchPenaltiesTool"] = "Penalties", ["MatchOppositionInstructionsTool"] = "OppositionInstructions" };
    internal static string Button(string page) => page != null && Tools.TryGetValue(page, out var b) ? b : "";

    // The screens around a match, over which such a page has no bar of FM's either. Outside of all that it has, and nothing is added
    private static readonly string[] Around = { "TeamNewsPanel", "TeamTalkPanel", "TunnelInterviewPanel", "TeamLineupPanel", "PreMatchLeagueTablePanel", "HalfTimeTeamReport", "FullTimeTeamReport", "PostMatchTunnelInterviewPanel", "PostMatchNewsPanel" };
    internal static bool Flows(string page) => Array.IndexOf(Around, page) >= 0;
    // Breaking News has a bar of its own kind: neither the match's nor the breaks' is ever there to be measured (every opening over it on 27 Dec 2026)
    internal static bool Barless(string page) => page == "PostMatchNewsPanel";

    // Messages after Breaking News is where the game goes on, not a page over it: the match is over, and it has the bar and the side list (0.48.2, 28 Dec 2026: a second
    // heading "MESSAGES ... Close" over it)
    internal static bool GoesOn(string page, bool match, bool news) => !match && news && page == "PortalMessagesTool";

    // layer: the one of FM's the page stands in. The match's own pages have their way on in the bar, and so have FM's set-up pages with a pitch
    internal static bool Needs(string layer, string page, bool match, bool around) =>
        (match || around) && layer == "ReportBody" && !string.IsNullOrEmpty(page) && Button(page) == "" && !Flows(page) && !page.StartsWith("OnThePitch", StringComparison.Ordinal);

    // Where closing leads: to the page of the match this one took the place of, if that went no longer ago than a moment. A page opened from such a page leads to
    // where the first of them was opened
    internal const float Moment = 0.5f;
    internal static string From(bool chained, string before, string tool, bool there, float gone) => chained ? before : tool != "" && (there || gone < Moment) ? tool : "";

    // What the page is called where FM doesn't say it: from its own name for it ("PlayerReportFitnessCard": "Fitness")
    private static readonly Dictionary<string, string> Known = new() { ["PlayerContractCard"] = "Contract", ["PlayerReportFitnessCard"] = "Fitness", ["CareerStatsCard"] = "Career stats", ["PlayerReportDevelopmentProgressReportCard"] = "Development" };
    internal static string Called(string page, string fm)
    {
        fm = (fm ?? "").Trim(); if (fm.Length > 1) return fm; if (Known.TryGetValue(page ?? "", out var s)) return s;
        var words = Regex.Matches(page ?? "", "[A-Z]+(?![a-z])|[A-Z]?[a-z]+").Select(m => m.Value).ToList(); while (words.Count > 1 && words[^1] is "Card" or "Tool" or "Tabbed" or "Site") words.RemoveAt(words.Count - 1);
        s = string.Join(" ", words).ToLowerInvariant(); return s == "" ? "" : char.ToUpperInvariant(s[0]) + s[1..];
    }

    // The room over the page: gap, how far it begins under the match's bar, NaN while that isn't known; since: how long the page has been there. Up: the line's height
    // over the page; Inside: the page gives it room at its own top instead. (0, false): not known yet. none: no such bar will come (Barless),
    // so the line comes with the page; 0.36 s later it pushed down a page that was already up (0.43.0)
    internal const float Least = 24, Most = 48, Own = 36, Wait = 0.35f;
    internal static (float High, bool Inside) Room(float gap, bool cut, float since, bool none = false) => gap is >= Least and <= 60 && !cut ? (Math.Min(gap, Most), false) : float.IsNaN(gap) && since < Wait && !none ? (0, false) : (Own, true);
}

// Closing it, one press at a time: FM's button for the page he came from takes its place at once; without one, or where that doesn't take, FM closes it
internal sealed class MatchLeave
{
    internal enum Do { Nothing, Button, Close, Lost }
    internal const float Takes = 0.8f, Again = 1f; private float _from, _at = -100; private int _buttons, _closes; private bool _back;
    public bool On { get; private set; } public float From => _from;
    public void Start(bool back, float now) { if (On) return; On = true; _back = back; _from = now; _at = -100; _buttons = _closes = 0; }
    public void End() => On = false;
    // button: FM's button for where he came from can be pressed
    public Do Look(bool button, float now)
    {
        if (!On) return Do.Nothing;
        if (_back && _buttons == 0 && button) { _buttons++; _at = now; return Do.Button; }
        if (_back && _closes == 0 && now - (_buttons > 0 ? _at : _from) < (_buttons > 0 ? Takes : 0.1f)) return Do.Nothing;
        if (_closes > 0 && now - _at < Again) return Do.Nothing; if (_closes >= 3) { On = false; return Do.Lost; } _closes++; _at = now; return Do.Close;
    }
}

internal static class MatchOutPlan
{
    internal const float Side = 30, CloseW = 82;
    internal static (float X, float Y, float W, float H) Button(float w, float h) { float bh = Math.Min(26, h - 2); return (w - Side - CloseW, (float)Math.Round((h - bh) / 2), CloseW, bh); }
    internal static Bx Line(string title, string who, float w, float h)
    {
        var page = new Bx { W = w, H = h, Kids = new() }; var t = page.Add(new Bx { Key = "out", W = w, H = h, Fill = MatchGrid.Back }); var (x, y, bw, bh) = Button(w, h); float room = x - 20 - Side, mid = h / 2;
        string big = (title ?? "").ToUpperInvariant(); float z = 17; while (z > 12 && HomePlan.Slim(big, z) + 4 > room) z -= 0.5f; float tw = HomePlan.Slim(big, z) + 4;
        if (big != "") t.Add(new Bx { X = Side, Y = mid - 11.5f, W = tw, H = 23, Text = big, Size = z, Ink = MatchGrid.Title, Bold = true, Narrow = true, Mid = true });
        if (!string.IsNullOrEmpty(who) && who != title && Wide(who, 14) + 4 <= room - tw - 12) T(t, Side + (big != "" ? tw + 12 : 0), mid - 9.8f, Wide(who, 14) + 4, who, 14, MatchGrid.Ink);
        var b = t.Add(new Bx { X = x, Y = y, W = bw, H = bh, Fill = Olr.Bar, Edge = Olr.EdgeStrong, Round = 4, Do = "close", Lit = true, Hot = Olr.Rule });
        b.Add(new Bx { X = 13, Y = bh / 2 - 6, W = 10, H = 10, Draw = p => { p.Path(new[] { 1f, 1f, 9f, 9f }, MatchGrid.Ink, 1, 1.6f); p.Path(new[] { 9f, 1f, 1f, 9f }, MatchGrid.Ink, 1, 1.6f); } }); T(b, 31, bh / 2 - 10.8f, bw - 35, "Close", 14, MatchGrid.Ink); return page;
    }
}
