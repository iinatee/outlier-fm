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
// "wall": the tunnel behind the interview as a picture: wall <file.png> <day|night> <first colour> <second colour> [open]
if (args.Length > 4 && args[0] == "wall") { var at = System.Diagnostics.Stopwatch.StartNew(); var d = TunnelArt.Mix(System.IO.File.ReadAllBytes($"../../plugin/Outlier/art/tunnel-{args[2]}.bin"), Convert.ToUInt32(args[3], 16), Convert.ToUInt32(args[4], 16), args.Length > 5); Console.WriteLine($"{args[1]}: {at.ElapsedMilliseconds} ms"); using var f = System.IO.File.Create(args[1]); PngOut.Write(f, d.Rgba, d.W, d.H, true); return; }
// "rooms": the rooms and lockers of a team meeting and a press conference in two colours, where the pages look for them: rooms <OUTDIR> <first colour> <second colour>
if (args.Length > 3 && args[0] == "rooms") { Directory.CreateDirectory(Path.Combine(args[1], "art")); foreach (string q in new[] { "room-locker0", "room-locker1", "room-dress", "room-press" }) if (File.Exists($"plugin/Outlier/art/{q}.bin")) { var d = TunnelArt.Mix(File.ReadAllBytes($"plugin/Outlier/art/{q}.bin"), Convert.ToUInt32(args[2], 16), Convert.ToUInt32(args[3], 16), false); using var f = File.Create(Path.Combine(args[1], "art", q + ".png")); PngOut.Write(f, d.Rgba, d.W, d.H, true); } File.Copy("plugin/Outlier/art/seat.png", Path.Combine(args[1], "art", "seat.png"), true); return; }
string to = args[0], pics = args.Length > 1 && args[1] != "" ? args[1] : null;
Directory.CreateDirectory(to);
Theme.LearnOwn(); Theme.Club(0xF8D000); Theme.Choose(Environment.GetEnvironmentVariable("OLR_THEME") ?? "outlier");     // OLR_THEME: a theme's key (Theme.All)
if (Environment.GetEnvironmentVariable("OLR_HIGHLIGHT") is { } own) Theme.Highlight(own);                                          // OLR_HIGHLIGHT: "rose" and the rest (Theme.Accents)
// OLR_ROOM: "1680,860": the pages that are drawn smaller where there is less room (PageScale), in that room, and nothing else
bool whole = Environment.GetEnvironmentVariable("OLR_WHOLE") != null;                 // the same pages before they are made smaller, to compare
var room = Environment.GetEnvironmentVariable("OLR_ROOM")?.Split(',').Select(float.Parse).ToArray();
IEnumerable<(string, Bx)> In(float minW, float minH, float less, Func<float, float, IEnumerable<(string, Bx)>> pages) =>
    PageScale.Fit(room[0], room[1] - less, minW, minH, out float pw, out float ph, out float k) ? pages(pw, ph).Select(q => (q.Item1, whole ? q.Item2 : PageScale.Shrink(q.Item2, k))) : throw new Exception($"no room: {k}");
IEnumerable<(string, Bx)> Smaller() => In(ClubPlan.MinW, ClubPlan.MinH, 0, Clubs.Pages).Concat(In(ClubPlan.MinW, ClubPlan.MinH, 0, Clubs.Boards)).Concat(In(HomePlan.MinW, HomePlan.MinH, 0, Homes.Pages)).Concat(In(CompSitePlan.MinW, CompSitePlan.MinH, 0, Comps.Pages))
    .Concat(In(CompTablePlan.MinW, CompTablePlan.MinH, 0, Comps.TablePages)).Concat(In(CompStatsPlan.MinW, CompStatsPlan.MinH, 0, Stats.Pages)).Concat(In(OverPlan.MinW, OverPlan.MinH, 0, Overs.Pages)).Concat(In(RecruitDraw.MinW, RecruitDraw.MinH, 0, Recruits.Pages)).Concat(In(StaffOffersPlan.MinW, StaffOffersPlan.MinH, 0, Hires.Pages)).Concat(In(CrewPlan.MinW, CrewPlan.MinH, 0, Crews.Pages))
    .Concat(In(FeedbackPlan.MinW, FeedbackPlan.MinH, 47, Feedbacks.Pages)).Concat(In(ReportPlan.MinW, ReportPlan.MinH, 156, Reports.Pages)).Concat(In(PressPlan.LeastW, PressPlan.LeastH, 0, Presses.Pages)).Concat(In(TrainingPlan.MinW, TrainingPlan.MinH, 0, Trainings.Pages)).Concat(In(PlannerPlan.MinW, PlannerPlan.MinH, 0, Planners.Pages));
string only = args.Length > 2 ? args[2] : null;     // names of the pages wanted begin with (more than one: commas between)
Sheet.UsMark = Sheet.UsInk = 0xE9C41F;               // ClubTint sets them in the game: the previews' club is Roda JC
foreach (var (name, page) in room != null ? Smaller() : only == "hd-board" ? Clubs.Boards() : only == "msg" ? Messages.Pages() : only == "past" ? MatchPasts.Pages() : only == "talk" ? MatchDays.Talks(args.Length > 4 ? float.Parse(args[3]) : 2258, args.Length > 4 ? float.Parse(args[4]) : 883) : only == "tunnel" ? MatchReports.Tunnels(args.Length > 4 ? float.Parse(args[3]) : 2258, args.Length > 4 ? float.Parse(args[4]) : 883) : only == "v20" ? V20.Pages() : only == "men" ? MatchMen.Pages() : only != null && only.Split(',').All(o => o.StartsWith("find") || o.StartsWith("reports-")) ? Finds.Pages().Concat(Finds.Wide()) : only == "planner" ? Planners.Pages(args.Length > 4 ? float.Parse(args[3]) : 2061, args.Length > 4 ? float.Parse(args[4]) : 889) : only == "area" ? SquadAreas.Pages() : only == "editor" ? Editors.Pages() : only == "over" ? Overs.Pages().Concat(Overs.Close()) : Slims.Pages().Concat(Nxgns.Pages()).Concat(Messages.Pages()).Concat(Trainings.Pages()).Concat(Slims.Smaller()).Concat(Clubs.Pages()).Concat(MatchFoots.Pages()).Concat(Recruits.Pages()).Concat(Finds.Pages()).Concat(Finds.Wide()).Concat(Hires.Pages()).Concat(Crews.Pages()).Concat(Feedbacks.Pages()).Concat(args.Length > 4 ? Reports.Pages(float.Parse(args[3]), float.Parse(args[4])) : Reports.Pages()).Concat(args.Length > 4 ? Homes.Pages(float.Parse(args[3]), float.Parse(args[4])) : Homes.Pages()).Concat(Homes.Holiday()).Concat(Homes.CardPages()).Concat(args.Length > 4 ? MatchDays.Pages(float.Parse(args[3]), float.Parse(args[4])) : MatchDays.Pages()).Concat(Presses.Pages()).Concat(PressRooms.Pages()).Concat(Meetings.Pages()).Concat(Meetings.Pages(1680, 885)).Concat(PressRooms.Pages(1680)).Concat(Comps.Pages()).Concat(Comps.TablePages()).Concat(Stats.Pages()).Concat(Continues.Pages()).Concat(MatchNows.Pages()).Concat(MatchShapes.Pages()).Concat(MatchPenalties.Pages()).Concat(MatchOpposition.Pages()).Concat(MatchStages.Pages()).Concat(MatchGrids.Pages()).Concat(MatchGrids.More()).Concat(MatchGrids.Wides()).Concat(MatchGrids.ShotMaps()).Concat(MatchGrids.Beside()).Concat(MatchReports.Pages()).Concat(MatchPasts.Pages()).Concat(MatchReports.Out()).Concat(LastMatches.Pages()).Concat(MatchMen.Pages()).Concat(SquadAreas.Pages()).Concat(Overs.Pages()).Concat(Prefs.Pages()).Concat(Setups.Pages()).Concat(Duties.Pages()).Concat(Editors.Pages()).Concat(Archives.Pages()))
{
    if (only != null && only != "talk" && only != "tunnel" && !only.Split(',').Any(o => name.StartsWith(o))) continue;
    Look.Page = page; Look.Pick = page.Pick?.Split('\n');
    var html = new StringBuilder("<!doctype html><meta charset=utf-8><link rel=stylesheet href=preview.css><body style='width:" + page.W + "px;height:" + page.H + "px;background:#" + Theme.Map(Olr.Bar).ToString("X6") + "'>");
    if (name.StartsWith("meeting-team") || name.StartsWith("meeting-many") || name.StartsWith("meeting-more") || name.StartsWith("meeting-end") || name.StartsWith("meeting-empty-team") || name.StartsWith("press-room")) { float rw = Math.Max(page.W, page.H * 2.55f); html.Append($"<div style='left:0;top:0;width:{page.W}px;height:{page.H}px;overflow:hidden'><img style='position:absolute;left:{(page.W - rw) / 2}px;top:0;width:{rw}px;height:{rw / 2.55f}px' src='art/room-{(name[0] == 'm' ? "dress" : "press")}.png'></div>"); }
    Html(html, page, pics);
    File.WriteAllText(Path.Combine(to, name + ".html"), html + "</body>");
    var tree = new StringBuilder(); var boxes = new StringBuilder();
    Lines(tree, boxes, page, 0, "");
    File.WriteAllText(Path.Combine(to, name + ".tree"), tree.ToString());
    File.WriteAllText(Path.Combine(to, name + ".boxes"), boxes.ToString());
    Console.WriteLine($"{name}: {boxes.ToString().Split('\n').Length - 1} boxes");
}

static string C(uint c, float a = 1) => (c = Theme.Map(c)) >= 0 && a >= 1 ? "#" + c.ToString("X6") : $"rgba({c >> 16 & 255},{c >> 8 & 255},{c & 255},{a})";

static void Lines(StringBuilder t, StringBuilder o, Bx b, int depth, string tile)
{
    if (b.Key != null) tile = b.Key;
    string edge = b.Edge != null ? " b_left=1 b_top=1 b_right=1 b_bottom=1" : "";
    t.Append(depth).Append(depth == 0 ? "" : $" abs=1 a_left={b.X} a_top={b.Y}").Append($" w={b.W} h={b.H}").Append(edge).Append('\n');
    o.Append(string.Join("\t", tile, depth, b.X, b.Y, b.W, b.H, b.Edge != null ? 1 : 0, b.Size, b.Bold ? 1 : 0, b.Narrow ? 1 : 0, b.Wrap ? 1 : 0, b.Scrolls ? 1 : 0, b.Text ?? "")).Append('\n');
    foreach (var k in b.Every()) Lines(t, o, k, depth + 1, tile);
}

static void Html(StringBuilder o, Bx b, string pics)
{
    var s = new StringBuilder($"left:{b.X}px;top:{b.Y}px;width:{b.W}px;height:{b.H}px;");
    bool chosen = b != Look.Page && b.Pick != null && Look.Pick?.Contains(b.Pick) == true;
    if (chosen) s.Append((b.PickLine ? "" : "background:#2B3D52;") + "box-shadow:inset 3px 0 #9DB9DA;");
    if ((!chosen || b.PickLine) && b.Fill is { } f) s.Append($"background:{C(f, b.FillA)};");
    if (b.Edge is { } e) s.Append($"border:1px solid {C(e, b.EdgeA)};");
    if (b.Round > 0) s.Append($"border-radius:{b.Round}px;");
    if (b.Text != null || b.Scrolls || b.Clip) s.Append("overflow:hidden;");
    if (b.Faint < 1) s.Append($"opacity:{b.Faint};");
    o.Append($"<div style='{s}'{(b.Way != null ? $" data-way='{string.Join(",", b.Way)}' data-every={b.Takes} data-ahead={b.Ahead}" : "")}{(b.Key != null ? $" data-t='{b.Key}'" : "")}{(b.Tip != null ? $" title='{WebUtility.HtmlEncode(b.TipTitle + "\n" + string.Join("\n", b.Tip))}'" : "")}>");
    string Pic(Named w, string cls) => pics != null && w?.Ref is string r && r != "" ? $"<img class={cls} src='{pics}/{r}.png'>" : cls == "f" ? "<i class=nof></i>" : "<i class=noc></i>";
    if (b.Pic != null) o.Append($"<img style='width:100%;height:100%;object-fit:fill' src='data:image/png;base64,{Convert.ToBase64String(Png.Of(b.Pic))}'>");
    if (b.Face != null && b.Cut) o.Append(pics != null && b.Face.Ref is string { Length: > 0 } cut ? $"<img style='width:100%;height:100%;object-fit:contain;object-position:bottom' src='{pics}/{cut}.png'>" : Look.Shape);
    else if (b.Face != null) o.Append(Pic(b.Face, "f"));
    if (b.Badge != null) o.Append(Pic(b.Badge, "c"));
    if (b.Art != null) o.Append($"<img class=c src='art/{b.Art}.png'>");
    if (b.Style != null) o.Append($"<i class=st title='{b.Style}'></i>");
    if (b.Icon != null) o.Append("<svg class=hi viewBox='0 0 16 22' fill='#9AA6B5'><circle cx='8' cy='7' r='3.2'/><path d='M2 16.5c0-3.3 2.500-5 6-5s6 1.700 6 5z'/></svg>");
    if (b.Shirt is { Pic: not null } own) o.Append($"<img class=c src='{pics}/{own.Pic}.png'>");
    else if (b.Shirt != null) { var p = new Svg(); Sheet.Shirt(p, 0, 0, b.W, b.Shirt.Back, b.Shirt.Fore); o.Append($"<svg width={b.W} height={b.H}>{p.O}</svg>"); }
    if (b.Stars.Known) for (int i = 0; i < 5; i++) o.Append($"<svg class=star style='position:absolute;left:{i * 14}px;top:0' width=16 height=16 viewBox='0 0 16 16'>{Look.Star(b.Stars.Class(i))}</svg>");
    if (b.Act is { Bare: false }) o.Append($"<div style='left:0;top:0;width:100%;height:{b.H}px;box-sizing:border-box;border:1px solid {(b.Act.Main ? "#6F93BD" : "#56697F")};background:{(b.Act.Main ? "#3F6690" : "#1D2632")};border-radius:4px'><span style='text-align:center;font-size:{b.Act.Size * 1.19f * (Look.Page.W < 1400 ? 0.85f : 1)}px;color:#fff;line-height:{b.H - 2}px'>{WebUtility.HtmlEncode(b.Act.Text)}</span></div>");
    // OLR_LIT: a pizza's slice as under the mouse, with the words and rows that light up with it
    string lit = Environment.GetEnvironmentVariable("OLR_LIT");
    if (lit != null && b.Of == lit && b.Text != null) b.Ink = Olr.White;
    if (lit != null && b.Of == lit && b.Text == null) o.Append($"<div style='left:0;top:0;width:100%;height:100%;background:{C(Olr.White, 0.1f)}'></div>");
    if (b.Draw != null) { var p = new Svg(); b.Draw(p); if (lit != null && b.Pie != null) b.Pie.Light(p, Array.IndexOf(b.Pie.Keys, lit)); o.Append($"<svg width={b.W} height={b.H}>{p.O}</svg>"); }
    if (b.Text != null)
        o.Append($"<span class='{(b.Narrow ? "n" : "")} {(b.Wrap ? "w" : "")}' style='text-align:{(b.Align < 0 ? "left" : b.Align > 0 ? "right" : "center")};font-size:{b.Size * (b.Narrow ? 1.2f : 1.19f)}px;color:{C(b.Ink)};{(b.Bold ? "font-weight:650;" : "")}{(b.Wrap ? $"line-height:{b.Size * 1.3f}px" + (b.Mid ? ";height:auto;top:50%;transform:translateY(-50%)" : "") : $"line-height:{b.H}px")}'>{(b.Plate ? "<u>" : "")}{WebUtility.HtmlEncode(b.Text)}{(b.Plate ? "</u>" : "")}</span>");
    foreach (var k in b.Every()) Html(o, k, pics);
    o.Append("</div>");
}

static class Look
{
    internal static string[] Pick; internal static Bx Page;
    internal const string Shape = "<svg viewBox='0 0 100 100' width='100%' height='100%' fill='#fff' fill-opacity='.22'><circle cx='50' cy='38' r='18'/><circle cx='50' cy='98' r='36'/></svg>";
    const string P = "M8 1.2l2 4.6 5 .4-3.800 3.200 1.200 4.900L8 11.700l-4.400 2.600 1.200-4.900L1 6.200l5-.4z";
    // by FM's class for it: gold what is sure, pale what may be
    internal static string Star(string c)
    {
        double now = c.StartsWith("ability-max") ? 1 : c.StartsWith("ability-half") ? 0.5 : 0, may = c.Contains("level-full") ? 1 : c.Contains("level-half") ? (now > 0 ? 1 : 0.5) : now;
        string id = "s" + (int)(now * 2) + (int)(may * 2);
        return $"<defs><clipPath id={id}a><rect width='{16 * now}' height=16 /></clipPath><clipPath id={id}b><rect width='{16 * may}' height=16 /></clipPath></defs><path d='{P}' fill='#3A4656'/><path d='{P}' fill='#D9C79A' clip-path='url(#{id}b)'/><path d='{P}' fill='#F5B335' clip-path='url(#{id}a)'/>";
    }
}

sealed class Svg : IPen
{
    public readonly StringBuilder O = new();
    static string C(uint c) => "#" + Theme.Map(c).ToString("X6");
    static string P(float[] v) => string.Join(" ", v);
    public void Rect(float x, float y, float w, float h, uint c, float a) => O.Append($"<rect x='{x}' y='{y}' width='{w}' height='{h}' fill='{C(c)}' fill-opacity='{a}'/>");
    public void Line(float x0, float y0, float x1, float y1, uint c, float a, float w, bool d = false) => O.Append($"<line x1='{x0}' y1='{y0}' x2='{x1}' y2='{y1}' stroke='{C(c)}' stroke-opacity='{a}' stroke-width='{w}' {(d ? "stroke-dasharray='4 4'" : "")}/>");
    public void Path(float[] v, uint c, float a, float w, bool z = false) => O.Append($"<{(z ? "polygon" : "polyline")} points='{P(v)}' fill='none' stroke='{C(c)}' stroke-opacity='{a}' stroke-width='{w}' stroke-linejoin='round'/>");
    public void Area(float[] v, uint c, float a) => O.Append($"<polygon points='{P(v)}' fill='{C(c)}' fill-opacity='{a}'/>");
    public void Disc(float x, float y, float r, uint c, float a) => O.Append($"<circle cx='{x}' cy='{y}' r='{r}' fill='{C(c)}' fill-opacity='{a}'/>");
    public void Ring(float x, float y, float r, uint c, float a, float w) => O.Append($"<circle cx='{x}' cy='{y}' r='{r}' fill='none' stroke='{C(c)}' stroke-opacity='{a}' stroke-width='{w}'/>");
}

// Bx.Pic as a picture file: the dots the other way up, as a page has them
static class Png
{
    internal static byte[] Of(Dots d)
    {
        var raw = new byte[d.H * (d.W * 4 + 1)];
        for (int r = 0; r < d.H; r++) Array.Copy(d.Rgba, (d.H - 1 - r) * d.W * 4, raw, r * (d.W * 4 + 1) + 1, d.W * 4);
        var z = new MemoryStream(); using (var q = new System.IO.Compression.ZLibStream(z, System.IO.Compression.CompressionLevel.Fastest, true)) q.Write(raw);
        var o = new MemoryStream(); o.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
        void Part(string name, byte[] data)
        {
            var all = Encoding.ASCII.GetBytes(name).Concat(data).ToArray(); uint c = 0xFFFFFFFF;
            foreach (byte b in all) { c ^= b; for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? c >> 1 ^ 0xEDB88320 : c >> 1; }
            o.Write(Big(data.Length)); o.Write(all); o.Write(Big((int)~c));
        }
        static byte[] Big(int n) => new[] { (byte)(n >> 24), (byte)(n >> 16), (byte)(n >> 8), (byte)n };
        Part("IHDR", Big(d.W).Concat(Big(d.H)).Concat(new byte[] { 8, 6, 0, 0, 0 }).ToArray()); Part("IDAT", z.ToArray()); Part("IEND", Array.Empty<byte>());
        return o.ToArray();
    }
}
