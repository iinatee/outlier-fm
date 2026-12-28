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

// FM's "Breaking News" after a match as a page of Outlier's (PressPlan.cs says what goes where and why; here is what FM is asked and what is pressed).
//
//  * FM opens PostMatchNewsPanel after the interview, under a bar that is a panel of its own (PostMatchNewsPanelTitle): the bar with its Continue stays FM's.
//  * FM's own part of the panel is not taken away but made invisible, as around the match (MatchDay): it stays laid out, for every press is made on its button.
//  * It has one of two blocks in it, a league's (with the table) or a cup's (with the players' statistics): which one FM made says which page ours is.
//  * The clubs' colours and the score are those of the report at full time (MatchBreak.Kept), so the page stands from its first frame; without that FM is asked.
//  * Another stage than a table in the league's block (groups, ties), too little room, a fault, no answers: FM's page.
//  * Back from a story it is as it was: what was known is drawn at once, and read again behind it.
// [Views] MatchNews. Log: "news:".
internal static class PressPage
{
    private const string Part = "news", Panel = "PostMatchNewsPanel", Title = "PostMatchNewsPanelTitle";
    private const float FirstAt = 0.35f, GiveUp = 3f, RoomBy = 1.5f, Cap = 1.5f, Pause = 0.1f, Look = 0.25f, Units = 945;

    private sealed class Reading
    {
        public readonly PressFacts F = new(); public readonly ClubAsk A = new(Part); public float From;
        public TypedValue Fixture, Comp, Ours, Stage; public int Rank = 9, Type = -1; public float FinalAt = -1; public bool On, Swapped; public int Filled = -1, Heard = -1; public float HeardAt; public float Quiet(float now) => now - Math.Max(HeardAt, From); public readonly List<(TypedValue Row, Game G)> Near = new();       // On: it is what the page shows. Quiet: how long FM has said nothing new
        public bool Over, Final, Dated, Sides, StoriesIn, GamesIn, TableIn;
        public double HomeN = double.NaN, AwayN = double.NaN; public string AggH = "", AggA = ""; public readonly PressStory Second = new(); public readonly List<PressStory> Rest = new();
        public readonly List<PressGame> Plain = new(), Grouped = new(); public readonly List<Game> Ahead = new(); public string NextOf = "";
        public void End() { if (Over) return; Over = true; A.End(); }
    }
    private sealed class Page
    {
        public VisualElement Panel, Host; public readonly List<VisualElement> Fm = new(); public ClubView View; public bool? Cup;
        public float From, W, H, Top, K = 1, Small = 1, NextLook, DrawnAt; public float Up = float.NaN; public int Built = -1, Asked; public bool Shown, Framed, Told; public Wanted Want;
        public float Since, Wait = -1; public int Early, Again; public bool Old;                                 // Since: this reading's looking for the match; Wait: until then nothing is asked; Old: FM still gave the match before
    }
    private static Page _p; private static Reading _r; private static BreakFacts _kept;
    private static PressFacts _known; private static float _knownOf = -1;      // the page as it last stood, and the end of the match it was about
    private static bool _broken; private static int _faults, _notes;
    private static readonly List<(Bindings.Key Key, Bindings.ValueChangedCallback Cb)> Hold = new();

    private static void Note(string s) { if (_notes++ < 40) Out.Line($"{Part}: {s}"); }

    // Fade's hook for every panel FM opens. True: its opening is seen to here
    public static bool Opened(VisualElement panel)
    {
        if (panel?.name != Panel || _broken || Settings.PartOff(Part) || !Settings.On("MatchNews")) return false;
        if (_p is { Host: { panel: not null } } on && on.Panel.Pointer == panel.Pointer) return true;       // FM only says again that it is there
        Close(); float now = Time.realtimeSinceStartup; _kept = MatchBreak.Kept; MatchGround.Keep(now);
        var p = _p = new Page { Panel = panel, From = now, Since = now };
        // out of sight before its first layout
        for (int i = 0; i < panel.hierarchy.childCount; i++) p.Fm.Add(panel.hierarchy[i]); foreach (var e in p.Fm) e.style.visibility = Visibility.Hidden;
        return p.Fm.Count > 0;
    }
    public static void NewSave() { Close(); _shut = false; _known = null; _kept = null; _knownOf = -1; }

    private static void Close()
    {
        if (_p is not { } p) return; _p = null; Fm.Release(Hold);
        if (_r != null) { if (_r.On && p.Shown) { _known = _r.F; _knownOf = MatchMode.EndedAt; } _r.End(); _r = null; }
        try { p.View?.Dispose(); } catch { } try { p.Host?.RemoveFromHierarchy(); } catch { }
        foreach (var e in p.Fm) try { e.style.visibility = StyleKeyword.Null; } catch { }
    }
    private static void Leave(string why) { Close(); Note($"{why}: FM's own shown"); }

    public static void Tick(float now)
    {
        if (_p == null) return;
        try { Live(_p, now); }
        catch (Exception e)
        {
            _broken = ++_faults >= ClubStage.MaxFaults;
            try { Leave($"{(_broken ? "off for this session" : "fault")}: {Hover.FirstLine(e.Message)} {ClubPage.Where(e)}"); } catch { }
        }
    }

    private static void Live(Page p, float now)
    {
        if (p.Panel.panel == null) { if (now - p.From > 0.6f || p.Shown) Close(); return; }
        if (p.View == null && !Mount(p, now)) return;
        if (now >= p.NextLook) { p.NextLook = now + (p.Shown ? Look : 0.05f); if (!Room(p)) return; p.Cup ??= Which(p); }
        if (p.Cup == null) { if (now - p.From > RoomBy) Leave("neither the league's nor the cup's block was found"); return; }
        if (_r == null && now >= p.Wait) { Begin(p, now); if (_p != p) return; }
        if (_r != null) { _r.A.Pump(Idle.ForPage()); if (_r.Heard != _r.A.Version) { _r.Heard = _r.A.Version; _r.HeardAt = now; } Right(p, _r, now); if (_p != p) return; }
        if (_r != null) { Short(p, _r, now); if (_p != p) return; }
        if (_r != null) { if (!_r.Final && PressRule.OfToday(_r.F, _r.Quiet(now)) == true && (_r.Final = _r.A.Settled(now, _r.Sides && _r.StoriesIn && _r.GamesIn && (_r.F.Cup || _r.TableIn), Cap))) _r.FinalAt = now; Again(p, _r, now); }
        if (p.Want != null) { Seek(p); if (_p != p) return; }
        Paint(p, now);
    }

    // ---- the page over FM's -------------------------------------------------------------------------------------------------------------------------------------

    private static bool? Which(Page p) => p.Panel.Q("CompNews", (string)null) != null ? false : p.Panel.Q("PlayerStats", (string)null) != null ? true : null;

    // In menu units, k of FM's to one (MatchDay.Measure). It begins a little under FM's bar, wherever FM lets its own begin
    private static bool Measure(Page p, out float w, out float h, out float top, out float k, out float small)
    {
        top = 0; k = small = 1; if (!ClubStage.Size(p.Panel, out w, out h)) return false; var root = p.Panel.panel?.visualTree; if (root == null) return false;
        if (float.IsNaN(p.Up))
        {
            var bar = root.Q(Title, (string)null) ?? root.Q("BindingRoot_" + Title, (string)null); float up = MatchLift.Above(p.Panel, bar, out string why); bool late = Time.realtimeSinceStartup - p.From > 0.3f; if (float.IsNaN(up) && !late) return false;
            var head = bar?.Q("Header", (string)null)?.worldBound ?? default; float under = head.height is > 8 and < 120 ? head.yMax + 4 - p.Panel.worldBound.y : 0; p.Up = up > 0 ? -up : Math.Clamp(under, 0, h * 0.2f); Note($"{why}: ours begins {p.Up:0} from there");
        }
        top = p.Up; float all = root.layout.height; if (all > 400 && Math.Abs(all / Units - 1) > 0.02f) k = Math.Clamp(all / Units, 0.5f, 3); h = (h - top) / k; w /= k; PageScale.Fit(w, h, PressPlan.LeastW, PressPlan.LeastH, out w, out h, out small); return true;
    }

    private static bool Mount(Page p, float now)
    {
        if (!Measure(p, out float w, out float h, out float top, out float k, out float small)) { if (now - p.From > RoomBy) Leave("the page is not made as expected"); return false; }
        if (!PressPlan.Fits(w, h)) { if (now - p.From > 0.15f) Leave($"{w:0} x {h:0} is too little room"); return false; }
        BlackBox.Made(Part); (p.W, p.H, p.Top, p.K, p.Small) = (w, h, top, k, small); k *= small;
        p.Host = new VisualElement { name = "olr-match-news" }; var s = p.Host.style; s.position = Position.Absolute; s.left = 0; s.top = top; s.width = w * k; s.height = h * k; s.overflow = Overflow.Hidden; s.backgroundColor = KeyFindings.Hex(MatchGrid.Shade);
        p.View = new ClubView("olr-match-news-view", Part, what => Clicked(p, what)) { Zoom = k }; p.Host.Add(p.View.Root); ClubStage.Dress(p.Host);
        p.Panel.hierarchy.Add(p.Host);                                                                      // last: over FM's page
        if (MatchGround.Holds) MatchGround.Lend(p.Host, p.Panel.worldBound.position + new Vector2(0, top)); return true;
    }
    private static bool Room(Page p)
    {
        if (!Measure(p, out float w, out float h, out float top, out float k, out float small) || Math.Abs(w - p.W) <= 0.5f && Math.Abs(h - p.H) <= 0.5f && Math.Abs(top - p.Top) <= 0.5f && Math.Abs(k - p.K) < 0.002f && Math.Abs(small - p.Small) < 0.002f) return true;
        if (!PressPlan.Fits(w, h)) { Leave($"the page became {w:0} x {h:0}"); return false; }
        (p.W, p.H, p.Top, p.K, p.Small) = (w, h, top, k, small); k *= small; p.View.Zoom = k; p.Built = -1; p.Framed = false; var s = p.Host.style; s.top = top; s.width = w * k; s.height = h * k; return true;
    }

    // ---- what FM is asked -----------------------------------------------------------------------------------------------------------------------------------------

    private static VisualElement Deep(VisualElement e, int by) { while (by-- > 0 && e.hierarchy.childCount > 0) e = e.hierarchy[0]; return e; }

    // The match the page is about, as FM's own page finds it: Human.Team.LastFixture under the name "fixture"
    private static void Begin(Page p, float now)
    {
        if (!ClubOurs.Who(now) || ClubOurs.Human == null) { if (now - p.Since > GiveUp) None(p, "no manager to read for"); return; }
        TypedValue match = null; try { match = Fm.Context(Deep(p.Fm[0], 4), "fixture", out _, true); } catch { }
        if (match?.Get() != null) { Start(p, Fm.Rewrap(match), now); return; }
        if (now - p.Since > 0.25f && p.Asked == 0) { p.Asked = 1; try { Fm.Once("human.Team.LastFixture", v => { if (v?.Get() != null && _p == p && _r == null && Time.realtimeSinceStartup >= p.Wait && Fm.Rewrap(v) is { } m) Start(p, m, Time.realtimeSinceStartup); }); } catch { } }
        if (now - p.Since > 0.5f && p.Asked == 1 && ClubOurs.Team != null) { p.Asked = 2; try { Hold.Add(Fm.Request(ClubOurs.Team, "LastFixture", v => { if (v?.Get() != null && _p == p && _r == null && Time.realtimeSinceStartup >= p.Wait && Fm.Rewrap(v) is { } m) Start(p, m, Time.realtimeSinceStartup); })); } catch { } }
        if (now - p.Since > GiveUp) None(p, "no match behind the page");
    }
    // A page that stands already, and whose reading was kept, stays as it is
    private static void None(Page p, string why) { if (!p.Shown || !Stands) { Leave(why); return; } if (p.Wait < float.MaxValue) Note(why + ": the page stays as it is"); p.Wait = float.MaxValue; }

    // Everything let go, to be asked again a little later: FM works a value out once for as long as anybody asks for it, and its release goes over some frames
    private static void Drop(Page p, float until) { _r?.End(); _r = null; Fm.Release(Hold); p.Asked = 0; p.Wait = p.Since = until; }

    // 0.46.1, 27 Dec: after Newcastle against Arsenal, played with Instant Result, FM's LastFixture was still the match a fortnight before when the page opened, and
    // it stood there for good. The match just played is one of today's: another one is changed for today's of your team, or asked for anew until FM has it
    private static void Right(Page p, Reading r, float now)
    {
        if (r.Final || r.Swapped || PressRule.OfToday(r.F, r.Quiet(now)) != false) return;
        if (!p.Old) { p.Old = true; Note($"FM's last match is still {r.F.Home.Team.Name} against {r.F.Away.Team.Name} of {r.F.Day}, today is {r.F.Today}"); }
        var row = r.Near.Find(q => PressRule.Ours(q.G, r.F)).Row ?? r.Grouped.Concat(r.Plain).FirstOrDefault(g => PressRule.Ours(g, r.F))?.Row as TypedValue;
        if (row != null) { Fm.Release(Hold); r.End(); Start(p, row, now); _r.Swapped = true; _r.F.Today = r.F.Today; Note($"today's match of your team taken {now - p.From:0.0} s after FM's page came"); return; }
        if (PressRule.LetGo(r.A.AllIn, now - r.From, r.Quiet(now), p.Early)) { p.Early++; Drop(p, now + 0.2f); if (p.Shown && p.Early > 8) None(p, "today's match not found again"); }
    }

    // 0.48.1, 28 Dec: Instant Result pressed before the match. Today's match was found, all of FM's answers were in, and still there was not enough for a page: what FM
    // said of it came from before it had a result, and stands for as long as it is asked for. Let go and asked again until it is enough. The score may be in the day's
    // results or the news; the page doesn't wait for it longer than Scoreless
    private const float Scoreless = 3.5f;
    private static string Lacks(Page p, Reading r, float now)
    {
        if (r.F.Score == "" && r.Filled != r.A.Version) { r.Filled = r.A.Version; Whole(r); }
        return PressRule.Lacks(r.F, r.Rest.Count > 0, now - p.From < Scoreless);
    }
    private static void Short(Page p, Reading r, float now)
    {
        if (p.Shown || p.Early > 8 || PressRule.OfToday(r.F, r.Quiet(now)) != true || !PressRule.LetGo(r.A.AllIn, now - r.From, r.Quiet(now), p.Early) || Lacks(p, r, now) is not { Length: > 0 } gone) return;
        Note($"asked again ({++p.Early}), FM has not said: {gone}"); Drop(p, now + 0.2f);
    }

    // The page stands, but FM may have answered from before the end: scores still at the minute Instant Result was pressed in. Read again where it is likely, a few times
    private static void Again(Page p, Reading r, float now)
    {
        if (!r.Final || !p.Shown || p.Want != null || Stands || p.Again >= 5) return; string why = PressRule.Doubt(r.F); if (why == "" && (_kept != null || p.Again > 0)) return;
        if (now - r.FinalAt < 1.2f * (1 << p.Again)) return;
        p.Again++; if (why != "") Note($"read again ({p.Again}): {why}"); _known = r.F; _knownOf = MatchMode.EndedAt; Drop(p, now + 0.4f);
    }
    // What is on the page is the reading before this one
    private static bool Stands => _known != null && _knownOf == MatchMode.EndedAt && _r is not { On: true };

    private static void Start(Page p, TypedValue fixture, float now)
    {
        var r = _r = new Reading { Fixture = fixture, From = now, Ours = ClubOurs.Team }; var a = r.A; var f = r.F; f.Cup = p.Cup == true;
        a.At = ClubAsk.PlaceOf(ClubOurs.Club, r.Ours, null, true, null, ("fixture", fixture), ("number", TypedValue.Create(0)));
        if (_kept is { } k) { f.Home = k.Stage.Home; f.Away = k.Stage.Away; f.Score = k.Score; f.Comp = k.Stage.League; if (k.Pens is { } q) f.Pens = $"Penalties {q.Home} - {q.Away}"; }
        else foreach (bool home in new[] { true, false }) { var s = home ? f.Home : f.Away; string side = home ? "HomeTeam" : "AwayTeam"; a.Named(fixture, side, s.Team); a.Text(fixture, side + ".ShortName", x => s.Team.Brief = x, false); a.Ask(fixture, side + ".KitHome.BackgroundColour", v => s.One = ClubAsk.Colour(v), false); a.Ask(fixture, side + ".KitHome.ForegroundColour", v => s.Two = ClubAsk.Colour(v), false); }
        if (r.Ours != null) a.Named(r.Ours, "", f.Us);
        if (f.Score == "") { a.Num(fixture, "HomeScore", n => { r.HomeN = n; Score(r); }); a.Num(fixture, "AwayScore", n => { r.AwayN = n; Score(r); }); }
        a.Text(fixture, "AggregateHomeScore", x => { r.AggH = x; if (f.Pens == "" && Agg(r.AggH, r.AggA) is { Length: > 0 } g) f.Pens = "Aggregate " + g; }, false); a.Text(fixture, "AggregateAwayScore", x => { r.AggA = x; if (f.Pens == "" && Agg(r.AggH, r.AggA) is { Length: > 0 } g) f.Pens = "Aggregate " + g; }, false);
        Fm.Once("game.CurrentGameDate", v => { if (r.Over) return; var (y, m, d) = ContractPlan.GameDate(v?.AsString() ?? ""); if (y > 0) { f.Today = $"{d}/{m}/{y}"; a.Version++; } });
        a.Ask(fixture, "FixtureDate", v => f.Day = ClubRead.Day(ClubAsk.Str(v)));
        a.Ask(fixture, "Competition", v => { if (r.Comp != null || v.Get() == null) return; r.Comp = Fm.Rewrap(v); r.Sides = true; Rest(r); });
        if (_kept == null) a.Named(fixture, "Competition", f.Comp, 2);
        // the next match, as at full time; and the last two, should FM's last match be an old one
        if (r.Ours != null) a.List(r.Ours, "FixtureList", rows => { r.Ahead.Clear(); r.Near.Clear(); foreach (var row in rows) { var g = HomeSite.Row(a, row); r.Ahead.Add(g); r.Near.Add((row, g)); } }, true, ClubAsk.PlaceOf(null, r.Ours, null, true, null, ("previousamount", TypedValue.Create(2)), ("futureamount", TypedValue.Create(3))), 8);
    }
    private static void Score(Reading r) { if (BreakRule.Score(r.HomeN, r.AwayN) is { Length: > 0 } s && r.HomeN >= 0 && r.AwayN >= 0) r.F.Score = s; }
    private static string Agg(string h, string a) { string N(string s) => new((s ?? "").Where(char.IsDigit).ToArray()); return N(h) != "" && N(a) != "" ? $"{N(h)} - {N(a)}" : ""; }

    // All that hangs on the competition
    private static void Rest(Reading r)
    {
        var a = r.A; var f = r.F; var c = r.Comp; var human = ClubOurs.Human;
        ClubAsk.Place At(params (string, TypedValue)[] more) => ClubAsk.PlaceOf(ClubOurs.Club, r.Ours, null, true, null, more.Append(("comp", c)).Append(("competition", c)).Append(("fixture", r.Fixture)).ToArray());
        void Head(int no, PressStory s) => a.Ask(human, "PostMatchNewsHeadline", v => { if (v.Get() != null && Fm.Rewrap(v) is { } row) { CompSite.Story(a, row, s.S, no == 0); More(a, row, s, true); } }, no == 0, At(("number", TypedValue.Create(no))));
        Head(0, f.Lead); if (f.Cup) Head(1, r.Second);
        a.List(human, "PostMatchStories", rows =>
        {
            r.StoriesIn = true; r.Rest.Clear(); foreach (var row in rows) { var s = new PressStory(); r.Rest.Add(s); CompSite.Story(a, row, s.S, true); More(a, row, s, false); }
        }, true, At(("number", TypedValue.Create(10))), 12);

        // the day's matches: FM gives them for one day, that of the game
        Fm.Once("game.CurrentGameDay", v => { if (v == null || r.Over || r.Dated || Fm.Rewrap(v) is not { } day) return; r.Dated = true; Games(r, At(("isforcedscreen", TypedValue.Create(true)), ("date", day))); });
        if (f.Cup) { Players(r, At); return; }
        string[] stages = { "CurrentStageAllowGroupStage", "CurrentStage" };
        for (int i = 0; i < stages.Length; i++) { int rank = i; a.Ask(c, stages[i], v => { if (rank >= r.Rank || r.Type >= 0 || v.Get() == null) return; r.Rank = rank; r.Stage = Fm.Rewrap(v); Table(r); }); }
    }

    // what CompSite doesn't ask of a story
    private static void More(ClubAsk a, TypedValue row, PressStory s, bool lead)
    {
        a.Num(row, "MediaNewsData.HomeScore", n => s.One = n, false); a.Num(row, "MediaNewsData.AwayScore", n => s.Two = n, false); a.Ask(row, "MediaNewsData.FixtureDate", v => s.Day = ClubRead.Day(ClubAsk.Str(v)), false); a.Text(row, "HeadlineSubTitle", x => { if (!s.Club.Is) s.Club.Name = s.Club.Raw = x; }, false);
        var club = new Named { Kind = 1 }; a.Ask(row, "BackgroundImageData.Club", v => { club.Ref = v.Get(); if (club.Is) s.Club = club; }, false); a.Text(row, "BackgroundImageData.Club.Name", x => { club.Name = club.Raw = x; if (x != "") s.Club = club; }, false);
        if (!lead) return; a.Words(row, "NewsBodyString", x => s.Body = x); a.Text(row, "ExternalNewsTag", x => s.Tag = x, false);
    }

    private static void Games(Reading r, ClubAsk.Place at)
    {
        var a = r.A;
        PressGame One(TypedValue row)
        {
            var g = new PressGame { Row = row }; a.Named(row, "HomeTeam", g.Home); a.Named(row, "AwayTeam", g.Away); a.Text(row, "HomeTeam.ShortName", x => g.Home.Brief = x, false); a.Text(row, "AwayTeam.ShortName", x => g.Away.Brief = x, false);
            a.Ask(row, "ResultLinkable", v => { string raw = v.AsString() ?? ""; g.Result.Raw = raw; g.Result.Name = ClubRead.Said(Fm.Text(raw)); }, false); a.Num(row, "HomeScore", n => g.HomeN = n); a.Num(row, "AwayScore", n => g.AwayN = n); a.Ask(row, "HasFinalResult", v => g.Final = ClubAsk.Yes(v)); a.Ask(row, "IsFutureMatch", v => g.Ahead = ClubAsk.Yes(v), false); a.Text(row, "KickoffTime", x => g.Time = x, false); string h = "", w = ""; a.Text(row, "AggregateHomeScore", x => { h = x; g.Agg = Agg(h, w); }, false); a.Text(row, "AggregateAwayScore", x => { w = x; g.Agg = Agg(h, w); }, false);
            void By(string path, List<PressEvent> into) => a.List(row, path, l =>
            {
                into.Clear(); foreach (var q in l) { var e = new PressEvent(); into.Add(e); a.Text(q, "Player.InitialSurname", x => e.Who = x, false); a.Text(q, "TimeString", x => e.When = x, false); a.Num(q, "EventType", n => e.Kind = (int)n, false); }
            }, false, most: 20);
            By("HomeEventInfos", g.HomeBy); By("AwayEventInfos", g.AwayBy); return g;
        }
        a.List(r.Comp, "Fixtures", rows => { r.GamesIn = true; r.Plain.Clear(); foreach (var row in rows) r.Plain.Add(One(row)); }, true, at, 40);
        a.List(r.Comp, "FixtureGroups", rows =>
        {
            r.GamesIn = true; r.Grouped.Clear(); if (rows.Count == 0) return;
            foreach (var row in rows) { string name = ""; var mine = new List<PressGame>(); a.Text(row, "Name", x => { name = x; foreach (var g in mine) g.Group = x; }, false); a.List(row, "Fixtures", l => { foreach (var g in mine) r.Grouped.Remove(g); mine.Clear(); foreach (var q in l) { var g = One(q); g.Group = name; mine.Add(g); r.Grouped.Add(g); } }, true, at, 40); }
        }, true, at, 20);
    }

    private static void Table(Reading r)
    {
        var a = r.A; var f = r.F; var s = r.Stage;
        a.Num(s, "StageType", n =>
        {
            if (r.Type >= 0) return; r.Type = (int)n; if (r.Type != 2) return;
            a.List(s, "LeagueTable", rows => { r.TableIn = true; f.Table.Clear(); foreach (var row in rows) f.Table.Add(CompSite.Row(a, row)); }, most: 64);
            a.List(s, "LeagueTableColorGroups", rows => { f.Zones.Clear(); foreach (var row in rows) { var z = new CompZone(); f.Zones.Add(z); a.Num(row, "LeagueTableColorGroupId", v => z.Id = (int)v); a.Text(row, "ShortName", x => z.Name = x); } }, false, most: 12);
        });
    }

    // The five lists of FM's own block for cups (its playerStatTypes)
    private static readonly (int Type, string Title)[] Stats = { (2, "Goals"), (5, "Assists"), (27, "Average rating"), (12, "Player of the match"), (20, "Clean sheets") };
    private static void Players(Reading r, Func<(string, TypedValue)[], ClubAsk.Place> place)
    {
        var a = r.A;
        foreach (var (type, title) in Stats)
        {
            var l = new CompList { Title = title }; r.F.Players.Add(l); var at = place(new[] { ("type", TypedValue.Create(type)), ("stage", TypedValue.Create(-1)) }); a.Text(r.Comp, "PlayerStats.StatValueHeaderLong", x => { if (x != "") l.Title = x; }, false, at);
            a.List(r.Comp, "PlayerStats.Players", rows => { l.In = true; l.Rows.Clear(); foreach (var row in rows) { var q = new CompLead(); l.Rows.Add(q); a.Named(row, "Player", q.Who, 0, true, at); a.Text(row, "StatValue", x => q.Value = x, true, at); } }, true, at, 3);
        }
    }

    // ---- on the screen ---------------------------------------------------------------------------------------------------------------------------------------------

    private static void Whole(Reading r)
    {
        var f = r.F; f.Settled = r.Final; f.Stories.Clear(); if (r.Second.Is) f.Stories.Add(r.Second); f.Stories.AddRange(r.Rest); f.Games.Clear(); f.Games.AddRange(r.Grouped.Count > 0 ? r.Grouped : r.Plain); PressRule.Raise(f, _kept == null || f.Score == "");
        if (!f.Us.Is && r.Ours == null) return; f.Next = BreakRule.Next(r.Ahead, f.Day, f.Us.Name);
        // the next opponent's colours, asked once it is known who that is
        if (f.Next is { Opp: { Is: true, Ref: { } } opp } && opp.Name != r.NextOf) { r.NextOf = opp.Name; f.Then.Team = opp; f.Then.One = f.Then.Two = null; if (Fm.AsTyped(opp.Ref as Il2CppSystem.Object) is { } t) { r.A.Ask(t, "KitHome.BackgroundColour", v => f.Then.One = ClubAsk.Colour(v), false); r.A.Ask(t, "KitHome.ForegroundColour", v => f.Then.Two = ClubAsk.Colour(v), false); } }
    }

    private static void Show(Page p, PressFacts f) { p.DrawnAt = Time.realtimeSinceStartup; f.Shut = _shut; p.View.Show(PageScale.Shrink(PressPlan.Build(f, p.W, p.H), p.Small).Zoom(p.K)); }

    // What is there before FM has answered: the page as it last stood after this match, else its panels with the match in them
    private static void Frame(Page p)
    {
        p.Framed = true; if (Stands && _known.Cup == p.Cup) { Show(p, _known); return; }
        var f = new PressFacts { Cup = p.Cup == true }; if (_kept is { } k) { f.Home = k.Stage.Home; f.Away = k.Stage.Away; f.Score = k.Score; f.Comp = k.Stage.League; } Show(p, f);
    }

    private static void Paint(Page p, float now)
    {
        var r = _r; float since = now - p.From;
        if (r is { F.Cup: false, Type: >= 0 and not 2 }) { Leave($"stage of kind {r.Type}, not a table"); return; }
        if (!p.Framed && !p.View.Busy) Frame(p);
        string gone = r == null ? "between two readings" : Lacks(p, r, now); bool some = gone == "";
        if (!p.Shown && !some && since > (p.Old || p.Early > 0 || r != null && !r.A.AllIn && r.Quiet(now) < PressRule.Still ? 2 * GiveUp : GiveUp)) { Leave($"not enough came{(p.Old && r?.Swapped != true ? ", FM kept to the match before" : "")}: {gone} (not answered: {r?.A.Missing ?? "nothing asked"})"); return; }
        if (some && PressRule.OfToday(r.F, r.Quiet(now)) != true) some = false;                                 // never the match before
        if (r is { Final: true, On: false } && (!Stands || now - r.FinalAt > 0.6f))                              // it stands as it was until all is in again, with what isn't waited for
        {
            bool stood = Stands && p.Shown; r.On = true; if (stood) { Whole(r); string was = PressRule.Says(_known), be = PressRule.Says(r.F); if (was == be && p.Built >= 0) p.Built = r.A.Version; else Note($"read again: {PressRule.Changed(_known, r.F)}"); }
        }
        bool early = Stands; if (early && p.Shown && p.Built < 0 && !p.View.Busy) { p.Built = 0; Show(p, _known); }      // another size, or results no longer to be pressed, with no reading to draw from
        if (some && !early && (r.Final || since > FirstAt) && p.Built != r.A.Version && !p.View.Busy && (p.Built < 0 || now - p.DrawnAt >= Pause)) { p.Built = r.A.Version; Whole(r); Show(p, r.F); }
        bool done = p.View.Pump(p.Shown ? 1.5 : 8);
        if (done && !p.Shown && p.Built >= 0) { p.Shown = true; _faults = 0; Note($"shown {since * 1000:0} ms after FM's, {p.W:0} x {p.H:0} times {p.K * p.Small:0.00}, {p.View.Made} elements{(r is { Final: true } ? "" : " (still open: " + r?.A.Missing + ")")}"); }
        if (p.Shown && !p.Told && r is { Final: true } && !Stands && now - r.From > 2.5f) Tell(p, r);         // r is null between two readings
    }

    // For the log, once: what FM answered of what no run has seen yet
    private static void Tell(Page p, Reading r)
    {
        p.Told = true; var f = r.F; var all = f.Games.SelectMany(g => g.HomeBy.Concat(g.AwayBy)).ToList();
        Note($"FM says: {(f.Cup ? "a cup's page" : "a league's page")}, what was known at full time {(_kept != null ? "there" : "not there")}; report of {f.Lead.Body.Length} letters, kind \"{f.Lead.Tag}\"; {f.Stories.Count} other stories, {f.Stories.Count(s => s.S.Face.Is)} with a face, {f.Stories.Count(s => !double.IsNaN(s.One))} with a score; {r.Plain.Count} matches today and {r.Grouped.Count} in groups, {f.Games.Count(g => !g.Played)} of them still to come (FM's IsFutureMatch: {f.Games.Count(g => g.Ahead == true)} yes, {f.Games.Count(g => g.Ahead == false)} no, {f.Games.Count(g => g.Ahead == true == g.Played)} not as ours), {all.Count} events of the kinds {string.Join(" ", all.Select(e => e.Kind).Distinct().OrderBy(x => x))}; {f.Table.Count} in the table, {f.Zones.Count} zones, {f.Players.Sum(l => l.Rows.Count)} players; next match {(f.Next != null ? "known" : "not known")}, their colours {(f.Then.One != null ? "known" : "not known")}");
        Note($"FM's buttons: report {(Lead(p) != null ? "there" : "not found")}, {f.Stories.Count(s => s.Is && Story(p, s) != null)} of {f.Stories.Count} stories, {f.Games.Count(g => Game(p, g) != null)} of {f.Games.Count} matches ({News(p).Count} rows of news and {p.Panel.Query<VisualElement>("ResultLink", (string)null).ToList().Count} results made; {f.Games.Count(g => g.Result.Raw?.IndexOf('\x02') >= 0)} scores with a link), headings {string.Join(" ", new[] { "news", "games", f.Cup ? "players" : "table" }.Select(k => k + (Heading(p, k) != null ? " yes" : " no")))}");
        if (r.A.Missing is { Length: > 0 } gone && gone != "none") Note("without an answer: " + gone);
    }

    // ---- what is pressed -------------------------------------------------------------------------------------------------------------------------------------------------

    private static void Clicked(Page p, string what)
    {
        try
        {
            if (_p != p) return; int at = what.IndexOf(':'); string head = at < 0 ? what : what[..at], arg = at < 0 ? "" : what[(at + 1)..]; var f = Stands ? _known : _r?.F; if (f == null) return; int.TryParse(arg, out int i);
            if (head == "story" && i < f.Stories.Count) p.Want = new Wanted { Story = f.Stories[i], What = "story " + i }; else if (head == "game" && i < f.Games.Count) { float now = Time.realtimeSinceStartup; if (p.Want is { Game: not null } || now - _cameAt < 0.3f) return;       /* the link has opened it already */ p.Want = new Wanted { Game = f.Games[i], What = "match " + i, Came = _came, At = now, Next = now + 0.6f }; }
            else { var b = head switch { "lead" => Lead(p) ?? Heading(p, "news"), "all" => Heading(p, arg), _ => null }; if (b == null) { Note($"FM's button for {head} {arg} not found"); return; } b.Submit(); return; }
            Seek(p);
        }
        catch (Exception e) { Leave($"{what}: {Hover.FirstLine(e.Message)}"); }
    }

    // FM makes only those rows of a list that are in its view: one it has not is brought there first, over the next frames. Where it never comes, FM's page of all opens
    private sealed class Wanted { public PressStory Story; public PressGame Game; public string What = ""; public int Tries, Came, Step; public float At, Next; public VisualElement Own; public void End() { try { Own?.RemoveFromHierarchy(); } catch { } Own = null; } }
    private static void Seek(Page p)
    {
        if (p.Want is not { } w) return;
        if (w.Game != null) { Open(p, w, Time.realtimeSinceStartup); if (p.Want == null) w.End(); return; }
        if (Story(p, w.Story) is { } b && Pressed(b)) { p.Want = null; if (_told++ < 4) Note($"{w.What} pressed after {w.Tries} looks"); return; }
        if (w.Tries++ == 0)
        {
            int at = _r?.Rest.FindIndex(q => q.S.Title == w.Story.S.Title) ?? -1; if (at < 0 && Stands) at = _known.Stories.FindIndex(q => q.S.Title == w.Story.S.Title);
            if (at >= 0) foreach (string name in new[] { "StoriesList", "StoriesListLarge", "StoriesListSmall" }) try { p.Panel.Q(name, (string)null)?.TryCast<StreamedListView>()?.ListElement?.ScrollTo(at); } catch { }
        }
        if (w.Tries < 15) return;
        p.Want = null; var all = Heading(p, "news"); Note($"FM's button for {w.What} not found{(all == null ? "" : ": its page of all opened")}"); all?.Submit();
    }
    private static int _told;
    private static bool Pressed(SIButton b) { b.Submit(); return true; }

    // A result. Its score on our page is a link of FM's own, as the clubs' names are, and opens the match by itself where it is hit. A press beside the figures, or one that
    // nothing came of, is made on that link by its number: FM's frame round it (ResultLink) only presses the link the mouse is over, so in 0.43.0 pressing the frame did nothing.
    // Then on the link in FM's own row. Where nothing opens after that the results are no longer shown as something to press
    private static int _came; private static float _cameAt = -9f; private static bool _shut;
    internal static void Came() { _came++; _cameAt = Time.realtimeSinceStartup; }
    private static void Open(Page p, Wanted w, float now)
    {
        if (w.Came != _came) { p.Want = null; if (_told++ < 8) Note($"{w.What} opened by {(w.Step == 0 ? "its link" : w.Step == 1 ? "its link's number" : "the link in FM's row")}, {(now - w.At) * 1000:0} ms after the press"); return; }
        if (now < w.Next) return;
        switch (w.Step++)
        {
            case 0:
                w.Next = now + 1f; if (w.Game.Result.Raw is not { } raw || raw.IndexOf('\x02') < 0) { w.Next = now; return; }
                w.Own = KeyFindings.NameLink(p.Host, raw, "", 10, Color.clear); w.Own.style.position = Position.Absolute; w.Own.style.opacity = 0; w.Own.pickingMode = PickingMode.Ignore; Invoke(w.Own, w.What); return;
            case 1:
                w.Next = now + 1f; Invoke(Game(p, w.Game)?.Q((string)null, "sitext") ?? Text(Game(p, w.Game), 0), w.What + " in FM's row"); return;
            default:
                p.Want = null; w.End(); _shut = true; p.Built = -1; Note($"{w.What}: FM opened nothing, results are shown without a press from here on"); return;
        }
    }
    private static VisualElement Text(VisualElement e, int depth)
    {
        if (e == null || depth > 6) return null; if (e.TryCast<SIText>() != null) return e; for (int i = 0; i < e.hierarchy.childCount; i++) if (Text(e.hierarchy[i], depth + 1) is { } t) return t; return null;
    }
    private static void Invoke(VisualElement e, string what)
    {
        if (e?.TryCast<SIText>() is not { } t) { Note($"{what}: no text to press"); return; }
        int n = t.EmbeddedLinkCount; if (_told++ < 8) Note($"{what}: {n} links, the first {(n > 0 && t.IsValidLink(0) ? "good" : "not good")}, {(n > 0 && t.LinkHasActions(0) ? "with" : "without")} something to do"); if (n > 0) t.InvokeLink(0);
    }

    private static SIButton Lead(Page p) => p.Panel.Q("HeadlineRemapper", (string)null)?.Q((string)null, "news-button")?.TryCast<SIButton>();
    private static SIButton Story(Page p, PressStory s) => s.Is ? News(p).FirstOrDefault(b => OppReport.Says(b, s.S.Title, 0)) : null;
    // every story FM has a row for. Asked for by class: they stand deeper in the page than a walk from its top went (0.25.0 found none of twelve)
    private static List<SIButton> News(Page p)
    {
        var l = new List<SIButton>(); var all = p.Panel.Query<VisualElement>((string)null, "news-button").ToList(); for (int i = 0; i < all.Count; i++) if (all[i].TryCast<SIButton>() is { } b) l.Add(b); return l;
    }
    // the heading of a block: the first button standing directly in it
    private static SIButton Heading(Page p, string which)
    {
        VisualElement e = which switch { "games" => p.Panel.Q("Fixtures", (string)null), "table" => p.Panel.Q("LeagueTable", (string)null), "players" => p.Panel.Q("PlayerStats", (string)null), _ => p.Panel.Q("HeadlineRemapper", (string)null) };
        for (int up = 0; e != null && up < 5; up++, e = e.hierarchy.parent) for (int i = 0; i < e.hierarchy.childCount; i++) if (e.hierarchy[i].TryCast<SIButton>() is { } b) return b; return null;
    }
    // a match's: its score, in the row that names both sides. No button but a link of FM's; a match still to come has none
    private static NavigatableVisualElement Game(Page p, PressGame g)
    {
        var all = p.Panel.Q("Fixtures", (string)null)?.Query<VisualElement>("Horizontal", (string)null).ToList(); if (all == null) return null;
        for (int i = 0; i < all.Count; i++) if (Says(all[i], g.Home) && Says(all[i], g.Away)) return all[i].Q("ResultLink", (string)null)?.TryCast<NavigatableVisualElement>(); return null;
        static bool Says(VisualElement e, Named n) => n.Is && (OppReport.Says(e, n.Name, 0) || n.Brief != "" && OppReport.Says(e, n.Brief, 0));
    }
}
