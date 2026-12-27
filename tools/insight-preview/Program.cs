using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;
using System.Text.Json;
using Outlier;

// figures.json: { "note": "...", "w": 325, "h": 132, "tiles": [ { "title", "x", "y", "team": true, "pts": [ [x, y, own 0/1, "name", played, joined] ] } ] }
// (played and joined may be null). Every tile is drawn at w x h, then once more at the opened size when "big" is true.
CultureInfo.DefaultThreadCurrentCulture = CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
var doc = JsonDocument.Parse(File.ReadAllText(args[0])).RootElement;
float w = doc.GetProperty("w").GetSingle(), h = doc.GetProperty("h").GetSingle();
var sb = new StringBuilder("<!DOCTYPE html><meta charset=utf-8><style>body{margin:0;background:#0F151D;color:#E3E8EE;font-family:'Inter','DejaVu Sans',sans-serif;width:" + (doc.TryGetProperty("page", out var pg) ? pg.GetInt32() : 1480) + "px}" +
    ".g{display:flex;flex-wrap:wrap;gap:14px;padding:18px}.t{border-top:1px solid #2F3B4A;padding:10px 11px;box-sizing:content-box}.h{font-size:11px;letter-spacing:.6px;color:#9DB9DA;font-weight:700;margin-bottom:8px}" +
    ".c{display:inline-block;margin-top:8px;font-size:12px;font-weight:700}.k{font-size:12px;color:#A9B3C0;margin-top:7px;line-height:1.35;height:33px}.n{padding:16px 18px 0;font-size:14px;color:#A9B3C0}svg{display:block}</style>");
sb.Append("<div class=n>" + WebUtility.HtmlEncode(doc.GetProperty("note").GetString()) + "</div><div class=g>");
foreach (var t in doc.GetProperty("tiles").EnumerateArray())
{
    var pts = new List<Insight.Pt>();
    foreach (var p in t.GetProperty("pts").EnumerateArray())
        pts.Add(new Insight.Pt { X = F(p[0]), Y = F(p[1]), Own = p[2].GetInt32() == 1, Name = p[3].GetString(), Played = F(p[4]), Joined = F(p[5]) });
    string title = t.GetProperty("title").GetString();
    var plan = Insight.Choose(title, t.GetProperty("x").GetString(), t.GetProperty("y").GetString(), t.GetProperty("team").GetBoolean(), pts);
    if (plan == null) { Console.WriteLine($"{title}: no plan (the plain scatter)"); continue; }
    Console.WriteLine($"{title}: {plan.Kind} | {plan.Head} | {plan.Value} | {plan.Chip} | {plan.Take}");
    if (t.TryGetProperty("club", out var cc)) { uint c = Convert.ToUInt32(cc.GetString(), 16); plan.Mark = ClubInk.Lift(c, ClubInk.MarkRatio); plan.Ink = ClubInk.Lift(c, ClubInk.InkRatio); }   // our club's colour, "FFDD00"
    bool big = t.TryGetProperty("big", out var b) && b.GetBoolean();
    float tw = big ? 560 : w, th = big ? 560 : h;
    var col = "#" + InsightScene.Band(float.IsNaN(plan.Score) ? 0.5f : plan.Score).ToString("X6");
    sb.Append($"<div class=t style='width:{tw}px'><div class=h>{WebUtility.HtmlEncode(title.ToUpperInvariant())}</div>{Svg(InsightScene.Build(plan, tw, th, big, big), tw, th)}" +
              $"<div class=c style='color:{col}'>{WebUtility.HtmlEncode(plan.Chip)}</div><div class=k>{WebUtility.HtmlEncode(plan.Take)}</div></div>");
}
File.WriteAllText(args[1], sb.Append("</div>").ToString());

static float F(JsonElement e) => e.ValueKind == JsonValueKind.Null ? float.NaN : e.GetSingle();

static string Svg(InsightScene.Scene s, float w, float h)
{
    var o = new StringBuilder($"<svg width={w} height={h} viewBox='0 0 {w} {h}'>");
    foreach (var q in s.Shapes)
    {
        string c = "#" + q.Rgb.ToString("X6"), st = $"stroke='{c}' stroke-opacity='{q.A}' stroke-width='{q.Width}' fill='none'";
        string pts = q.Pts == null ? "" : string.Join(" ", q.Pts);
        o.Append(q.Op switch
        {
            InsightScene.Op.Rect => $"<rect x='{q.X}' y='{q.Y}' width='{Math.Max(0, q.W)}' height='{Math.Max(0, q.H)}' fill='{c}' fill-opacity='{q.A}'/>",
            InsightScene.Op.Circle => $"<circle cx='{q.X}' cy='{q.Y}' r='{q.W}' fill='{c}' fill-opacity='{q.A}'/>",
            InsightScene.Op.Ring => $"<circle cx='{q.X}' cy='{q.Y}' r='{q.W}' {st}/>",
            InsightScene.Op.Area => $"<polygon points='{pts}' fill='{c}' fill-opacity='{q.A}'/>",
            InsightScene.Op.Dots => $"<line x1='{q.X}' y1='{q.Y}' x2='{q.W}' y2='{q.H}' {st} stroke-linecap='round' stroke-dasharray='0.1 5'/>",
            _ => q.Pts != null ? $"<polyline points='{pts}' {st}/>" : $"<line x1='{q.X}' y1='{q.Y}' x2='{q.W}' y2='{q.H}' {st}/>",
        });
    }
    foreach (var t in s.Texts)
    {
        // the plate behind our names, as InsightPlot colours the label's own background
        if (t.Plate) o.Append($"<rect x='{(t.Align < 0 ? t.X : t.Align > 0 ? t.X - t.Max : t.X - t.Max / 2)}' y='{t.Y}' width='{t.Max}' height='{t.Size * InsightScene.LineH}' rx='2' fill='#{InsightScene.CBack:X6}' fill-opacity='0.82'/>");
        // the player hover icon, as PlayerIcon draws it
        if (t.Who != null)
        {
            float cx = t.X - InsightScene.IconW / 2, cy = t.Y + t.Size * InsightScene.LineH / 2;
            if (t.Plate) o.Append($"<rect x='{t.X - InsightScene.IconW}' y='{t.Y}' width='{InsightScene.IconW}' height='{t.Size * InsightScene.LineH}' fill='#{InsightScene.CBack:X6}' fill-opacity='0.82'/>");
            // the player's picture before it, in a row of ours (Faces): its empty circle
            if (t.Face > 0f) o.Append($"<circle cx='{t.X - FaceSize.RowRoom(t.Face) + t.Face / 2}' cy='{cy}' r='{t.Face / 2}' fill='#fff' fill-opacity='0.12'/>");
            o.Append($"<circle cx='{cx}' cy='{cy - 2.5f}' r='2.8' fill='#8A95A5'/><path d='M{cx - 4.9f} {cy + 5.7f} a4.9 4.9 0 0 1 9.8 0 z' fill='#8A95A5'/>");
        }
        o.Append($"<text x='{t.X}' y='{t.Y + t.Size * 1.02f}' font-size='{t.Size}' fill='#{t.Rgb:X6}' {(t.Bold ? "font-weight='700'" : "")} text-anchor='{(t.Align < 0 ? "start" : t.Align > 0 ? "end" : "middle")}'>{WebUtility.HtmlEncode(t.S)}</text>");
    }
    return o.Append("</svg>").ToString();
}
