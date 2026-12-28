namespace Outlier;

// The talks pages' rules without the game (Negotiation.cs): what room Outlier's parts take. (When a page is a new one, and when it
// stands still: PageTurn. When enough of FM's answers are in to show it: Answers.)
internal static class TalksRule
{
    // the squad table: its title, its labels, a row a player; the skin keeps room for some rows, fewer make it lower
    public const float Head = 36f, Labels = 24f, Row = 33f, Line = 1f;
    public static int Rows(float height) => float.IsNaN(height) ? 1 : System.Math.Max(1, (int)System.Math.Floor((height - Line - Head - Labels) / Row + 0.05f));
    public static float Place(int rows, float row = Row) => Line + Head + Labels + rows * row;

    // a row with a second line under the name, in a staff member's table where it is narrow (16:9), and the headings that are shorter
    // words there: with them the longest names are whole
    public const float Tall = 40f;
    public static string Short(string heading) => heading switch { "Goalkeeping" => "Keepers", "Youngsters" => "Youth", _ => heading };

    // A text too wide for its room: the size it fits at, in quarters, never under the least. full, at: the size it has with room
    // enough, and now; need: how wide it is now
    public const float Least = 11f;
    public static float Smaller(float full, float at, float need, float room) =>
        !(at > 0f) || !(need > 0f) || !(room > 1f) ? full
        : System.Math.Min(full, System.Math.Max(System.Math.Min(Least, full), (float)System.Math.Floor(at * (room - 1f) / need * 4f) / 4f));

    // On the page of terms the table takes the rows FM's terms leave it, and gives some of the skin's back when they need the room.
    // room: between the last term and the place at its present height, so the answer is the same once the place has it.
    public const int Fewest = 3, Most = 7;
    public static int Fitting(float height, float room, int skins) =>
        float.IsNaN(height) || float.IsNaN(room) ? skins : System.Math.Clamp(Rows(height + room), Fewest, Most);

    // the skin's height less what isn't needed for the rows, nor for the facts beside them; NaN: the skin's own
    public static float Height(float room, int rows, int facts = 0)
    {
        if (float.IsNaN(room) || rows >= Rows(room)) return float.NaN;
        float h = System.Math.Max(room - (Rows(room) - System.Math.Max(1, rows)) * Row, Line + Head + facts * Row);
        return h >= room ? float.NaN : h;
    }

    // from this width on there is room for the verdict beside the table: a divider's gap, then the panel
    public const float Wide = 1000f, Apart = 41f;
    public static float Panel(float width) => (float)System.Math.Round(width * (width < Broad ? 0.36f : 0.34f));
    // beside the main page list (Rail.cs) the pages are narrower: the transfer page's table leaves out the minutes, so that the names
    // keep their room
    public const float Broad = 1300f, Minutes = 1200f;
    // the height of a fact: they fill the place, but don't drift apart
    public static float Fact(float height, int facts) => facts <= 0 ? Row : System.Math.Clamp((height - Line - Head) / facts, 26f, 40f);

    // What stands beside the heading of the verdict: the word, with five steps before it, and after it "Over Budget". The heading is
    // always whole ("Deal Assess..." in the test run of 0.48.1), so the rest makes room: smaller steps, smaller letters, then no
    // steps, which say what the word says, then smaller letters still. Step 0: no steps.
    public readonly record struct Beside(float Size, float Step, float Gap, float After);
    public const float HeadSize = 16f, HeadGap = 12f, WordGap = 4f;
    private const float HeadSpare = 6f;
    public static Beside Heading(string title, string word, string also, bool steps, float width)
    {
        bool both = word != "" && also != "";
        string said = both ? word + "," : word;
        float room = width - Sheet.Wide(title, HeadSize, true) - HeadGap - HeadSpare;
        bool Fits(Beside b) => (b.Step > 0 ? 5 * b.Step + 4 * b.Gap + b.After : 0) + Sheet.Wide(said, b.Size, steps) + (both ? WordGap + Sheet.Wide(also, b.Size, true) : 0) <= room;
        Beside last = new(13f, 0, 0, 0);
        foreach (var b in steps ? new Beside[] { new(16f, width < 460 ? 12f : 16f, 3f, 10f), new(16f, 12f, 3f, 10f), new(14f, 8f, 2f, 8f), new(14f, 0, 0, 0) } : new Beside[] { new(14f, 0, 0, 0) })
            if (Fits(b)) return b;
        return last;
    }

    // the key figures over the place: a heading and a line of six, or two where there is room for them. A transfer keeps room for
    // two more terms, so that the figures don't come and go as its clauses are added.
    public const int KeysEach = 6;
    private const float KeysHead = 35f, KeysLine = 73f;
    public static float Keys(int lines) => KeysHead + lines * KeysLine;
    public static int KeyLines(float room, bool transfer, int figures)
    {
        if (float.IsNaN(room) || figures < 3 || room < Keys(1) + 8) return 0;
        return figures > KeysEach + 3 && room >= Keys(2) + 8 + (transfer ? KeysLine : 0) ? 2 : 1;
    }

    // how many stand in a line, so that both lines are full whatever FM answers (owner 23 Dec 2026 16:05: a last line with a gap)
    public static int Each(int figures, int lines) => System.Math.Min(lines < 2 ? figures : figures / 2, KeysEach);
    // what fills the two lines after the measures that count in a position, of which some have nine to eleven (ScoreRule's names)
    public static string[] Also(string pos) => pos switch
    {
        "GK" => new[] { "xSv%", "Int", "Clr" },
        "CB" or "FB" or "DM" => new[] { "Tck%", "Clr", "Blk", "KTck" },
        "CM" => new[] { "CC", "Tck%", "Blk" },
        _ => new[] { "G", "SoT", "Ast", "CC" },
    };

    // the club of a player who isn't ours, in the column of the playing times: whole where there is room, else by the first of its
    // words, never cut in one ("At Wolverhampton"); the page's heads have the whole name. The room: with "Breakthrough Prospect" in it
    private const float ClubRoom = 163f;
    public static string At(string club)
    {
        if (string.IsNullOrWhiteSpace(club)) return "";
        var w = new System.Collections.Generic.List<string>(club.Split(' ', System.StringSplitOptions.RemoveEmptyEntries));
        while (w.Count > 1 && Sheet.Wide("At " + string.Join(' ', w), 14) > ClubRoom)
        {
            w.RemoveAt(w.Count - 1);
            while (w.Count > 1 && (w[^1].Length < 2 || char.IsLower(w[^1][0]))) w.RemoveAt(w.Count - 1);   // "de", "&"
        }
        return "At " + string.Join(' ', w);
    }

    // what stands beside the heading: FM's own figures per 90 minutes (all but the success rates), and who they are measured against
    public static string Measured(string against) => "Per 90" + (against == "" ? "" : (against.StartsWith("Under") ? ". " : ", ") + against);
    // the same in the player's report, whose heading leaves 243 units for it: about 36 letters of 13
    private static readonly (string Long, string Short)[] Groups =
        { ("goalkeepers", "GKs"), ("centre-backs", "CBs"), ("full-backs", "FBs"), ("holding mids", "DMs"), ("central mids", "CMs"), ("attacking mids", "AMs") };
    public static string MeasuredShort(string against)
    {
        if (against == "") return "Per 90";
        if (against.StartsWith("Under")) return "Per 90, too few minutes to compare";
        string s = "Per 90 vs " + (against.StartsWith("against ") ? against.Substring(8) : against);
        if (s.Length > 35) foreach (var (l, k) in Groups) s = s.Replace(l, k);
        return s;
    }

    // the part of the minutes they have played, against the most of anyone here; NaN before the season has got going
    public static double Share(float minutes, float most) =>
        most < 180 || float.IsNaN(minutes) || float.IsInfinity(minutes) ? double.NaN : System.Math.Min(minutes / most, 1);
    public static string Played(double share) => double.IsNaN(share) ? "" : $"{share * 100:0}% played";

    // Is a page held back for a place of ours that isn't there? FM has some of its cards only for some players (a transfer budget's for
    // one it buys, 0.10.17 to 0.10.20 a contract of your own player stood still 2.5 s for it), and makes its cards over a few frames:
    // the rest are waited for a little. One that comes later is filled when it comes.
    public const float PlaceWait = 0.4f;
    public static bool Waits(bool forBuying, bool known, bool ours, float since) => since < PlaceWait && !(forBuying && known && ours);

    // A card FM has taken off the page, still at no opacity: may it be passed over? After more than six frames, or by the clock from the
    // third on.
    public static bool Passed(int frames, float since) => frames > 6 || frames >= 3 && since >= 0.12f;

    // Is a part of the page waited for? faint: something keeps it at no opacity. off: FM doesn't show it. ours: it is Outlier that keeps
    // it there, for as long as the page isn't complete. Until 0.14 that was waited for as well: a transfer's page has the card's
    // content, which Outlier holds back, among its own parts, so it waited for itself until the longest a page may be held, 505 to
    // 522 ms in every opening of 0.12 to 0.14 with everything there after 61 at most. A contract's page is within that content.
    public static bool WaitedFor(bool faint, bool off, bool ours, int frames, float since) => faint && !ours && !(off && Passed(frames, since));
}
