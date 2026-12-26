using System;

namespace Outlier;

// After 0.39.1: how the picture of a page comes, stays and goes while FM makes the page itself (PagePicture), and when one is taken. Free of Unity and FM
// types, so Outlier.Tests checks it.
//
// It comes in as the mouse goes down, over what is there, and is whole before FM's long frames begin (they come some 90 ms after the press in his log): by the
// clock, for a picture half there must not stand through one of them. It stays until the page itself has been whole for a moment, and then fades away over it, by
// frames, as HomeTurnRule has it: what differs between the two passes over and doesn't jump.
internal sealed class PagePictureRule
{
    internal enum Is { Off, Comes, Stays, Leaves }

    public const float In = 0.1f, Out = 0.12f;
    public const float Rest = 0.05f;        // the page has been whole for this long: what comes a moment after it is there too
    public const float Frame = 0.05f, Most = 0.3f;      // of the way out: a longer frame counts as this much; and all of it by the clock
    public const float Start = 1.5f;        // by then FM has opened a page, or nothing comes of the press
    public const float Else = 0.5f;         // a page of another name stands there for so long: FM opened something else
    public const float Longest = 2.2f;       // for that page to be whole

    public Is At { get; private set; }
    public float Alpha { get; private set; }
    public float Up { get; private set; }       // how long it has been up
    public string Why { get; private set; } = "";
    private float _from, _t, _whole, _out;
    private bool _looked;

    // No click reaches the page under it: that one is on its way out, or not all there yet
    public bool Shields => At is Is.Comes or Is.Stays;

    public void Begin() { At = Is.Comes; Alpha = Up = _t = _whole = _out = 0f; Why = ""; _looked = false; }
    public void End() { At = Is.Off; Alpha = 0f; }

    // One frame. opened: FM has opened a page since the press; other: and it is another one than this is a picture of; whole: it is there, all of it is seen
    public void Look(float dt, bool opened, bool other, bool whole, float pace)
    {
        if (float.IsNaN(dt) || dt < 0f) dt = 0f;
        if (!_looked) { _looked = true; dt = 0f; }        // the frame of the press
        Up += dt;
        switch (At)
        {
            case Is.Comes:
            case Is.Stays:
                _t += dt;
                if (At == Is.Comes) { Alpha = pace <= 0f ? 1f : PageReveal.Ease(_t / (In * pace)); if (Alpha >= 0.995f) { Alpha = 1f; At = Is.Stays; } }
                if (other) { Go("another page came"); return; }
                if (opened && whole) { _whole += dt; if (_whole >= Rest) Go(""); return; }
                _whole = 0f;
                if (!opened && Up >= Start) Go("no page came"); else if (Up >= Longest) Go("the page was not whole in time");
                return;
            case Is.Leaves:
                _t += Math.Min(dt, Frame); _out += dt;
                float t = pace <= 0f ? 1f : _t / (Out * pace);
                if (t >= 1f || _out >= Most) End(); else Alpha = _from * (1f - t) * (1f - t);
                return;
        }
    }

    // It goes, whatever is under it
    public void Go(string why) { if (At is Is.Off or Is.Leaves) return; At = Is.Leaves; Why = why; _from = Alpha; _t = _out = 0f; }

    // ---- when one is taken -----------------------------------------------------------------------------------------------------------------
    // Once a page has stood still for a moment, as it is after it was opened: that is how it will be there the next time. And again as the mouse comes to the list,
    // as it was left: what was changed on it is in the picture then. Not where its lists were scrolled: FM begins those at the top again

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
