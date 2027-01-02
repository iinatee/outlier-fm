using System;
using System.Collections.Generic;
using System.Linq;
using FM.UI;
using SI.Bindable;
using SI.Core;

using SI.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// What stands in an open message: its text, who or what it is about, and that one's facts, all asked of FM (MessageFrame.cs shows them)
internal static partial class MessageFrame
{
    private sealed class Open
    {
        public float At, Narrowed, DrawAt; public int Uid, Frames, Change, Before; public bool Left, Put, Decided, Who_, Full, Checked; public string Title = "", Body, TitleRaw = "", Blocks = "", Sig = "", Name = "", Seen = null, Was = "";
        public readonly MsgFacts F = new(); public TypedValue Item, Who, Fixture; public ClubAsk A;
        // what is known of the one it is about, by what the line is called, whenever it comes; the order is the page's
        public readonly Dictionary<string, (string Says, Named Link)> Said = new(); public readonly List<(string Part, string Name)> Order = new();
        public MsgOffer Offer = new(); public List<VisualElement> Rows = new(); public MatchNow.PastRead Past; public bool Findings_, News_;
        // staff's advice
        public VisualElement Tabs, Act, See, Head; public SIButton FmAck, FmApply; public string Ack = "", Apply = ""; public bool CanAck, CanApply, Said_; public List<(string Says, VisualElement E)> Topics = new();
    }
    private static Open _o;
    private static readonly HashSet<string> _news = new();

    private static void Begin(string title, float now)
    {
        var o = _o = new Open { At = now, Title = title }; Hide(); _look = now + 0.2f; Ask(o);
    }
    private static void End() { var o = _o; _o = null; if (o == null) return; o.A?.End(); o.Past?.End(); }

    private static ClubAsk.Place At(params (string, TypedValue)[] more) => ClubAsk.PlaceOf(ClubOurs.Club, ClubOurs.Team, null, null, null, more);

    private static void Ask(Open o)
    {
        if (Item() is not { } v || v.Get() == null) return; o.Item = Fm.Rewrap(v) ?? v; o.Uid = MessageKeep.Uid(v.Get());
        var a = o.A = new ClubAsk(Part) { Stays = true, At = At(("stringtype", TypedValue.Create(""))) };
        a.Ask(o.Item, "NewsTitleString", x => o.TitleRaw = x.AsString() ?? ""); a.Ask(o.Item, "NewsBodyString", x => o.Body = x.AsString() ?? "");
    }

    private static void Read(float now)
    {
        var o = _o; if (o.Left) return; if (o.Item == null) { Ask(o); if (o.Item == null) { if (now - o.At > Wait) ToFm("FM doesn't say which message is open"); return; } }
        if (!ClubOurs.Now(now) && !ClubOurs.Who(now) && now - o.At < 0.3f) return;
        o.A.Pump(Idle.ForPage(o.Put ? 2 : 6)); float age = now - o.At;
        // with what FM has under the text, which comes a few frames after it: once it is the same twice running. Only a job offer, which would be a page of ours, waits to be sure that there is nothing:
        // any other text is seen as it stands, and is looked at anew should boxes come after all (Again)
        // Settle: the boxes come 4 to 11 ms after the text, and until then those of the message before can stand there, the same twice running too
        if (!o.Decided)
        {
            string seen = Sign(); bool same = seen == o.Seen; o.Seen = seen; if (age < Settle || (o.Body == null || !same) && age < 0.5f) return; if (seen == "" && age < Nothing && MessageFrameRule.Offer(MessageRule.Plain(o.Body ?? "").Replace("\n", " ")).Is) return;
            o.Was = seen; Decide(o, now);
        }
        if (o.Past is { } p) { p.Tick(now, Idle.ForPage(3), ""); _news.Clear(); p.News(_news); if (_news.Count > 0) o.Change++; }
        if (o.F.Kind == MsgKind.Staff && o.Offer.Is && o.F.Staff == null && o.Who != null && !o.Put) StaffCard.Pump(_ => o.Offer.Job, now);
    }

    // ---- what it is ----------------------------------------------------------------------------------------------------------------------------------------------------------

    private static Named Paragraph(string raw) => new() { Raw = raw, Name = ManagerPlan.Prose(raw), Many = true };

    private static void Decide(Open o, float now)
    {
        o.Decided = true; var f = o.F; var tiles = Tiles(); string body = o.Body ?? ""; var parts = MessageRule.Parts(body); f.Text = parts.ConvertAll(Paragraph);
        if (Shown("ActionsTabButton") != null) { f.Kind = MsgKind.Advice; o.Who_ = o.Full = true; Advice(now); return; }
        var found = _scroll.Q("DataPointsList", (string)null); var match = found ?? _scroll.Q((string)null, "olr-msg-match");
        if (found != null && tiles.Count != 1) found = null;
        if (match != null && Fm.Context(match, "fixture", out _, true, _top) is { } fx && fx.Get() != null) { f.Kind = MsgKind.Match; o.Fixture = Fm.Rewrap(fx) ?? fx; o.Findings_ = found != null; Match(o); if (o.Findings_) { f.Findings = new(); o.Past = new MatchNow.PastRead(o.Fixture, found.hierarchy.parent, found.hierarchy.parent, now); } return; }
        if (match != null) Note("FM doesn't say which match its boxes are about");
        var links = Links(o.TitleRaw); links.AddRange(Links(body)); var one = MessageFrameRule.Subject(o.Title, links); bool story = _scroll.Q("NewsStoryBodyText", (string)null) is { } text && ClubStage.Showing(text) && tiles.Count == 1;
        if (one != null)
        {
            o.Who = (TypedValue)one.Of; o.Name = one.Words; f.Who.Name = one.Words; f.Kind = one.Kind switch { MessageFrameRule.Person => MsgKind.Player, MessageFrameRule.Comp => MsgKind.Competition, _ => MsgKind.Club };
            if (tiles.Count == 0 && Empty()) o.Offer = MessageFrameRule.Offer(MessageRule.Plain(body).Replace("\n", " "));
            if (f.Kind == MsgKind.Player) Person(o); else Else(o, one.Kind);
        }
        if (story) { o.News_ = true; News(o); f.Voices = new(); }
    }

    // Whose each link of a text is: FM's own text element tells, unseen
    private static List<MsgLink> Links(string raw)
    {
        var o = new List<MsgLink>(); foreach (string part in MessageRule.Parts(raw ?? ""))
        {
            var words = MessageRule.Links(part); if (words.Count == 0) continue; var t = KeyFindings.NameLink(_top, part, "", 12, new Color(0, 0, 0, 0)); t.style.display = DisplayStyle.None;
            try
            {
                if (t.TryCast<SIText>()?.EmbeddedData is not { } all || all.Count != words.Count) continue;
                for (int i = 0; i < all.Count; i++)
                    foreach (var kv in all[i])
                    {
                        if (kv.Value is not { } v || v.Get()?.TryCast<DatabaseRecordReference>() is not { } r) continue; var of = Fm.Rewrap(v) ?? v; int kind = (int)r.Type;
                        o.Add(new MsgLink { Words = words[i], Kind = kind, Of = of, Ref = ClubAsk.Record(of), Ours = ClubOurs.Is(of) || ClubOurs.IsTeam(of) || ClubAsk.Record(of) is { Kind: >= 0 } x && (x == ClubAsk.Record(ClubOurs.Club) || x == ClubAsk.Record(ClubOurs.Team)) }); break;
                    }
            }
            finally { t.RemoveFromHierarchy(); }
        }
        return o;
    }

    // ---- the one it is about ----------------------------------------------------------------------------------------------------------------------------------------------------

    private static void Lines(Open o, string part, params string[] names) { foreach (string n in names) o.Order.Add((part, n)); }
    private static void Say(Open o, string part, string name, string says, Named link = null) { if (!MessageFrameRule.Worth(says)) return; string key = part + "\n" + name; if (o.Said.TryGetValue(key, out var was) && was.Says == says) return; o.Said[key] = (says, link); o.Change++; }
    private static void Ordered()
    {
        var f = _o.F; f.About.Rows.Clear(); foreach (var p in f.Parts) p.Rows.Clear();
        foreach (var (part, name) in _o.Order) if (_o.Said.TryGetValue(part + "\n" + name, out var s)) (part == "" ? f.About : f.Part(part)).Put(name switch { XgHome => f.Home.Name, XgAway => f.Away.Name, _ => name }, s.Says, s.Link);
    }
    private static void Text(Open o, TypedValue from, string path, string part, string name, Func<string, string> as_ = null, bool counts = false) => o.A.Text(from, path, s => { if (o == _o) Say(o, part, name, as_ == null ? s : as_(s)); }, counts);
    private static void Thing(Open o, TypedValue from, string path, string part, string name, byte kind, bool counts = false)
    {
        var n = new Named(); o.A.Named(from, path, n, kind, counts, also: _ => { if (o == _o && n.Is) Say(o, part, name, n.Name, n); }); o.A.Ask(from, path + ".Name", _ => { if (o == _o && n.Is) Say(o, part, name, n.Name, n); }, false);
    }

    private static void Person(Open o)
    {
        var a = o.A; var f = o.F; var p = o.Who; Lines(o, "", "Age", "Nation", "Club", "Value", "Wage", "Contract ends"); if (o.Offer.Is) { Lines(o, "Offer", "From", "Job", "Compensation"); Say(o, "Offer", "From", o.Offer.From); Say(o, "Offer", "Job", o.Offer.Job); Say(o, "Offer", "Compensation", o.Offer.Money); }
        a.Named(p, "", f.Who, 0, also: null); a.Ask(p, "Name", _ => o.Change++, false); Text(o, p, "Age", "", "Age", counts: true); Thing(o, p, "Club", "", "Club", 1, true); Thing(o, p, "Nation", "", "Nation", 3);
        Text(o, p, "FullContract.Wage.DisplayValue", "", "Wage"); Text(o, p, "FullContract.EndDateShortText", "", "Contract ends");
        string job = ""; int mask = 0; bool? player = null;
        void Called() { if (o != _o || player == null) return; string was = f.Job; f.Job = player == true ? mask != 0 ? MessageFrameRule.First(Posn.Of(mask)?.Title ?? "") : "" : job; if (was != f.Job) o.Change++; }
        a.Ask(p, "IsPlayer", v => { player = ClubAsk.Yes(v); o.Who_ = true; f.Kind = player == true ? MsgKind.Player : MsgKind.Staff; if (player == true) Text(o, p, "TransferValueRange.TransferValueRangeString", "", "Value", s => s == "Not for Sale" ? "Not for sale" : s.Replace(" - ", " \u2013 ")); Called(); o.Change++; });
        a.Num(p, "BestSinglePositionMask", n => { int b = RecruitRule.Base((int)n); mask = b & -b; Called(); }, false); foreach (string path in new[] { "PreferredJob.JobString", "JobString", "ContextJob.JobString" }) a.Text(p, path, s => { if (MessageFrameRule.Worth(s)) { job = s; Called(); } }, false);
    }

    private static void Else(Open o, int kind)
    {
        var a = o.A; var f = o.F; var c = o.Who; o.Who_ = true; a.Ask(c, "Name", _ => o.Change++, false);
        if (kind == MessageFrameRule.Comp) { a.Named(c, "", f.Who, 2); Lines(o, "", "Nation", "Reputation"); Thing(o, c, "Nation", "", "Nation", 3, true); return; }
        bool team = kind == MessageFrameRule.Team; a.Named(c, "", f.Who, team ? (byte)0 : (byte)1); Lines(o, "", "Division", "Position", "Manager", "Stadium", "Nation", "Founded");
        void Team(TypedValue t) { Thing(o, t, "DivisionOrNextDivisionIfNone", "", "Division", 2, true); Text(o, t, "LeaguePositionString", "", "Position"); Thing(o, t, "Manager", "", "Manager", 0); Text(o, t, "Stadium.Name", "", "Stadium"); }
        if (team) Team(c); else { a.Ask(c, "MainTeam", v => { if (o == _o && v.Get() != null) Team(Fm.Rewrap(v) ?? v); }); Text(o, c, "YearFounded", "", "Founded"); } Thing(o, c, "Nation", "", "Nation", 3);
    }

    private const string XgHome = "\u0001home", XgAway = "\u0001away";      // a line under the team's own name, whenever that comes
    private static void Match(Open o)
    {
        var a = o.A; var f = o.F; var v = o.Fixture; o.Who_ = true; var at = At(("fixture", v)); double h = double.NaN, w = double.NaN; bool over = false; Lines(o, "", "Competition", "Date", "Kick-off", "Stadium", "Attendance"); Lines(o, "Expected goals", XgHome, XgAway);
        void Score() { string s = over ? BreakRule.Score(h, w) : ""; if (s != f.Score) { f.Score = s; o.Change++; } }
        a.Named(v, "HomeTeam", f.Home, 0, true, at, _ => o.Change++); a.Named(v, "AwayTeam", f.Away, 0, true, at, _ => o.Change++); a.Text(v, "HomeTeam.Name", _ => o.Change++, false, at); a.Text(v, "AwayTeam.Name", _ => o.Change++, false, at);
        a.Text(v, "HomeTeam.ShortName", s => { f.Home.Brief = s; o.Change++; }, false, at); a.Text(v, "AwayTeam.ShortName", s => { f.Away.Brief = s; o.Change++; }, false, at);
        a.Num(v, "HomeScore", n => { h = n; Score(); }, true, at); a.Num(v, "AwayScore", n => { w = n; Score(); }, true, at); foreach (string path in new[] { "HasResult", "HasFinalResult" }) a.Ask(v, path, x => { over |= ClubAsk.Yes(x); Score(); }, true, at);
        // the score leads to the match, as in FM's own header, which the column stands for
        a.Ask(v, "ResultLinkable", x => { string raw = x.AsString() ?? ""; if (o != _o || raw == "") return; f.Result.Raw = raw; f.Result.Name = ClubRead.Said(Fm.Text(raw)); o.Change++; }, false, at);
        var comp = new Named(); a.Named(v, "Competition", comp, 2, true, at); a.Ask(v, "Competition.Name", _ => { if (o == _o && comp.Is) Say(o, "", "Competition", comp.Name, comp); }, false, at);
        a.Ask(v, "FixtureDate", x => { if (o == _o) Say(o, "", "Date", PastRule.Day(ClubRead.Day(ClubAsk.Str(x)))); }, true, at); a.Text(v, "KickoffTime", s => { if (o == _o) Say(o, "", "Kick-off", s); }, false, at); a.Text(v, "Stadium.Name", s => { if (o == _o) Say(o, "", "Stadium", s); }, false, at);
        foreach (var (path, name) in new[] { ("HomeExpectedGoals", XgHome), ("AwayExpectedGoals", XgAway) }) a.Num(v, path, n => { if (o == _o && n > 0) Say(o, "Expected goals", name, NowRule.Write(n, 'g')); }, false, at);
        a.Num(v, "Attendance", n => { if (o == _o && n > 0) Say(o, "", "Attendance", Sheet.N(n)); }, false, at);
    }

    // ---- the pages that are ours ----------------------------------------------------------------------------------------------------------------------------------------------

    private static void News(Open o)
    {
        var a = o.A; var f = o.F; const string award = "Award"; Lines(o, award, "Award", "Appearances", "Goals", "Assists", "Clean sheets", "Average rating"); int said = 0;
        a.List(o.Item, "SocialReactions", rows =>
        {
            if (o != _o) return; var l = new List<MsgVoice>(); f.Voices = l; said++; o.Change++;
            foreach (var r in rows.Take(9))
            {
                var v = new MsgVoice(); l.Add(v); void Again_() => o.Change++; string fake = "";
                void Name() { if (v.Who.Ref == null && fake != "") { v.Fake = true; v.Who.Name = fake; } Again_(); }
                a.Text(r, "SocialFakeAuthorName", s => { fake = s; Name(); }, false); a.Text(r, "SocialFakeAuthorNameInitials", s => { v.Initials = s; Again_(); }, false); a.Text(r, "SocialStrings", s => { v.Says = s; Again_(); });
                a.Ask(r, "SocialAuthor", x => { if (x.Get() == null || ClubAsk.RecordKind(x) < 0) return; int kind = ClubAsk.RecordKind(x); v.IsClub = kind != MessageFrameRule.Person; v.Fake = false; v.Who.Name = ""; a.Named(Fm.Rewrap(x) ?? x, "", v.Who, (byte)(kind == MessageFrameRule.Club ? 1 : kind == MessageFrameRule.Comp ? 2 : 0), false); a.Ask(Fm.Rewrap(x) ?? x, "Name", _ => Again_(), false); }, false);
            }
        }, most: 9);
        const string d = "MediaNewsData."; a.List(o.Item, d + "SquadOfPlayers", l => { if (o == _o && l.Count > 0) { o.News_ = false; f.Voices = null; o.Change++; } }, false, most: 3);
        foreach (var (path, name) in new[] { ("Appearances", "Appearances"), ("Goals", "Goals"), ("Assists", "Assists"), ("CleanSheets", "Clean sheets"), ("AverageRating", "Average rating") }) Text(o, o.Item, d + path, award, name);
    }

    // Has all come that a page of ours shows? It gives way to FM's where it turns out that ours has nothing
    private static bool Whole(float now)
    {
        var o = _o; var f = o.F; float age = now - o.At;
        if (o.Offer.Is)
        {
            if (!o.Who_) return false; if (f.Kind != MsgKind.Staff) { o.Offer = new(); return true; } if (StaffCard.Facts("msg" + ClubAsk.Record(o.Who).No, f.Who, o.Offer.Job, now) is not { } s) return false;
            if (s.Own.Count + s.Mental.Count + s.Knowledge.Count > 0) { f.Staff = s; o.Change++; } return o.A.AllIn || age > Wait;
        }
        if (o.Findings_)
        {
            var block = _scroll.Q("DataPointsList", (string)null); var l = new List<(string, string, int)>(); o.Rows = block == null ? new() : Visible(block, "KeyFindingsRowExpect");
            for (int i = 0; i < o.Rows.Count; i++) l.Add((Said(o.Rows[i], "Title"), Said(o.Rows[i], "Description"), Buttons(o.Rows[i]).Count > 0 ? i : -1)); var found = MessageFrameRule.Findings(l);
            if (found.Count == 0) { if (age > Longest * 0.9f) { f.Findings = null; o.Findings_ = false; o.Past?.End(); o.Past = null; } return false; }
            if (found.Count != f.Findings.Count || !found.Select(x => x.Title + string.Join("", x.Says)).SequenceEqual(f.Findings.Select(x => x.Title + string.Join("", x.Says)))) { f.Findings = found; o.Change++; }
            if (_scroll.Q("SummaryStringText", (string)null)?.TryCast<TextElement>() is { } sum && Fm.Text(sum.text ?? "")?.Trim() is { Length: > 3 } all && !f.Text.Exists(t => t.Name.Contains(all))) { f.Text.Add(new Named { Raw = all, Name = all }); o.Change++; }
            f.Match = o.Past?.F; return o.A.AllIn && (MessageFramePlan.Drawn(f) || o.Past is { Settled: true });
        }
        if (o.News_)
        {
            if (f.Text.Count == 0) { f.Voices = null; return true; } if (!(o.A.AllIn && f.Voices.All(v => v.Who.Is && v.Says != "")) && age < Wait + 0.3f) return false;
            f.Voices.RemoveAll(v => !v.Who.Is || v.Says == ""); return true;
        }
        return true;
    }
    // Nothing but the text in FM's page: no box, nothing to press, and no word under the text
    private static bool Empty()
    {
        if (Acting(_scroll).Count > 0 || _scroll.Q("MessagesDynamicRemapper", (string)null) is not { } under) return false; return Says(under) == "";
    }
    // What FM has in its page just now, as far as what this message is hangs on it. FM puts the next message into the same elements, so what stands there can still be the one before
    private static string Sign()
    {
        string s = MessageFrameRule.Kinds(Kinds(Tiles())); if (s == "") return ""; if (_scroll.Q("DataPointsList", (string)null) is { } block) foreach (var r in Visible(block, "KeyFindingsRowExpect")) s += "|" + Said(r, "Title") + Said(r, "Description");
        return s;
    }
    private static List<VisualElement> Visible(VisualElement within, string name) { var l = new List<VisualElement>(); var all = within.Query<VisualElement>(name, (string)null).ToList(); for (int i = 0; i < all.Count; i++) if (ClubStage.Showing(all[i]) && Said(all[i], "Title") != "") l.Add(all[i]); return l; }
}
