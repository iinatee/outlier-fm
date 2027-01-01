using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using Outlier;

// dotnet run -p tools/club-preview OUTDIR [PICTURES]: for each club made up in Clubs.cs, OUTDIR gets
//   NAME.html   the page, to be looked at in a browser (a stand-in font, a fifth larger to come out as wide as FM's)
//   NAME.tree   every box as a line for the Yoga driver (tools/page-sim/engine/drv on the project's share), as ClubView makes them
//   NAME.boxes  what each box should be: x, y, w, h in its parent, and its words with their size (for the width check)
//   args 3, 4 and 5: only the pages whose name begins so; the room the opposition report is given (default his page's)
// PICTURES: a folder of pictures for the faces and badges (a Named's Ref is a file's name there).
CultureInfo.DefaultThreadCurrentCulture = CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
string to = args[0], pics = args.Length > 1 && args[1] != "" ? args[1] : null;
Directory.CreateDirectory(to);
Theme.LearnOwn(); Theme.Club(0xF8D000); Theme.Choose(Environment.GetEnvironmentVariable("OLR_THEME") ?? "outlier");     // OLR_THEME: a theme's key (Theme.All)
if (Environment.GetEnvironmentVariable("OLR_HIGHLIGHT") is { } own) Theme.Highlight(own);                                          // OLR_HIGHLIGHT: "rose" and the rest (Theme.Accents)
// OLR_ROOM: "1680,860": the pages that are drawn smaller where there is less room (PageScale), in that room, and nothing else
bool whole = Environment.GetEnvironmentVariable("OLR_WHOLE") != null;                 // the same pages before they are made smaller, to compare
var room = Environment.GetEnvironmentVariable("OLR_ROOM")?.Split(',').Select(float.Parse).ToArray();
IEnumerable<(string, Bx)> In(float minW, float minH, float less, Func<float, float, IEnumerable<(string, Bx)>> pages) =>
    PageScale.Fit(room[0], room[1] - less, minW, minH, out float pw, out float ph, out float k) ? pages(pw, ph).Select(q => (q.Item1, whole ? q.Item2 : PageScale.Shrink(q.Item2, k))) : throw new Exception($"no room: {k}");
IEnumerable<(string, Bx)> Smaller() => In(ClubPlan.MinW, ClubPlan.MinH, 0, Clubs.Pages).Concat(In(HomePlan.MinW, HomePlan.MinH, 0, Homes.Pages)).Concat(In(CompSitePlan.MinW, CompSitePlan.MinH, 0, Comps.Pages))
    .Concat(In(CompTablePlan.MinW, CompTablePlan.MinH, 0, Comps.TablePages)).Concat(In(CompStatsPlan.MinW, CompStatsPlan.MinH, 0, Stats.Pages)).Concat(In(RecruitDraw.MinW, RecruitDraw.MinH, 0, Recruits.Pages)).Concat(In(StaffOffersPlan.MinW, StaffOffersPlan.MinH, 0, Hires.Pages))
    .Concat(In(FeedbackPlan.MinW, FeedbackPlan.MinH, 47, Feedbacks.Pages)).Concat(In(ReportPlan.MinW, ReportPlan.MinH, 156, Reports.Pages)).Concat(In(PressPlan.LeastW, PressPlan.LeastH, 0, Presses.Pages)).Concat(In(TrainingPlan.MinW, TrainingPlan.MinH, 0, Trainings.Pages));
string only = args.Length > 2 ? args[2] : null;     // names of the pages wanted begin with (more than one: commas between)
Sheet.UsMark = Sheet.UsInk = 0xE9C41F;               // ClubTint sets them in the game: the previews' club is Roda JC
foreach (var (name, page) in room != null ? Smaller() : only == "past" ? MatchPasts.Pages() : only == "men" ? MatchMen.Pages() : only == "area" ? SquadAreas.Pages() : Slims.Pages().Concat(Nxgns.Pages()).Concat(Trainings.Pages()).Concat(Slims.Smaller()).Concat(Clubs.Pages()).Concat(MatchFoots.Pages()).Concat(Recruits.Pages()).Concat(Hires.Pages()).Concat(Feedbacks.Pages()).Concat(args.Length > 4 ? Reports.Pages(float.Parse(args[3]), float.Parse(args[4])) : Reports.Pages()).Concat(args.Length > 4 ? Homes.Pages(float.Parse(args[3]), float.Parse(args[4])) : Homes.Pages()).Concat(Homes.Holiday()).Concat(Homes.CardPages()).Concat(args.Length > 4 ? MatchDays.Pages(float.Parse(args[3]), float.Parse(args[4])) : MatchDays.Pages()).Concat(Presses.Pages()).Concat(PressRooms.Pages()).Concat(Meetings.Pages()).Concat(Meetings.Pages(1680, 885)).Concat(PressRooms.Pages(1680)).Concat(Comps.Pages()).Concat(Comps.TablePages()).Concat(Stats.Pages()).Concat(Continues.Pages()).Concat(MatchNows.Pages()).Concat(MatchShapes.Pages()).Concat(MatchPenalties.Pages()).Concat(MatchOpposition.Pages()).Concat(MatchStages.Pages()).Concat(MatchGrids.Pages()).Concat(MatchGrids.More()).Concat(MatchGrids.Wides()).Concat(MatchGrids.Beside()).Concat(MatchReports.Pages()).Concat(MatchPasts.Pages()).Concat(MatchReports.Out()).Concat(LastMatches.Pages()).Concat(MatchMen.Pages()).Concat(SquadAreas.Pages()).Concat(Prefs.Pages()).Concat(Setups.Pages()).Concat(Duties.Pages()))
