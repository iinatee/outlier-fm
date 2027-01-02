using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// Another save, or another manager in this one: everything Outlier holds of the last goes, on every screen, and is read again (SaveLoadRule says
// when). A part that keeps anything of a save has a NewSave and stands in the list here (SaveLoadTests looks for one that doesn't).
internal static class SaveLoad
{
    private static readonly SaveLoadRule Rule = new();
    private static string _due;                    // to clear once the game stands still
    private static int _lines, _faults;

    private static float Now => Time.realtimeSinceStartup;
    internal static bool Loading => Rule.Loading(Now);

    private static readonly (string Name, Action<float> Go)[] Parts =
    {
        ("League", League.NewSave), ("Squad", Squad.NewSave),
        ("PrefReturn", _ => PrefReturn.NewSave()), ("HomeTurn", _ => HomeTurn.NewSave()), ("HomeMail", _ => HomeMail.NewSave()), ("PageStay", _ => PageStay.NewSave()), ("PageKeep", _ => PageKeep.NewSave()), ("PagePicture", _ => PagePicture.NewSave()), ("PagePlaces", _ => PagePlaces.NewSave()),
        ("OpenWait", _ => OpenWait.End()), ("Beneath", _ => Beneath.NewSave()), ("HubKeep", _ => HubKeep.DayGoes()),
        ("Answers", _ => Answers.NewSave()), ("HiddenView", _ => HiddenView.NewSave()), ("DayWatch", _ => DayWatch.NewSave()), ("SeasonKeep", _ => SeasonKeep.NewSave()),
        ("Loans", _ => Loans.NewSave()), ("Staff", _ => Staff.NewSave()), ("Youth", _ => Youth.NewSave()), ("Contracts", _ => Contracts.NewSave()),
        ("TransferHistory", _ => TransferHistory.NewSave()),
        ("ClubOurs", _ => ClubOurs.NewSave()), ("TeamHeat", _ => TeamHeat.NewSave()), ("LastMatchOpen", _ => LastMatchOpen.NewSave()), ("LastMatchMen", _ => LastMatchMen.NewSave()), ("ClubPage", _ => ClubPage.NewSave()),
        ("ClubHistory", _ => ClubHistory.NewSave()), ("SaveCheck", _ => SaveCheck.NewSave()), ("RecruitPages", _ => RecruitPages.NewSave()), ("TrainingPages", _ => TrainingPages.NewSave()), ("PlannerPages", _ => PlannerPages.NewSave()), ("FeedbackPage", _ => FeedbackPage.NewSave()),
        ("ManagerPage", _ => ManagerPage.NewSave()), ("RecruitData", _ => RecruitData.NewSave()), ("FinanceWages", _ => FinanceWages.NewSave()), ("Negotiation", _ => Negotiation.NewSave()),
        ("Menus", _ => Menus.NewSave()), ("CompPage", _ => CompPage.NewSave()), ("TacticCheck", _ => TacticCheck.NewSave()), ("TacticStars", _ => TacticStars.NewSave()),
        ("OppReport", _ => OppReport.NewSave()), ("CompSite", _ => CompSite.NewSave()), ("CompTable", _ => CompTable.NewSave()), ("CompStats", _ => CompStats.NewSave()), ("OverTime", _ => OverTime.NewSave()),
        ("ContinueCard", _ => ContinueCard.NewSave()), ("HomeSite", _ => HomeSite.NewSave()), ("FixtureOpen", _ => FixtureOpen.NewSave()), ("StartKeep", _ => StartKeep.NewSave()),
        ("MatchDay", _ => MatchDay.NewSave()), ("PressPage", _ => PressPage.NewSave()), ("MatchNow", _ => MatchNow.NewSave()), ("MatchShape", _ => MatchShape.NewSave()),
        ("MatchTool", _ => MatchTool.NewSave()), ("MatchGoals", _ => MatchGoals.NewSave()), ("OppShape", _ => OppShape.NewSave()), ("Marks", _ => Marks.NewSave()), ("Glide", _ => Glide.NewSave()), ("NewsSite", _ => NewsSite.NewSave()),
        ("RailRead", _ => RailRead.NewSave()), ("PitchNames", _ => PitchNames.NewSave()), ("PitchFaces", _ => PitchFaces.NewSave()), ("PitchFrame", _ => PitchFrame.NewSave()), ("InstructionData", _ => InstructionData.NewSave()), ("TeamFigures", _ => TeamFigures.NewSave()), ("IntensityMarks", _ => IntensityMarks.NewSave()),
        ("TacticSetup", _ => TacticSetup.NewSave()), ("StaffDuties", _ => StaffDuties.NewSave()), ("StaffOffers", _ => StaffOffers.NewSave()), ("CrewPages", _ => CrewPages.NewSave()), ("EditorPage", _ => EditorPage.NewSave()), ("NxgnPage", _ => NxgnPage.NewSave()), ("MessageFrame", _ => MessageFrame.NewSave()), ("MessageKeep", _ => MessageKeep.NewSave()), ("ArchivePage", _ => ArchivePage.NewSave()), ("CardCancel", _ => CardCancel.NewSave()), ("RoleMap", _ => RoleMap.NewSave()),
        ("PickPlayer", _ => PickPlayer.NewSave()), ("EditSearch", _ => EditSearch.NewSave()), ("SearchGroups", _ => SearchGroups.NewSave()), ("SetPieceNames", _ => SetPieceNames.NewSave()), ("PitchPlaces", _ => PitchPlaces.NewSave()),
        ("PitchStill", _ => PitchStill.NewSave()), ("PickStays", _ => PickStays.NewSave()), ("PlayerIcon", _ => PlayerIcon.NewSave()), ("TextFixes", _ => TextFixes.NewSave()), ("FixtureStats", _ => FixtureStats.NewSave()),
        ("FmButton", _ => FmButton.NewSave()), ("Faces", Faces.NewSave),
    };

    // From FM's own loading screen (MatchLoadFade)
    internal static void ScreenOpens() { PageKeep.Over("a loading screen"); if (MatchMode.Hooked) Rule.Opened(Now, MatchMode.Live, MatchMode.EndedAt); }

    internal static void ScreenCloses()
    {
        if (!MatchMode.Hooked && !Rule.Asked) return;        // without FM's match watched, a match's loading screen would pass for a save's
        var (outside, why, from) = Rule.Closed(Now, MatchMode.Live);
        if (outside)
        {
            Guard("Key Findings", () => KeyFindings.DropLeague("FM closed a loading screen"));
            Guard("Youth", () => Youth.Stale("FM closed a loading screen"));
            Guard("Calm", () => Calm.Screen("the loading screen's close"));      // 0.10.14: the page under it is filled now
        }
        if (why != null) Clear(why, from);
        else if (_lines++ < 60) Out.Line("saveload: a loading screen of the match's: nothing cleared");
    }

    // Every screen FM opens (Fade.PanelPostfix)
    internal static void Opened(VisualElement screen)
    {
        if (screen?.name != "LoadGameLoadingScreen") return;
        PageKeep.Over("a save was picked");
        Rule.Picked(Now);
        if (_lines++ < 60) Out.Line($"saveload: a save was picked{(MatchMode.Live ? " in a match" : MatchMode.EndedAt > 0f ? $", {Now - MatchMode.EndedAt:0} s after a match" : "")}");
    }

    internal static void MatchBegins() => Rule.Match();

    // From MarkPages, as a page opens: the record FM names
    internal static void Who(string what, string record) { if (Rule.Who(what, record) is { } why) _due = why; }

    internal static void Tick(float now)
    {
        if (MatchMode.Live) return;
        if (Rule.Waited(now) is { } late) _due = late;
        if (_due == null || Rule.Loading(now) || ContinueCard.On || ProcTime.Up) return;
        string why = _due; _due = null;
        Guard("Key Findings", () => KeyFindings.DropLeague(why));
        Clear(why, now);
    }

    // Each part by itself: one that fails doesn't keep the rest from it
    private static void Clear(string why, float from)
    {
        _due = null;
        double at = Time.realtimeSinceStartupAsDouble; int failed = 0;
        foreach (var (name, go) in Parts) if (!Guard(name, () => go(from))) failed++;
        if (_lines++ < 60) Out.Line($"saveload: {why}: {Parts.Length - failed} of {Parts.Length} parts let go of what they held, in {(Time.realtimeSinceStartupAsDouble - at) * 1000:0.0} ms");
    }

    private static bool Guard(string name, Action go)
    {
        try { go(); return true; }
        catch (Exception e) { if (_faults++ < 20) Out.Line($"saveload: {name}: {Hover.FirstLine(e.Message)}"); return false; }
    }
}
