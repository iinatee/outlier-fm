using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// After 0.39.1: how the picture of a page comes, stays and goes while FM makes the page itself (PagePicture), and when one is taken. Free of Unity and FM
// types, so Outlier.Tests checks it.
//
// After 0.41.0 (PageChange; Nathan 27 Dec 2026: "Remnants of the prior screen flash when transitioning."): it covers the page that is left from its first frame on, and
// comes up out of the ground on that; up to 0.41 it came in over that page, so that both were seen, and over the bar along the top, which kept the old name and tabs. It
// stays until the page itself has been whole for a moment, and then fades away over it: what differs between the two passes over and doesn't jump.
//
// And there is a second kind, of the page that is left (Held): what was on the screen as FM began on a page there is no picture of yet, or one whose picture is up as
// another page is asked for. It sinks to a part of itself and stands still, whatever FM takes off and puts on beneath, and goes once the next page has
// been drawn whole under it: FM's work on what it has just filled is over then.
internal sealed class PagePictureRule
{
    internal enum Is { Off, Comes, Stays, Leaves }

    public const float Out = 0.08f;         // its way out over the page itself
    public const float Rest = 0.05f;        // the page has been whole for this long: what comes a moment after it is there too
    public const int Looks = 1;             // and has been drawn so many times, under the picture of a page that is left
    public const float Frame = 0.05f, Most = 0.25f;     // of the way out: a longer frame counts as this much; and all of it by the clock
    public const float Start = 1.5f;        // by then FM has opened a page, or nothing comes of the press
    public const float Idle = 0.6f;         // and by then it has begun on one: 12 to 37 ms after the press in his log
    public const float Else = 0.5f;         // a page of another name stands there for so long: FM opened something else
    public const float Longest = 2.2f;      // for that page to be whole

    public Is At { get; private set; }
    public bool Held { get; private set; }      // it is of the page that is left
    public float Alpha { get; private set; }    // how much of it all covers what is under it
    public float Ink { get; private set; }      // how much of the picture is seen against its ground
    public float Up { get; private set; }       // how long it has been up
    public bool Swaps { get; private set; }     // it went in one frame: what is under it comes up out of the ground now
    public string Why { get; private set; } = "";
    private float _from, _t, _whole, _out;
    private int _looks, _stand;
    private bool _looked;

    // No click reaches the page under it: that one is on its way out, or not all there yet
    public bool Shields => At is Is.Comes or Is.Stays;

    // A page that was seen before
    public void Begin() { Set(false); Ink = PageChange.Low; }

    // The page that is left. stand: for so many frames it is seen as it was, to be compared with (PageShot)
    public void Hold(int stand = 0)
    {
        float from = At == Is.Off ? 1f : Math.Max(Ink, PageChange.Low);
        Set(true); Ink = _from = from; _stand = stand;
    }
    private void Set(bool held) { At = Is.Comes; Held = held; Alpha = 1f; Up = _t = _whole = _out = 0f; _looks = _stand = 0; Why = ""; Swaps = _looked = false; }

    public void End() { At = Is.Off; Alpha = Ink = 0f; }

    // One frame. begun: FM has begun on a page since the press; opened: it has opened it; other: and it is another one than this waits for; whole: it is there, all of it
    // is seen
    public void Look(float dt, bool begun, bool opened, bool other, bool whole, float pace)
    {
        if (float.IsNaN(dt) || dt < 0f) dt = 0f;
        if (!_looked) { _looked = true; dt = 0f; }        // the frame of the press
        Up += dt;
        switch (At)
        {
            case Is.Comes:
            case Is.Stays:
                if (_stand > 0) _stand--; else _t += PageChange.Step(dt);
                Ink = Held ? PageChange.Going(_from, _t, pace) : PageChange.Coming(_t, pace);
                if (At == Is.Comes && _stand == 0 && (pace <= 0f || _t >= (Held ? PageChange.Dip : PageChange.Rise) * pace)) { At = Is.Stays; if (!Held) Ink = 1f; }
                if (other) { Go("another page came"); return; }
                if (opened && whole)
                {
                    _whole += dt; _looks++;
                    if (Held ? _looks > Looks && _stand == 0 : _whole >= Rest && At == Is.Stays) Go("");
                    return;
                }
                _whole = 0f; _looks = 0;
                if (!begun && Up >= Idle && Held || !opened && Up >= Start) Go("no page came"); else if (Up >= Longest) Go("the page was not whole in time");
                return;
            case Is.Leaves:
                _t += Math.Min(dt, Frame); _out += dt;
                float t = pace <= 0f ? 1f : _t / (Out * pace);
                if (t >= 1f || _out >= Most) End(); else Alpha = (1f - t) * (1f - t);
                return;
        }
    }

    // It goes. Over the page it is a picture of it fades; everything else is another page than it shows, and the two are never seen together
    public void Go(string why)
    {
        if (At is Is.Off or Is.Leaves) return;
        Why = why;
        if (Held || why != "") { End(); Swaps = true; return; }
        At = Is.Leaves; _t = _out = 0f;
    }

    // ---- when one is taken -----------------------------------------------------------------------------------------------------------------
    // In the press that leaves the page, as it is then. And before that, for where something lies over it at that moment (a tooltip, a menu): once it has stood still
    // for a moment after it was opened, and as the mouse comes to the list

    public const float Still = 0.4f, StillIn = 0.1f, Again = 1f;

    // still: how long nothing on the screen has moved; taken: how long ago this page's picture was taken, since it was opened, below 0: not yet; comes: the mouse
    // has just come to the list, and nothing was taken for that
    public static bool Due(float still, float taken, bool comes) => taken < 0f ? still >= Still || comes && still >= StillIn : comes && still >= StillIn && taken >= Again;

    // ---- whose page it is ------------------------------------------------------------------------------------------------------------------

    // The rows of the list (navigation.py) and FM's name for the page each opens. By these, not by which was pressed last: quickly through the list, the page of one
    // row comes after the next was pressed. Squad opens on First Team (Rail)
    public static readonly (string Row, string Page)[] Pages =
    {
        ("PortalButton", "PortalScreen"), ("OlrMessagesButton", "PortalMessagesTool"), ("OlrFixturesButton", "CalendarToolFixturesTab"), ("OlrCompetitionsButton", "CompetitionsOverviewTool"),
        ("OlrNewsButton", "NewsHomeSite"), ("SquadButton", "TeamSquadReport"), ("ClubTacticsButton", "TacticalPlannerTool"), ("TrainingButton", "TrainingScreen"), ("OlrDataHubButton", "Data Hub"),
        ("OlrYouthButton", "SquadYouthSetupReport"), ("RecruitmentButton", "RecruitmentScreen"), ("OlrPlayersButton", "PlayerSearchReport"), ("OlrScoutingButton", "RecruitmentPlayerRecommendationsCard"),
        ("OlrPlannerButton", "RecruitmentSquadPlannerReport"), ("OlrTransfersButton", "RecruitmentTransferActivityTool"), ("ClubButton", "ClubScreen"), ("OlrFinancesButton", "ClubFinancesCard"),
        ("OlrStaffButton", "ClubAllStaffTool"), ("OlrCareerButton", "MyCareerMyProfileCard"),
    };
    public static string RowOf(string page) { foreach (var (row, name) in Pages) if (name == page) return row; return ""; }

    // ---- what it is about ------------------------------------------------------------------------------------------------------------------

    // FM's number of the page, and what it was asked to show, by the names the page needs (data/pages.txt): the same words for the same page, other ones for the same
    // page of another player, club or league. given: null for a value that only lives while the game runs (a match, an offer), "" for one that is empty.
    // Null: it can't be told what it will show, so no picture of it is. asked: this is what FM was asked with, not what its history has: then everything it was given
    // counts, for a page that needs nothing may be given a club all the same
    public static string Id(uint uid, IEnumerable<(string Name, bool Must)> needs, IReadOnlyDictionary<string, string> given, bool asked = true)
    {
        if (uid == 0 || needs == null) return null;
        var o = new List<string>(); bool open = false, about = false; var known = new HashSet<string>();
        foreach (var (name, must) in needs)
        {
            string low = name.ToLowerInvariant(); bool has = given.TryGetValue(low, out string s); known.Add(low);
            if (low.Contains("tab")) { if (has && !string.IsNullOrEmpty(s)) o.Add($"{low}={s}"); continue; }      // it asks for one of the page's tabs
            if (has && s == null) return null;
            if (!has || s == "") { if (must) return null; open |= has; continue; }
            o.Add($"{low}={s}"); about |= must;
        }
        if (open && !about) return null;                // what it is about is there, but not known yet
        bool needy = known.Any(n => !n.Contains("tab"));
        if (!asked && !needy) return null;
        if (asked) foreach (var (name, s) in given)
        {
            if (known.Contains(name) || s == "") continue;
            if (s != null) o.Add($"+{name}={s}"); else if (!needy) return null;
        }
        o.Sort(StringComparer.Ordinal);
        return o.Count == 0 ? uid.ToString() : uid + " " + string.Join(" ", o);
    }

    // The page has another club, player or league under this name than that. (Other values may change while a page is open.)
    public static bool Denies(string id, string name, string said)
    {
        if (id == null || string.IsNullOrEmpty(said) || !said.Contains(':')) return false;
        string head = name.ToLowerInvariant() + "=";
        foreach (string part in id.Split(' ')) if (part.StartsWith(head, StringComparison.Ordinal)) return part[head.Length..].Contains(':') && part[head.Length..] != said;
        return false;
    }

    // It was asked for with one of its tabs, and is on another now: a picture of that would show what isn't asked for
    public static bool Strays(string id, string name, int tab)
    {
        if (id == null || name == null || tab < 0) return false;
        string head = name.ToLowerInvariant() + "=";
        foreach (string part in id.Split(' ')) if (part.StartsWith(head, StringComparison.Ordinal)) return part[head.Length..].TrimStart('i', 'u', 'f', 's') != tab.ToString();
        return false;
    }

    // Main pages that can stand for somebody else's without being asked for it by name: only the list on the left says that they are yours
    public static bool Anyones(string page, string id) => page is "ClubScreen" or "NationScreen" or "InternationalSquadScreen" && id != null && !id.Contains(' ');

    // ---- how many are kept ------------------------------------------------------------------------------------------------------------------

    // By the graphics card's memory (in MB): three hundredths of it, 60 to 450 MB. 25 at 3440 x 1440 with 16 GB, 8 at 1920 x 1080 with 2 GB
    public static int Room(int memory, int w, int h)
    {
        double one = Math.Max(1, w) * (double)Math.Max(1, h) * 4 / (1024 * 1024);
        return (int)Math.Clamp(Math.Clamp(memory * 0.03, 60, 450) / one, 4, 30);
    }
    // So much that they needn't make room for a match
    public const int Ample = 12000;

    // ---- is it what FM has on the screen? ----------------------------------------------------------------------------------------------------

    // Small squares spread over the page, read from FM's screen and from the picture: how far apart they are on the whole, how many dots clearly differ, how light the
    // lightest is and how little the thinnest covers what is under it (all of 255, the second of 1)
    public const int Cols = 6, Rows = 4, Side = 8;
    public static (float Apart, float Off, int Light, int Thin) Compare(byte[] fm, byte[] pic)
    {
        int n = Math.Min(fm?.Length ?? 0, pic?.Length ?? 0) / 4; if (n == 0) return (255f, 1f, 0, 0);
        long sum = 0; int off = 0, light = 0, thin = 255;
        for (int i = 0; i < n; i++)
        {
            int most = 0;
            for (int c = 0; c < 3; c++) { int a = fm[i * 4 + c], d = Math.Abs(a - pic[i * 4 + c]); sum += d; most = Math.Max(most, d); light = Math.Max(light, a); }
            if (most > 12) off++;
            thin = Math.Min(thin, pic[i * 4 + 3]);
        }
        return (sum / (n * 3f), off / (float)n, light, thin);
    }
    public static bool Same((float Apart, float Off, int Light, int Thin) x) => x.Apart <= 3f && x.Off <= 0.06f;
    // Where the squares are along one side of the page
    public static int Spot(int i, int of, int length) => (int)((i + 0.5) / of * Math.Max(0, length - Side));

    // ---- as it was left ---------------------------------------------------------------------------------------------------------------------

    // FM's names for which tab of a page is open. (Others that have "tab" in them ask a page for something as it opens.)
    public static bool TabName(string name) => name?.ToLowerInvariant() is "selectedtabindex" or "selectedformationsubtabindex";

    // The lists of the page now, by the elements they stand in, and those that were scrolled when it was left, each with its number among those of the same place:
    // which is which, -1 where it isn't there
    public static int[] Match(IReadOnlyList<string> now, IReadOnlyList<(string Place, int Number)> then)
    {
        var o = new int[then.Count];
        for (int k = 0; k < o.Length; k++) { o[k] = -1; int n = 0; for (int i = 0; i < now.Count; i++) if (now[i] == then[k].Place && n++ == then[k].Number) { o[k] = i; break; } }
        return o;
    }

    // ---- where it stands -------------------------------------------------------------------------------------------------------------------

    // The dots of the screen that a place of the pages covers, whole ones; k: dots to a unit
    public static (int X, int Y, int W, int H) Dots(float x, float y, float w, float h, float k, int screenW, int screenH)
    {
        if (!(k > 0f) || !(w > 1f) || !(h > 1f)) return default;
        int l = Math.Clamp((int)Math.Round(x * k), 0, screenW), t = Math.Clamp((int)Math.Round(y * k), 0, screenH);
        int r = Math.Clamp((int)Math.Round((x + w) * k), l, screenW), b = Math.Clamp((int)Math.Round((y + h) * k), t, screenH);
        return r - l < 8 || b - t < 8 ? default : (l, t, r - l, b - t);
    }

    // The part of the whole screen's picture that those dots are, for Graphics.Blit: a picture's rows count from its foot
    public static (float ScaleX, float ScaleY, float X, float Y) Part((int X, int Y, int W, int H) d, int screenW, int screenH)
        => ((float)d.W / screenW, (float)d.H / screenH, (float)d.X / screenW, (float)(screenH - d.Y - d.H) / screenH);
}
