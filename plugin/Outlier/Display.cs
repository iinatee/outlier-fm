using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// After 0.32 (owner 25 Dec 2026 15:58 on the drawings screens/colour-themes/v2: "The lot looks good"): the settings of Preferences > Outlier
// beside its colours: how attributes are shown, the height of table rows, the page behind the panels, movement, and looks kept together.
// The pitch and the highlight colour are the theme's (Theme.cs). What is chosen here, and how it is written down; no Unity or FM types.
internal static class Display
{
    internal sealed class Setting
    {
        public readonly string Key; public readonly (string Key, string Name)[] Of; public readonly string First;
        public string Now { get; private set; }
        public Setting(string key, string first, params (string, string)[] of) { Key = key; Of = of; First = Now = first; }
        public bool Choose(string v)
        {
            v = v?.Trim().ToLowerInvariant();
            bool ok = Of.Any(o => o.Key == v); string to = ok ? v : First;
            if (to != Now) { Now = to; Version++; }
            return ok;
        }
        public bool Is(string v) => Now == v;
    }

    internal static int Version { get; private set; } = 1;
    internal static readonly Setting
        Numbers = new("Attributes", "number", ("number", "Number"), ("box", "Box")),
        Rows = new("TableRows", "normal", ("compact", "Compact"), ("normal", "Normal"), ("tall", "Tall")),
        Behind = new("PageBackground", "grid", ("plain", "Plain"), ("grid", "Grid"), ("fade", "Club fade")),
        Motion = new("Movement", "on", ("on", "On"), ("less", "Less"), ("off", "Off")),
        MenuRate = Of60("MenuFrameRate", "180"), MatchRate = new("MatchFrameRate", "60", ("60", "60"), ("90", "90"), ("120", "120"), ("144", "144"), ("180", "180")),
        Graphics = new("MatchGraphics", "full", ("full", "Full"), ("lighter", "Lighter")),       // MatchGraphicsRule
        // the main pages at the left (owner 28 Dec 2026 15:22: "an outlier preference as to whether it stays expanded, or is collapsed. This would be for both 16:9 and 21:9")
        Side = new("SideList", "auto", ("auto", "By the screen"), ("expanded", "Expanded"), ("collapsed", "Collapsed")),
        // what the dugout says over the play (owner 29 Dec 2026 01:10: "Implement a setting to turn off dugout popups"); MatchNow.Quieted
        Dugout = new("DugoutPopUps", "on", ("on", "On"), ("off", "Off")),
        // the frame of a player's picture on the Tactics pitch (owner 1 Jan 2027: "an option to change it to a rectangle to fit this commonly used style"); PitchFrame
        Frame = new("PitchPictures", "circle", ("circle", "Circle"), ("rectangle", "Rectangle"));
    // Whether that list is whole. Until it is chosen: at 21:9 it is, at 16:9 (narrow) it is a strip of icons
    internal static bool SideWhole(bool narrow) => Side.Is("expanded") || Side.Is("auto") && !narrow;
    internal static readonly Setting[] All = { Numbers, Rows, Behind, Motion, MenuRate, MatchRate, Graphics, Side, Dugout, Frame };

    // ---- frames a second (owner 25 Dec 2026 18:47: "60, 120, 144, 180 (same for mid match)") ---------------------------------------
    // A match has 90 too (after 0.35: "Mid-highlight seems capped at ~110fps. Big strain on the graphics card"): every second picture of a 180 Hz
    // monitor, and the card managed about 110 on 0.35, so evenly spaced and with less to draw.
    // More than the monitor shows is the monitor's own rate (FrameRule), so the highest is a good first choice for menus on any of them.
    private static Setting Of60(string key, string first) => new(key, first, ("60", "60"), ("120", "120"), ("144", "144"), ("180", "180"));
    internal static int Rate(bool match) => int.Parse((match ? MatchRate : MenuRate).Now);

    // ---- table rows ----------------------------------------------------------------------------------------------------------------
    // FM's own height of a row (it has one for a mouse and one for a controller), made lower or higher. Rows FM made for a picture (faces in
    // two lines) and lists of a few big cards are no table rows; so low that the words touch, none becomes.
    internal const float LeastRow = 24, SmallRow = 20, MostRow = 60;
    internal static float RowOf(float fm) => fm is < SmallRow or > MostRow || float.IsNaN(fm) ? fm
        : Rows.Now switch { "compact" => Math.Min(fm, Math.Max(LeastRow, (float)Math.Round(fm * 0.84f))), "tall" => (float)Math.Round(fm * 1.25f), _ => fm };

    // Where FM has no number for a table's rows, and each is as high as what is in it (Squad): a class of ours for the nearest step (rework.uss),
    // as the most a row may have or the least. fm: how high the row is without it. Null: left as it is
    internal static readonly int[] LowSteps = { 24, 27, 30, 36, 44 }, HighSteps = { 30, 35, 45, 60 };
    internal const string LowRow = "olr-low-", HighRow = "olr-high-";
    internal static string RowClass(float fm)
    {
        float to = RowOf(fm); if (to == fm || float.IsNaN(to)) return null;
        bool low = to < fm; int at = (low ? LowSteps : HighSteps).OrderBy(n => Math.Abs(n - to)).First();
        return low ? at < fm ? LowRow + at : null : at > fm ? HighRow + at : null;
    }

    // The height most of them have (the lowest of those as many have), 0 without any
    internal static float Usual(IEnumerable<float> heights) => heights.GroupBy(h => h).OrderByDescending(g => g.Count()).ThenBy(g => g.Key).Select(g => g.Key).FirstOrDefault();

    // how long a fade takes, of its usual time
    internal static float Pace => Motion.Is("less") ? 0.5f : 1;

    // ---- saved looks ---------------------------------------------------------------------------------------------------------------
    // One line each: "theme=pine; bar=club; ...". What a line leaves out stays as it is. A look is colours only. The attributes' limits are not in it: they are the
    // player's own judgement, whatever the look.
    internal const int Slots = 3;
    internal static readonly string[] Looks = { "", "", "" };
    internal static readonly string[] Fields = { "theme", "accent", "bar", "tint", "from", "pitch", "behind", "attributes", "percentiles", "training" };

    internal static string Line(Func<string, string> of) => string.Join("; ", Fields.Select(f => f + "=" + Clean(of(f))));
    private static string Clean(string s) => (s ?? "").Replace(";", "").Replace("\n", "").Trim();
    internal static Dictionary<string, string> Read(string line)
    {
        var d = new Dictionary<string, string>();
        foreach (string p in (line ?? "").Split(';')) { int e = p.IndexOf('='); if (e > 0 && Array.IndexOf(Fields, p[..e].Trim()) >= 0) d[p[..e].Trim()] = p[(e + 1)..].Trim(); }
        return d;
    }
    // One saved before training's ratings had colours of their own (0.53.0): they have its set, as everything did
    internal static Dictionary<string, string> Look(string line)
    {
        var d = Read(line); if (!d.ContainsKey("training") && d.TryGetValue("percentiles", out var p)) d["training"] = p.Split(',')[0].Trim(); return d;
    }
    // Named by what is in it, so nothing has to be typed: "Pine" and "Full gradient"
    internal static (string Theme, string Ratings) Named(string line)
    {
        var d = Read(line); d.TryGetValue("theme", out var t); d.TryGetValue("attributes", out var a);
        a ??= ""; string look = a.Split(',')[0].Trim();
        return ((Theme.All.FirstOrDefault(s => s.Key == t) ?? Theme.Own).Name, a.Contains('=') ? "My own" : (Scale.Presets.FirstOrDefault(p => p.Key == look) ?? Scale.Presets[0]).Name);
    }

    // the attributes' colours in it, whatever is in use now
    internal static uint[] Rgb(string line)
    {
        Read(line).TryGetValue("attributes", out var a); var p = (a ?? "").Split(',');
        var c = (uint[])(Scale.Presets.FirstOrDefault(x => x.Key == p[0].Trim()) ?? Scale.Attributes.Default).Rgb.Clone();
        foreach (string one in p.Skip(1)) { var kv = one.Split('='); if (kv.Length == 2 && int.TryParse(kv[0].Trim(), out int v) && int.TryParse(kv[1].Trim(), out int k) && k >= 1 && k <= Scale.Swatches.Length) c[Scale.Attributes.KeyStep(v)] = Scale.Swatches[k - 1]; }
        return c;
    }

    // ---- Outlier's screens, one by one ---------------------------------------------------------------------------------------------
    // The switches of [Views] that stand for a screen, by the name the skin has for it. The others (hooks, small parts) stay in outlier.cfg.
    internal static readonly (string Group, (string Key, string Name)[] Of)[] Screens =
    {
        ("Season", new[] { ("HomePage", "Home"), ("ContinuePanel", "Continue pop-up"), ("CompetitionOverview", "Competition overview"), ("LeagueTables", "League tables"), ("CompetitionStats", "Competition Analytics"), ("CompetitionsPage", "Competitions") }),
        ("Team", new[] { ("KeyFindings", "Key Findings"), ("LastMatch", "Last Match"), ("FormationAnalysis", "Formation Analysis"), ("TacticSetup", "Create New Tactic"), ("Training", "Training"), ("TeamFigures", "Team Instructions figures"), ("YouthSetup", "Youth Setup") }),
        ("Recruitment", new[] { ("Recruitment", "Targets, Scouting, Transfers"), ("DatabaseViews", "Player Database columns"), ("TransferHistory", "Transfer History"), ("ContractsTimeline", "Contract timeline"), ("SquadPlanner", "Squad Planner notes"), ("Comparison", "Player comparison") }),
        ("Club and career", new[] { ("ClubOverview", "Club overview"), ("ClubHistory", "Club history"), ("Finances", "Finances"), ("Feedback", "Performance Feedback"), ("ManagerProfile", "Manager profile"), ("PressConference", "Press conferences"), ("Staff", "Staff comparison") }),
        ("Match and meetings", new[] { ("MatchDayPages", "Before the match"), ("MatchPage", "Match page"), ("TacticsPage", "Tactics in a match"), ("PenaltiesPage", "Penalties"), ("OppositionPage", "Opposition Instructions"), ("MatchBreaks", "Half-time and full-time"), ("PlayerTalks", "Player talks"), ("TeamMeetings", "Team meetings"), ("AgentWindow", "Agent window") }),
    };
    internal static int ScreenCount => Screens.Sum(g => g.Of.Length);
}
