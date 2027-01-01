using System;
using System.Collections.Generic;
using System.Linq;
using SI.Core;
using UnityEngine;

namespace Outlier;

// 0.49: what FM says for the Training pages (TrainingFacts), in parts that are read on their own: the tactic, a month's weeks, the sessions there are to choose from, the week's
// schedules, the advice for a week, the players, each player's progress, one player's detail, the mentoring groups, the intensities and the coaches. A part is asked for when a page
// that shows it is open (Want), once more after a Continue, and once more after a press changed it (Again): FM works an answer out once for as long as an ask is open, so a part that
// has been read is let go, and read anew with new asks. The first time a page fills as FM answers; later the old stands until all of the new is there.
internal static partial class TrainingRead
{
    private sealed class Part
    {
        public string Key = ""; public ClubAsk A; public Action Put; public Func<bool> More, Waits;      // More: what is asked once the first of it is in; true: something was
        // Waits: something of it that FM gives late, and isn't waited for as a rule, is plainly still to come
        public float At, Cap = TrainingRead.Cap; public bool Live; public int Seen = -1, Asked;
    }

    internal static TrainFacts F = new();
    internal static int Version;
    private static readonly Dictionary<string, Part> Open = new();
    private static readonly Dictionary<string, float> ReadAt = new();
    private static readonly HashSet<string> Old = new();
    private static readonly string[] Week = { "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday" };
    private const float Cap = 7f, Shorter = 2.5f;
    private static int _notes; private static void Note(string s) { if (_notes++ < 40) Out.Line("training: " + s); }

    internal static void NewSave() { End(); F = new(); ReadAt.Clear(); Old.Clear(); TrainingPeople.ClubHuman = TrainingPeople.ClubJudge = null; _judgeAt = -1; _scales = false; Version++; }
    // A month that has been read is listened to for a while: who a match is against comes when FM has fetched that club, after all the rest, and what came after the end was lost (0.49.0:
    // at the first opening after a load only the next match was there)
    private static readonly List<(Part P, float Until)> Late = new(); private const float LateFor = 8f, LateWait = 2f; private static int _lates;
    internal static bool Hears => Late.Count > 0;
    private static void Hush(string key = null) { for (int i = Late.Count - 1; i >= 0; i--) if (key == null || Late[i].P.Key == key) { Late[i].P.A.End(); Late.RemoveAt(i); } }
    private static void Hear(float now, long until)
    {
        for (int i = Late.Count - 1; i >= 0; i--)
        {
            var (p, end) = Late[i]; if (now > end || TrainingWrite.Sending) { p.A.End(); Late.RemoveAt(i); continue; } if (!p.A.Empty) p.A.Pump(until); if (p.A.Version == p.Seen) continue;
            if (_lates++ < 3) Note($"more of {p.Key} came {(now - ReadAt[p.Key]) * 1000:0} ms after it was read"); p.Seen = p.A.Version; p.Put?.Invoke(); Version++;
        }
    }

    internal static void End() { Hush(); _later.Clear(); _watch?.End(); _watch = null; _watched = null; foreach (var p in Open.Values) p.A.End(); Open.Clear(); }
    internal static void Stale() { foreach (string k in ReadAt.Keys) Old.Add(k); foreach (string k in Open.Keys) Old.Add(k); _judgeAt = -1; }
    internal static bool In(string key) => ReadAt.ContainsKey(key);
    internal static float When(string key) => ReadAt.TryGetValue(key, out float t) ? t : -1f;
    internal static bool IsOld(string key) => Old.Contains(key);
    internal static bool Busy => Open.Count > 0;
    internal static bool Reading(string key) => Open.ContainsKey(key);

    // Read anew: what FM said before is of before the press
    internal static void Again(string key) { Hush(key); if (Open.Remove(key, out var p)) p.A.End(); Old.Add(key); }

    private static ClubAsk.Place At(params (string Name, TypedValue Value)[] more) => ClubAsk.PlaceOf(ClubOurs.Club, ClubOurs.Team, null, null, null, more.Append(("judge", Judge)).Append(("numberofplayers", TypedValue.Create(3))).ToArray());
    internal static ClubAsk.Place Place() => At();
    private static TypedValue Judge => TrainingPeople.ClubJudge as TypedValue;
    private static TypedValue Human => ClubOurs.Human;
    private static TypedValue Team => ClubOurs.Team;
    private const string Cal = "TrainingCalendar.", Tt = "TeamTraining.";

    // Who judges the players for you: FM's assistant or best coach. Asked for once and waited for a moment, as half of what is said about a player needs it by name
    private static float _judgeAt = -1;
    internal static bool Ready(float now)
    {
        if (Human == null || Team == null) return false;
        TrainingPeople.ClubHuman = Human; F.Team = F.Tactic.Team = Team;
        if (_judgeAt < 0) { _judgeAt = now; Fm.Once("game.GameCurrentManagerClubTeam.AssistantManagerOrBestCoach", v => { if (v?.Get() != null) { TrainingPeople.ClubJudge = Fm.Rewrap(v); Version++; } }); }
        return TrainingPeople.ClubJudge != null || now - _judgeAt > 0.8f;
    }

    internal static void Want(string key, float now)
    {
        if (Open.ContainsKey(key) || In(key) && !Old.Contains(key) || !Ready(now)) return;
        Hush(key); var p = new Part { Key = key, At = now, Live = !In(key), A = new ClubAsk("training " + key.Split(':')[0]) { Stays = true } }; string of = key.Contains(':') ? key.Substring(key.IndexOf(':') + 1) : "";
        Old.Remove(key); if (!Make(p, key.Split(':')[0], of)) return;
        Open[key] = p; if (p.Live) p.Put?.Invoke();
    }

    private static bool Make(Part p, string what, string of)
    {
        switch (what)
        {
            case "tactic": Tactic(p); return true;
            case "months": Months(p); return true;
            case "month": if (!int.TryParse(of, out int m)) return false; return Month(p, m);
            case "kinds": Kinds(p); return true;
            case "plans": return Plans(p, of);
            case "advice": return Advice(p, of);
            case "best": Best(p); return true;
            case "men": Men(p); return true;
            case "report": return Report(p, of);
            case "detail": return Detail(p, of);
            case "traits": return Traits(p, of);
            case "groups": Groups(p); return true;
            case "kin": AllKin(p); return true;
            case "sway": return Sways(p, of);
            case "pull": return Pulls(p);
            case "levels": Levels(p); return true;
            case "coaches": Coaches(p); return true;
        }
        return false;
    }

    // What is open, a frame's worth of it
    internal static void Step(float now, long until)
    {
        Hear(now, until); if (Open.Count == 0) return;
        foreach (var p in Open.Values.ToArray())
        {
            if (!p.A.Empty) p.A.Pump(until);
            if (p.Live && p.A.Version != p.Seen) { p.Seen = p.A.Version; p.Put?.Invoke(); Version++; }
            if (!p.A.Settled(now, p.A.Version > 0 && now - p.At > Shorter, p.Cap)) continue;
            if (p.More != null) { var more = p.More; p.More = null; if (more()) continue; }
            if (p.Waits != null && now - p.At < LateWait && p.Waits()) continue;
            p.Put?.Invoke(); if (p.Key.StartsWith("month:") || p.Cap < Cap) { Hush(p.Key); p.Seen = p.A.Version; Late.Add((p, now + LateFor)); } else p.A.End(); Open.Remove(p.Key); bool first = !In(p.Key); ReadAt[p.Key] = now; Version++;
            if (first && Said.Add(p.Key.Split(':')[0])) Note($"{p.Key.Split(':')[0]} read in {(now - p.At) * 1000:0} ms, {p.A.Count} asks{(p.A.AllIn ? "" : ", unanswered: " + p.A.Missing)}");
        }
    }
    private static readonly HashSet<string> Said = new();

    // ---- the tactic ----------------------------------------------------------------------------------------------------------------------------------------------------

    private static void Score(ClubAsk a, TypedValue from, string path, TrainScore s, ClubAsk.Place at = null)
    {
        double lo = double.NaN, hi = double.NaN; bool? range = null;
        void Set() { s.Hi = double.IsNaN(hi) ? lo : hi; s.Lo = range == false || double.IsNaN(lo) ? s.Hi : lo; if (range == false && !double.IsNaN(lo) && double.IsNaN(hi)) s.Hi = lo; }
        a.Num(from, path + ".MinValue", v => { lo = Ten(v); Set(); }, true, at); a.Num(from, path + ".MaxValue", v => { hi = Ten(v); Set(); }, true, at);
        a.Ask(from, path + ".UsesRange", v => { range = ClubAsk.Yes(v); Set(); }, false, at); a.Num(from, path + ".RecentChange", v => s.Move = v, false, at);
    }
    // FM's scale for these isn't known for sure before it is seen: ten or a hundred. A figure over ten can only be of a hundred
    private static bool _hundred; private static double Ten(double v) { if (v > 10.01) _hundred = true; return _hundred ? v / 10 : v; }

    private static void Tactic(Part p)
    {
        // FM says nothing of a tactic that isn't asked for by one side of the ball and by the team that wants to know (0.49.0's first run: "Reading your tactic" stayed)
        var a = p.A; a.At = ClubAsk.PlaceOf(ClubOurs.Club, Team, null, true, null, ("boolean", TypedValue.Create(true)), ("teamrequestingreport", Team)); const string e = "Tactic.TacticalEffectiveness."; var t = new TrainTactic { Team = Team }; var raw = new List<string>();
        a.Text(Team, "Tactic.Name", s => t.Name = s);
        foreach (var (path, s) in TrainingRule.Scores.Zip(new[] { t.Overall, t.Understanding, t.Ability, t.BuyIn, t.Match })) Score(a, Team, e + path, s);
        foreach (var x in t.Areas)
        {
            Score(a, Team, e + TrainingRule.AreaNow(x.Key), x.Now);
            if (raw.Count == 0) { raw.Add(""); a.Ask(Team, e + TrainingRule.AreaNow(x.Key), v => { if (!_scales) { _scales = true; Note($"FM's score of {x.Key}: {Short(Fm.Describe(v))}"); } }, false); }
        }
        p.Put = () => { foreach (var x in t.Areas) if (F.Tactic.Areas.Find(q => q.Key == x.Key) is { } was) { x.Type = was.Type; x.Name = was.Name; x.Then = was.Then; } t.Then = F.Tactic.Then; F.Tactic = t; Names(); };
    }
    private static bool _scales; internal static string Short(string s) => s.Length > 260 ? s.Substring(0, 260) + "\u2026" : s;
    private static void Names() { if (F.Kinds.Count > 0) TrainingRule.Match(F.Tactic.Areas, F.Kinds.SelectMany(k => k.All)); }

    // ---- the calendar --------------------------------------------------------------------------------------------------------------------------------------------------

    // FM's own row of a month is kept: that is what FM wants beside an ask for the month's weeks. With the number alone FM's data side stops for good
    private static void Months(Part p)
    {
        var a = p.A; a.At = At(); var all = new List<(string Name, int No)>(); var row = new Dictionary<int, TypedValue>(); int today = -1;
        a.List(Human, Cal + "MonthsDropdown", rows => { all.Clear(); row.Clear(); for (int i = 0; i < rows.Count; i++) { int k = i; all.Add(("", i)); a.Text(rows[i], "DisplayValue", s => all[k] = (s, all[k].No)); a.Num(rows[i], "PropertyValue", n => { all[k] = (all[k].Name, (int)n); row[(int)n] = rows[k]; }); } }, most: 40);
        a.Num(Human, Cal + "TodayMonthIndex", n => today = (int)n);
        p.Put = () => { F.Months = all.ToList(); F.ThisMonth = today; F.MonthRows.Clear(); foreach (var (no, of) in row) F.MonthRows[no] = of; };
    }

    private sealed class Cald { public List<TrainWeek> Weeks = new(); public List<TrainDay> Days = new(); public Dictionary<string, TypedValue> Named = new(); }

    // A month's weeks. The month with today in it goes on into the next one: the page shows five weeks from today's on
    private static bool Month(Part p, int m)
    {
        if (!F.MonthRows.ContainsKey(m)) return false;
        var a = p.A; a.At = At(); bool now = m == F.ThisMonth; var months = new List<Cald>();
        foreach (int k in now && F.MonthRows.ContainsKey(m + 1) ? new[] { m, m + 1 } : new[] { m })
        {
            var c = new Cald(); months.Add(c); var at = At(("monthindex", (TypedValue)F.MonthRows[k]));
            a.List(Human, Cal + "MonthEvents", rows => { c.Days.Clear(); foreach (var r in rows) c.Days.Add(Base(a, r)); }, true, at, 50);
            a.List(Human, Cal + "TrainingScheduleWeeks", rows =>
            {
                c.Weeks.Clear(); foreach (var r in rows) { var w = new TrainWeek { Src = r }; c.Weeks.Add(w); a.Ask(r, "WeekStartDate", v => { w.When = Fm.Rewrap(v); w.Start = TransferPlan.DateOf(v.AsString() ?? ""); }); }
            }, true, at, 8);
        }
        List<TrainWeek> all = new(); bool named = false;
        p.More = () =>
        {
            all = Weeks(months);
            if (all.Count == 0 && !named && months.Any(c => c.Weeks.Count > 0))
            {
                // the days don't fill the weeks: each week's own days then, by their names
                named = true; Note($"month {m}: {string.Join(", ", months.Select(c => $"{c.Weeks.Count} weeks, {c.Days.Count} days"))}: the days are asked for by name");
                foreach (var w in months.SelectMany(c => c.Weeks)) { w.Days = Enumerable.Range(0, 7).Select(_ => new TrainDay()).ToArray(); for (int i = 0; i < 7; i++) { int k = i; a.Ask((TypedValue)w.Src, Week[i], v => { if (v.Get() != null) w.Days[k] = Base(a, Fm.Rewrap(v)); }); } }
                p.More = () => { all = Mine(months); return Fill(a, all, now); }; return true;
            }
            return Fill(a, all, now);
        };
        p.Waits = () => all.Any(w => w.Days.Any(d => d.Slots.Any(TrainingRule.Awaited)));
        p.Put = () => { if (all.Count == 0 && !p.A.AllIn) return; if (Sel >= 0 && Sel != m) return; F.Weeks = all; F.WeeksIn = true; _month = m; };
        List<TrainWeek> Weeks(List<Cald> l) => l.Aggregate(new List<TrainWeek>(), (x, c) => TrainingRule.Join(x, TrainingRule.Pair(c.Weeks.ToList(), c.Days)));
        List<TrainWeek> Mine(List<Cald> l) => l.Aggregate(new List<TrainWeek>(), (x, c) => TrainingRule.Join(x, c.Weeks.Where(w => w.Days.Length == 7 && w.Days[0].Date.Year > 0).ToList()));
        return true;
    }
    internal static int Sel = -1; private static int _month = -1; internal static int ShownMonth => _month;

    private static TrainDay Base(ClubAsk a, TypedValue r)
    {
        var d = new TrainDay { Src = r };
        a.Ask(r, "Date", v => { d.When = Fm.Rewrap(v); d.Date = TransferPlan.DateOf(v.AsString() ?? ""); }); a.Ask(r, "IsCurrentDay", v => d.Today = ClubAsk.Yes(v)); a.Ask(r, "HasDayPassed", v => d.Past = ClubAsk.Yes(v)); return d;
    }

    // The rest of the weeks that are shown
    private static bool Fill(ClubAsk a, List<TrainWeek> all, bool now)
    {
        foreach (var w in TrainingRule.Shown(all, now))
        {
            var r = (TypedValue)w.Src; var on = At(("date", w.When as TypedValue)); var copy = (TypedValue)w.When;
            a.Text(r, "TrainingScheduleName", s => w.Name = s); a.Ask(r, "ScheduleCategory", v => { w.CategoryValue = Fm.Rewrap(v); }); a.Text(r, "ScheduleCategoryDisplayName", s => w.Category = s); a.Ask(r, "ScheduleIndex", v => w.IndexValue = Fm.Rewrap(v), false);
            a.Ask(r, "CanEditTrainingSchedule", v => w.Edit = ClubAsk.Yes(v)); a.Ask(r, "CanResetTrainingSchedule", v => w.Reset = ClubAsk.Yes(v), false); a.Num(r, "TrainingIntensitiesAverage", n => w.Intensity = n);          // of a hundred, as FM's own bar for it
            a.Ask(Human, Cal + "CanPasteTrainingWeek", v => w.Paste = ClubAsk.Yes(v), false, on); Effects(a, r, w.Effects);
            foreach (var d in w.Days) Day(a, d);
            // the days of the month's own list say no intensity: the week's, by their names, do
            for (int i = 0; i < Week.Length && i < w.Days.Length; i++) { var d = w.Days[i]; string day = Week[i]; a.Num(r, day + ".TrainingIntensitiesAverage", n => { if (_loads++ < 7) Note($"intensity of a {day}: {n:0.##} by its week, {d.Intensity:0.##} on its own"); if (n > 0) d.Intensity = n; }, false); }
        }
        return true;
    }
    private static int _loads; private static bool _rows;
    private static double Hundred(double n) => n <= 1.0001 && n > 0 ? n * 100 : n;

    private static void Effects(ClubAsk a, TypedValue from, List<TrainEffect> into, bool counts = true) => a.List(from, "ScheduleImpactList", rows =>
    {
        into.Clear(); foreach (var r in rows) { var e = new TrainEffect(); into.Add(e); a.Text(r, "Name", s => e.Name = s, counts); a.Num(r, "ScheduleImpactValueNegative", n => e.Bad = n, counts); a.Num(r, "ScheduleImpactValuePositive", n => e.Good = n, counts); }
    }, counts, null, 10);

    private static void Day(ClubAsk a, TrainDay d)
    {
        if (d.Src is not TypedValue r) return; a.Num(r, "TrainingIntensitiesAverage", n => { if (n > 0 || double.IsNaN(d.Intensity)) d.Intensity = n; });
        a.List(r, "Events", rows =>
        {
            var all = new List<TrainSlot>(); void Put() { var was = all.Where(s => s.Type >= 0 || s.Match || s.Name != "").ToList(); foreach (var s in was) if (s.Index > 2) s.Index = -1; d.Slots = TrainingRule.Places(was.Select(Copy).ToList()); d.In = true; }
            if (rows.Count == 0) { d.In = true; return; }
            foreach (var one in rows)
            {
                var s = new TrainSlot(); all.Add(s);
                a.Ask(one, "SessionIndex", v => { double n = ClubAsk.Number(v); if (double.IsNaN(n)) return; s.Index = (int)n; s.No = Fm.Rewrap(v); Put(); }); a.Ask(one, "SessionType", v => { double n = ClubAsk.Number(v); if (double.IsNaN(n)) return; s.Type = (int)n; s.Of = Fm.Rewrap(v); Put(); });
                a.Text(one, "SessionName", x => { s.Name = x; Put(); }); a.Text(one, "SessionCategory", x => { s.Category = x; Put(); }, false); a.Ask(one, "CanEdit", v => { s.Edit = ClubAsk.Yes(v); s.EditIn = true; Put(); });
                a.Named(one, "TeamOpponent", s.Opp, 0, false, null, opp =>
                {
                    Put(); a.Text(opp, "AbbreviatedName", x => { s.OppBrief = x; Put(); }, false); a.Named(one, "Competition", s.Comp, 2, false); a.Text(one, "Competition.ShortName", x => { s.CompBrief = x; Put(); }, false);
                    a.Text(one, "MatchVenueShort", x => { s.Venue = x; Put(); }, false); a.Ask(one, "Competition.PrimaryColor", v => { s.Colour ??= ClubAsk.Colour(v); Put(); }, false); a.Ask(one, "Competition.SecondaryColor", v => { s.Colour = ClubAsk.Colour(v) ?? s.Colour; Put(); }, false);
                });
            }
        }, most: 6);
    }
    // (its place on the page is worked out anew at every answer, so what FM said stays as it was)
    private static TrainSlot Copy(TrainSlot s) => new() { Index = s.Index, Type = s.Match ? -1 : s.Type, Name = s.Name, Category = s.Category, Edit = s.Edit, EditIn = s.EditIn, No = s.No, Of = s.Of, Opp = s.Opp, Comp = s.Comp, Venue = s.Venue, CompBrief = s.CompBrief, OppBrief = s.OppBrief, Colour = s.Colour };

    // Every session there is, by FM's groups
    private static void Kinds(Part p)
    {
        var a = p.A; a.At = At(); var all = new List<TrainKind>();
        a.List(Human, Cal + "TrainingSessionCategoryOnlyDropdown", rows =>
        {
            all.Clear();
            foreach (var r in rows)
            {
                var k = new TrainKind(); all.Add(k); a.Text(r, "DisplayValue", s => k.Name = s);
                a.Ask(r, "PropertyValue", v =>
                {
                    k.Value = Fm.Rewrap(v);
                    a.List(Human, Cal + "TrainingSessionsForCategoryDropdown", ones => { k.All.Clear(); foreach (var one in ones) { var s = new TrainSession(); k.All.Add(s); a.Text(one, "DisplayValue", x => s.Name = x); a.Ask(one, "PropertyValue", x => { s.Value = Fm.Rewrap(x); s.Type = (int)Zero(ClubAsk.Number(x), -1); }); } k.In = true; }, true, At(("trainingsessioncategory", (TypedValue)k.Value)), 60);
                });
            }
        }, most: 12);
        p.Put = () => { F.Kinds = all.Select(k => new TrainKind { Name = k.Name, Value = k.Value, In = k.In, All = k.All.Where(s => s.Type >= 0 && s.Name != "" && TrainingRule.Offered(s.Type)).ToList() }).ToList(); Names(); };
    }
    private static double Zero(double v, double or) => double.IsNaN(v) ? or : v;

    private static TrainWeek WeekOf(string key) => F.Weeks.Find(w => w.Key == key);

    // The schedules FM offers for a week, by its groups
    private static bool Plans(Part p, string week)
    {
        if (WeekOf(week) is not { When: TypedValue date }) return false;
        var a = p.A; a.At = At(("date", date)); var all = new List<TrainPlans>();
        a.List(Human, Cal + "TrainingScheduleCategoryDropdown", rows =>
        {
            all.Clear();
            foreach (var r in rows)
            {
                var g = new TrainPlans(); all.Add(g); a.Text(r, "DisplayValue", s => g.Name = s);
                a.Ask(r, "PropertyValue", v =>
                {
                    g.Value = Fm.Rewrap(v);
                    a.List(Human, Cal + "TrainingSchedules", ones =>
                    {
                        g.All.Clear(); g.In = true;
                        foreach (var one in ones)
                        {
                            var x = new TrainPlan(); g.All.Add(x); a.Text(one, "DescriptionShort", s => { if (s != "") x.Name = s; }); a.Text(one, "Name", s => { if (x.Name == "") x.Name = s; }, false); a.Text(one, "Description", s => { x.About = s; }, false); a.Ask(one, "Recommended", q => x.Recommended = ClubAsk.Yes(q)); a.Ask(one, "IsCustomSchedule", q => x.Own = ClubAsk.Yes(q));
                            a.Ask(one, "EventData", q => x.Data = Fm.Rewrap(q)); Effects(a, one, x.Effects, false);
                        }
                    }, true, At(("date", date), ("trainingschedulecategory", r)), 150);      // one can have dozens of downloaded ones
                });
            }
        }, most: 14);
        p.Put = () => { F.Plans = all; PlansOf = week; }; return true;
    }
    internal static string PlansOf = "";

    // What FM projects for a week, and what it says could be better in it
    private static bool Advice(Part p, string week)
    {
        if (WeekOf(week) is not { When: TypedValue date }) return false;
        var a = p.A; a.At = At(("date", date)); var then = new TrainScore(); var areas = TrainingRule.Areas(); var all = new List<TrainAdvice>(); const string e = Cal + "ProjectedTacticalEffectiveness.";
        // what is projected is FM's summary of a tactic: the understanding is a score itself in it, and the areas stand beside it
        Score(a, Human, e + "TacticalUnderstanding", then); foreach (var x in areas) Score(a, Human, e + x.Key, x.Then);
        a.List(Human, Cal + "ProjectedTacticalUnderstandingAdvice", rows => { all.Clear(); foreach (var r in rows) { var x = new TrainAdvice(); all.Add(x); a.Words(r, "Text", s => x.Text = s); a.Ask(r, "IsPro", v => { x.Good = ClubAsk.Yes(v); x.KindIn = true; }); } }, most: 12);
        p.Put = () =>
        {
            F.Tactic.Then = then; foreach (var x in areas) if (F.Tactic.Areas.Find(q => q.Key == x.Key) is { } on) on.Then = x.Then;
            F.Advice = all.Where(x => x.Text != "").OrderBy(x => x.Good).ToList(); F.AdviceIn |= all.Count > 0 || a.AllIn; AdviceOf = week;
        };
        return true;
    }
    internal static string AdviceOf = "";

    private static void Best(Part p)
    {
        var a = p.A; a.At = At(("number", TypedValue.Create(5))); var best = new List<TrainMan>();
        a.List(Team, Tt + "TrainingBestRatings", rows =>
        {
            best.Clear();
            foreach (var r in rows) { var m = new TrainMan(); best.Add(m); a.Named(r, "TrainingPerson", m.P, 0, true, null, src => { m.Src = src; a.Num(src, "PlayerTraining.TrainingRating", n => m.Rating = Mark(n)); }); }
        }, most: 5);
        p.Put = () => { F.Best = best.Where(m => m.P.Is).ToList(); foreach (var m in F.Best) m.Id = Id(m); F.BestIn = true; };
    }
    // FM's training rating: ten or a hundred
    private static double Mark(double n) => n > 10.01 ? n / (n > 100 ? 100 : 10) : n;
    private static string Id(TrainMan m) => Id(m.P);

    // ---- the players -----------------------------------------------------------------------------------------------------------------------------------------------------

    private static void Stars(ClubAsk a, TypedValue src, TrainMan m)
    {
        var v = new[] { double.NaN, double.NaN, double.NaN, double.NaN }; void One(int i, string path) => a.Num(src, path, n => { v[i] = n; m.Now = RecruitRule.Sure(v[0], v[1]); m.Then = RecruitRule.Sure(v[2], v[3]); });
        One(0, "CurrentAbilityStarRange.MinValue"); One(1, "CurrentAbilityStarRange.MaxValue"); One(2, "PotentialAbilityStarRange.MinValue"); One(3, "PotentialAbilityStarRange.MaxValue");
    }

    private static void Men(Part p)
    {
        var a = p.A; a.At = At(("filterlistid", TypedValue.Create(0))); var all = new List<TrainMan>(); bool other = false;
        void Rows(List<TypedValue> rows)
        {
            if (rows.Count == 0 || all.Count > 0 && other) return; all.Clear();
            foreach (var r in rows) { var m = new TrainMan { Src = r }; all.Add(m); Man(a, r, m); }
        }
        a.List(Team, Tt + "TrainingSquad", rows => Rows(rows), most: 80);
        // FM's own page asks for the squad by its filter; only where the other list stays empty
        p.More = () => { if (all.Count > 0) return false; other = true; a.List(Team, Tt + "FilteredPlayers", Rows, most: 80); return true; };
        p.Put = () =>
        {
            var men = all.Where(m => m.P.Is).ToList();
            foreach (var m in men)
            {
                m.Id = Id(m); if (F.Men.Find(q => q.Id == m.Id) is not { } was || ReferenceEquals(was, m)) continue; if (!m.Nation.Is && was.Nation.Is) m.Nation = was.Nation;
                if (!m.ReportIn && was.ReportIn) { m.Changes = was.Changes; m.Line = was.Line; m.Summary = was.Summary; m.Report = was.Report; m.ReportIn = true; }
                if (!m.DetailIn && was.DetailIn) { m.Attrs = was.Attrs; m.Pros = was.Pros; m.Cons = was.Cons; m.Words = was.Words; m.Happiness = was.Happiness; m.Tells = was.Tells; m.Trait = was.Trait; m.Traits = was.Traits; m.Foot = was.Foot; m.FootCan = was.FootCan; m.OopOurs = was.OopOurs; m.DetailIn = true; }
                if (!m.OffersIn && was.OffersIn) { m.Offers = was.Offers; m.Drops = was.Drops; m.Stop = was.Stop; m.TraitsAct = was.TraitsAct; m.OffersIn = true; }
            }
            F.Men = men; F.MenIn |= men.Count > 0 || p.More == null && a.AllIn; Mentors();
        };
    }

    private static void Man(ClubAsk a, TypedValue r, TrainMan m)
    {
        a.Named(r, "", m.P); a.Named(r, "Nation", m.Nation, 3, false); a.Text(r, "FullContract.AgreedPlayingTime.DisplayValue", s => m.Status = s, false); a.Text(r, "PositionCombinedString", s => m.Position = s); a.Num(r, "Age", n => m.Age = n); a.Num(r, "Condition", n => m.Condition = n < 0 ? double.NaN : Hundred(n), false);          // under nought: injured, FM gives none
        a.Num(r, "InjuryRiskLevel", n => m.Injury = TrainingRule.Risk(n), false); Stars(a, r, m); const string t = "PlayerTraining.";
        a.Ask(r, "PlayerTraining", v => m.Training = Fm.Rewrap(v)); a.Num(r, t + "TrainingRating", n => m.Rating = Mark(n)); a.Text(r, t + "Workload.DisplayValue", s => m.Words = s, false); a.Text(r, t + "Workload", s => { if (m.Words == "" && !double.TryParse(s, out _)) m.Words = s; }, false);
        a.Text(r, t + "AdditionalFocus.IndividualTrainingType.Name", s => { m.Focus = s; m.FocusIn = true; }); a.Text(r, t + "TrainingPosition.NewPositionAndRole.DisplayValue", s => m.Role = s); a.Text(r, t + "OOPTraining.IndividualOOPTrainingRole.Name", s => m.Oop = s, false);
        a.List(r, t + "AdditionalFocus.IndividualTrainingType.ImportantAttributes", rows => { m.Trained.Clear(); foreach (var x in rows) Attribute(a, x, s => { if (s != "" && !m.Trained.Contains(s)) m.Trained.Add(s); }); }, false, most: 12);
        a.Text(r, t + "TrainingIntensityOrRest.IndividualTrainingIntensityRow.DisplayValue", s => { if (s != "") m.Intensity = s; }); a.Num(r, t + "TrainingIntensityOrRest.IndividualTrainingIntensity", n => m.LevelNo = (int)n); a.Ask(r, t + "TrainingIntensityOrRest.IndividualTrainingIntensityAutoSelected", v => m.Auto = ClubAsk.Yes(v));
        a.List(r, t + "RecentChanges", rows => { m.Recent.Clear(); m.RecentIn = true; foreach (var x in rows) m.Recent.Add(Change(a, x)); }, false, most: 6);
    }
    private static void Attribute(ClubAsk a, TypedValue x, Action<string> sink) { a.Text(x, "Name", sink, false); a.Text(x, "AttributeTypeInfo.Name", sink, false); a.Text(x, "DisplayValue", sink, false); }
    // (which way: FM gives a level of improvement or a change; under nought is down)
    private static TrainChange Change(ClubAsk a, TypedValue x, bool? up = null)
    {
        var c = new TrainChange { Up = up ?? true }; Attribute(a, x, s => { if (s != "") c.Name = s; }); a.Num(x, "PropertyValue", n => c.Value = n, false); a.Num(x, "AttributeValues.PropertyValue", n => c.Value = n, false);
        void Way(double n) { c.Level = n; if (up == null && n != 0) c.Up = n > 0; } a.Num(x, "ImprovementLevel", Way, false); a.Num(x, "AttributeValues.AttributeChangeValue", Way, false); return c;
    }

    // What FM's own drop-downs change while a page is open: heard for as long as it is
    private static ClubAsk _watch; private static List<TrainMan> _watched;
    // Something was chosen in one of FM's drop-downs (after 0.49.0: the old value stood there until the page was opened again, as FM says nothing to those who asked before): the
    // drop-down's own words at once, and all of it asked anew, a few times. The value from before the choice counts for nothing until the players are read anew or the page is closed
    private static readonly List<float> _anew = new(); private static readonly Dictionary<string, (string Was, float At)> _past = new();
    internal static void Picked(string own, string key, string words, float now)
    {
        if (own == TrainingPeople.Tells.Groups) { MentorWrite.Assistant(now); return; }
        if (F.Men.Find(m => key.StartsWith(m.Id + " ", StringComparison.Ordinal)) is not { } man) return; string which = "";
        void Put(string of, string was, Action<string> set) { which = of; if (words == was || words == "") return; _past[man.Id + of] = (was, now); set(words); Version++; }
        // a trait, the weaker foot, or something of FM's Actions menu, where the choice comes some time after the press
        if (own is TrainingPeople.Tells.Trait or TrainingPeople.Tells.Foot or TrainingPeople.Tells.Actions)
        {
            if (_picks++ < 12) Out.Line($"training: {own} pressed for a player"); _later.RemoveAll(x => x.Id == man.Id); bool menu = own == TrainingPeople.Tells.Actions;
            foreach (float by in menu ? new[] { 2f, 5f, 10f, 20f } : new[] { 0.4f, 1.5f, 4f, 10f }) _later.Add((now + by, man.Id)); return;
        }
        switch (own)
        {
            case TrainingPeople.Drop.Focus: Put("focus", man.Focus, s => man.Focus = s); break; case TrainingPeople.Drop.Role: Put("role", man.Role, s => man.Role = s); break;
            case TrainingPeople.Drop.Oop: Put("oop", man.Oop, s => man.Oop = s); break; case TrainingPeople.Drop.Intensity: Put("intensity", man.Intensity, s => man.Intensity = s); break; default: return;
        }
        if (_picks++ < 12) Out.Line($"training: chosen for {which}: {(words == "" ? "FM's drop-down says the same as before" : words)}"); _anew.Clear(); _anew.AddRange(new[] { now + 0.3f, now + 1f, now + 2.2f });
        if (which is "role" or "oop" or "focus") { if (which == "role" && man.OffersIn) TraitRule.Suggest(man.Offers, man); _roleAt = (man.Id, now); Anew(man.Id, now); }
    }
    // What hangs on a role or a focus is read again: which attributes are lit, the traits that suit, the progress FM reports for the role (0.57.0: they stayed those of the role before). A few
    // times, as FM takes a moment to have the new one
    private static void Anew(string id, float now) { _later.RemoveAll(x => x.Id == id); foreach (float by in new[] { 0.1f, 0.5f, 1.5f, 4f }) _later.Add((now + by, id)); foreach (string k in new[] { "detail:", "traits:", "report:" }) if (In(k + id)) Old.Add(k + id); }
    private static int _picks;
    // When a player's details are read again after such a press. FM's Actions can change what stands in the row too
    private static readonly List<(float At, string Id)> _later = new();
    internal static void Later(float now)
    {
        if (_later.Count == 0) return; int i = _later.FindIndex(x => now >= x.At); if (i < 0 || Reading("detail:" + _later[i].Id)) return; string id = _later[i].Id; _later.RemoveAt(i); Old.Add("detail:" + id); if (In("traits:" + id)) Old.Add("traits:" + id); if (In("report:" + id)) Old.Add("report:" + id); _watched = null;
    }
    private static bool Before(string which, string s)
    {
        if (!_past.TryGetValue(which, out var p) || p.Was != s) return false;
        if (Time.realtimeSinceStartup - p.At > 2f && _picks++ < 12) Out.Line($"training: FM still says {s}, two seconds after another was chosen"); return true;
    }
    internal static void Watch(bool on)
    {
        if (!on || Reading("men")) { _watch?.End(); _watch = null; _watched = null; _past.Clear(); _anew.Clear(); return; } if (_anew.Count > 0 && Time.realtimeSinceStartup >= _anew[0]) { _anew.RemoveAt(0); _watched = null; } if (ReferenceEquals(_watched, F.Men) || F.Men.Count == 0) { _watch?.Pump(Idle.ForPage(1)); return; }
        _watch?.End(); _watched = F.Men; var a = _watch = new ClubAsk("training watch") { Stays = true, At = At() };
        foreach (var m in F.Men)
        {
            if (m.Src is not TypedValue src) continue; const string t = "PlayerTraining.";
            void One(string of, string path, Func<string> was, Action<string> set) => a.Text(src, t + path, s => { if (s == "" || Before(m.Id + of, s)) return; bool same = s == was(); if (same && (of != "focus" || !_past.ContainsKey(m.Id + of))) return; if (!same) { set(s); Version++; if (of is "role" or "oop" && !_later.Exists(x => x.Id == m.Id) && In("detail:" + m.Id)) Anew(m.Id, Time.realtimeSinceStartup); } if (of == "focus") Trained(m, src); }, false);
            One("focus", "AdditionalFocus.IndividualTrainingType.Name", () => m.Focus, s => m.Focus = s); One("role", "TrainingPosition.NewPositionAndRole.DisplayValue", () => m.Role, s => m.Role = s); One("oop", "OOPTraining.IndividualOOPTrainingRole.Name", () => m.Oop, s => m.Oop = s); One("intensity", "TrainingIntensityOrRest.IndividualTrainingIntensityRow.DisplayValue", () => m.Intensity, s => m.Intensity = s);
        }
        void Trained(TrainMan m, TypedValue src) => a.List(src, "PlayerTraining.AdditionalFocus.IndividualTrainingType.ImportantAttributes", rows => { m.Trained.Clear(); foreach (var x in rows) Attribute(a, x, s => { if (s != "" && !m.Trained.Contains(s)) { m.Trained.Add(s); Version++; } }); }, false, most: 12);
    }

    private static TrainMan ManOf(string id) => F.Men.Find(m => m.Id == id);

    // FM's chart data (FM's numbers for them in its records): the points of one line, and how high a point is
    private const uint PointsOf = 0x76445354, HeightOf = 0x64456B54;
    private static int _drawn;
    private static TypedValue Held(TypedValue row, uint id) { try { return row.Get()?.TryCast<Record>() is { } rec && rec.ContainsKey(id) ? rec[id] : null; } catch { return null; } }
    private static List<TypedValue> Points(TypedValue row)
    {
        if (Held(row, PointsOf) is not { } v || Fm.AsList(v) is not { } l) return null;
        var o = new List<TypedValue>(); for (int i = 0, n = Math.Min(Fm.N(l), 80); i < n; i++) if (Fm.AsTyped(l[i]) is { } t) o.Add(t); return o;
    }
    private static double Height(TypedValue p) => Held(p, HeightOf) is { } v ? ClubAsk.Number(v) : ClubAsk.Number(p);

    // How a player has come on: FM's progress report, for the role FM trains him in
    private static bool Report(Part p, string id)
    {
        if (ManOf(id) is not { Src: TypedValue src } was) return false; var a = p.A; a.At = At(); var changes = new List<TrainChange>(); var line = new List<(double X, double Y)?>(); string summary = ""; bool there = false; const string r = "PlayerTraining.ProgressReport.";
        Action Full = null; bool sent = false; void From(TypedValue role)
        {
            if (sent || role == null) return; sent = true; var at = At(("rolemask", role));
            a.Ask(src, r + "Available", v => there = ClubAsk.Yes(v), true, at); a.Words(src, r + "ProgressionSummary", s => summary = s, false, at);
            foreach (var (name, up) in new[] { ("IncreasedAttributes", true), ("DecreasedAttributes", false) }) a.List(src, r + name, rows => { changes.RemoveAll(c => c.Up == up); foreach (var x in rows) changes.Add(Change(a, x, up)); }, true, at, 20);
            // the last weeks are plain numbers, one after the other. The season is a list of lines, each with its points in it, one a month; a month to come has none (read in FM's two charts of them)
            void Line(string path) => a.List(src, r + path, rows =>
            {
                if (line.Count > 0) return; int of = rows.Count; bool lines = rows.Any(x => Points(x) != null); if (lines) rows = rows.Select(Points).FirstOrDefault(l => l != null && l.Count(x => !double.IsNaN(Height(x))) > 1) ?? new();
                if (rows.Count > 1) foreach (var x in rows) { int k = line.Count; double y = Height(x); line.Add(double.IsNaN(y) ? null : (k, y)); }
                if (_drawn++ < 6) Out.Line($"training: {path}: {of} {(lines ? "lines" : "numbers")}, {rows.Count} points, {line.Count(q => q != null)} with a height");
                if (line.All(q => q == null)) line.Clear();
            }, true, at, 80);
            Line("AbilityGraphDataRecent"); if (line.Count == 0) Full = () => Line("AbilityGraphDataFull");
        }
        a.Ask(src, "PlayerTraining.TrainingPosition.TargetRole", v => From(Fm.Rewrap(v)));
        p.More = () => { if (line.Count > 0 || Full == null) return false; Full(); Full = null; return true; };
        p.Put = () => { if (ManOf(id) is not { } m || !p.A.AllIn && p.More != null) return; m.Changes = changes.Where(c => c.Name != "").ToList(); m.Line = line.Where(q => q != null).Select(q => q.Value).ToList(); m.Summary = summary; m.Report = there || m.Line.Count > 1 || m.Changes.Count > 0; m.ReportIn = true; };
        return true;
    }

    // The one looked at on Individual Training
    private static readonly string[] Groups_ = { "Goalkeeping", "TechnicalGoalkeeping", "Technical", "Mental", "Physical", "SetPieces" };
    private static int _lit, _ip; private static (string Id, float At) _roleAt;      // whose role or focus was chosen last, for the log: each reading after it says what it found
    private static bool Detail(Part p, string id)
    {
        if (ManOf(id) is not { Src: TypedValue src }) return false; var a = p.A; a.At = At(); var all = Groups_.Select(g => new TrainAttrs { Name = g switch { "TechnicalGoalkeeping" => "Technical", "SetPieces" => "Set Pieces", _ => g } }).ToArray(); var pros = new List<string>(); var cons = new List<string>(); string words = "", glad = ""; bool keeper = false;
        // FM gives a player's attributes for a role: the one he trains for
        double number = double.NaN; bool asked = false; void Attrs(TypedValue role)
        {
            if (asked || role == null) return; asked = true; var at = At(("rolemask", role)); a.Ask(src, "PlayerTraining.ProgressReport.IsGoalkeeper", v => keeper = ClubAsk.Yes(v), false, at);
            for (int i = 0; i < Groups_.Length; i++)
            {
                var g = all[i]; a.List(src, "Attributes" + Groups_[i], rows =>
                {
                    g.All.Clear(); foreach (var r in rows)
                    {
                        var x = new TrainAttr(); g.All.Add(x); a.Text(r, "AttributeTypeInfo.Name", s => x.Name = s, true, at); a.Num(r, "AttributeValues.PropertyValue", n => x.Value = n, true, at); a.Num(r, "AttributeValues.AttributeChangeValue", n => x.Move = n, false, at); a.Num(r, "AttributeTypeInfo.AttributeHighlightCategory", n => x.Mark = n is >= 0 and <= 5 ? (int)n : 0, false, at);
                    }
                }, true, at, 24);
            }
        }
        // what is lit for the role out of possession: FM's lists of a player's attributes are marked for roles in possession only (0.56.0: asked with the other role they came back without a mark),
        // but his tactic says which attributes count in a role of either kind. It is asked with FM's number of the role, by its name, and with the role as the training page holds it; where
        // neither brings a thing, our own reading (OopRule) is lit, and the key above the list says so
        TypedValue own = null, tactic = null; string ownName = ""; var lit = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase); string litBy = "";
        a.Ask(src, "PlayerTraining.OOPTraining.IndividualOOPTrainingRole", v => { if (v.Get() != null) own = Fm.Rewrap(v) ?? TypedValue.CreateCopyFrom(v); }, false); a.Text(src, "PlayerTraining.OOPTraining.IndividualOOPTrainingRole.Name", s => ownName = s, false);
        a.Ask(Team, "Tactic", v => { if (v.Get() != null) tactic ??= Fm.Rewrap(v); }, false, At(("boolean", TypedValue.Create(true))));      // (never sent without "boolean")
        p.More = () =>
        {
            long number = OopRule.Number(ownName); if (tactic == null || ownName == "" || number == 0 && own == null) return false;
            void Count(TypedValue role, string by)
            {
                if (role == null) return; var at = At(("rolemask", role), ("role", role), ("person", src), ("player", src), ("inpossession", TypedValue.Create(false)), ("tactic", tactic));
                a.List(tactic, "KeyAttributesForRole", rows => { foreach (var r in rows) { string n = ""; int mark = 2; void Set() { if (n == "" || litBy != "" && litBy != by) return; litBy = by; lit[n] = mark; } void Name(string s) { if (s != "" && n == "") { n = s; Set(); } }
                    a.Text(r, "AttributeTypeInfo.Name", Name, false, at); a.Text(r, "Name", Name, false, at); a.Num(r, "AttributeTypeInfo.AttributeHighlightCategory", v => { if (v is 1 or 2 or 4 or 5) { mark = (int)v; Set(); } }, false, at); } }, false, at, 24);
            }
            if (number != 0) Count(TypedValue.Create(number), "its number"); Count(own, "the role itself"); return true;
        };
        a.Ask(src, "PlayerTraining.TrainingPosition.TargetRole", v => { if (v.Get() == null) return; number = ClubAsk.Number(v); Attrs(Fm.Rewrap(v)); }); a.Words(src, "HappinessTraining.Description", s => glad = s, false); a.Words(src, "PlayerDescription", s => words = s, false);
        foreach (var (name, into) in new[] { ("ProsList", pros), ("ConsList", cons) }) a.List(src, "ClubCoachReport.ScoutedProConsList." + name, rows => { into.Clear(); foreach (var r in rows) a.Words(r, "ProConsShortString", s => { if (s != "" && !into.Contains(s)) into.Add(s); }, false); }, false, most: 8);
        var traits = new List<string>(); string trait = ""; double no = double.NaN; bool foot = false, can = true; const string pt = "PlayerTraining.";
        a.Text(src, pt + "Traits.TraitInDevelopment.Text", s => trait = s, false); a.Num(src, pt + "Traits.TraitInDevelopment.PropertyValue", n => no = n, false); a.Ask(src, pt + "IsTrainingWeakerFoot", v => foot = ClubAsk.Yes(v), false); a.Ask(src, pt + "CanTrainWeakerFoot", v => can = ClubAsk.Yes(v), false);
        a.List(src, "PlayerTraits", rows => { traits.Clear(); foreach (var r in rows) a.Text(r, "Text", s => { if (s != "" && !traits.Contains(s)) traits.Add(s); }, false); }, false, most: 24);
        p.Put = () =>
        {
            if (ManOf(id) is not { } m) return; bool gk = keeper || m.Position.StartsWith("GK"); m.Happiness = glad; m.Pros = pros; m.Cons = cons; m.Trait = Taught(id, no < 0 ? "" : trait); m.Traits = traits; m.Foot = foot; m.FootCan = can;
            var use = all.Where((g, i) => g.All.Any(x => x.Name != "") && (gk ? Groups_[i] is not ("Technical" or "SetPieces") : Groups_[i] is not ("Goalkeeping" or "TechnicalGoalkeeping"))).Select(g => new TrainAttrs { Name = g.Name, All = g.All.Where(x => x.Name != "").ToList() }).ToList();
            // (in the first moments after a choice FM still has the role from before)
            string oop = ownName != "" && Before(id + "oop", ownName) ? m.Oop : ownName; bool after = _roleAt.Id == id && Time.realtimeSinceStartup - _roleAt.At < 8f; if (after && _ip++ < 40) Out.Line($"training: {(Time.realtimeSinceStartup - _roleAt.At) * 1000:0} ms after the choice: attributes read for '{m.Role}', FM's number {number}: {use.SelectMany(g => g.All).Count(x => x.Mark is 2 or 5)} key, {use.SelectMany(g => g.All).Count(x => x.Mark is 1 or 4)} preferable");
            bool fms = oop == ownName && use.SelectMany(g => g.All).Count(x => lit.ContainsKey(x.Name)) >= 3; var marks = fms ? lit : OopRule.Marks(oop); foreach (var x in use.SelectMany(g => g.All)) x.Oop = marks.GetValueOrDefault(x.Name); m.OopOurs = !fms && marks.Count > 0;
            if (oop is not ("" or "None") && (after ? _ip <= 40 : _lit++ < 6)) Out.Line($"training: the role out of possession '{oop}', FM's number {OopRule.Number(oop)}: {(fms ? $"FM names {lit.Count} attributes, asked with {litBy}: {string.Join(", ", lit.Select(q => q.Key + " " + q.Value))}" : $"FM names {lit.Count} attributes{(tactic == null ? " (no tactic)" : "")}, {marks.Count} lit by our own reading")}");
            m.Attrs = use.OrderBy(g => g.Name switch { "Goalkeeping" => 0, "Technical" => gk ? 3 : 0, "Mental" => 1, "Physical" => 2, _ => 4 }).ToList(); m.DetailIn = use.Count > 0 || p.A.AllIn; m.Tells = words; if (m.OffersIn) TraitRule.Suggest(m.Offers, m);
        };
        return true;
    }

    // ---- mentoring, intensity, coaches ---------------------------------------------------------------------------------------------------------------------------------------

    internal static string Number(TypedValue v) => ClubAsk.Number(v) is var n && double.IsNaN(n) ? ClubAsk.Str(v) : n.ToString("0");
    private static string Id(Named p) => Faces.Id(p.Raw, p.Name) ?? p.Name;
    internal static void Mentored() { Mentors(); Version++; }

    private static void Groups(Part p)
    {
        var a = p.A; a.At = At(); var all = new List<(TrainGroup G, Dictionary<int, MentorMan> Who)>();
        a.List(Team, "MentoringGroups", rows =>
        {
            all.Clear();
            foreach (var r in rows)
            {
                var g = new TrainGroup { Src = Fm.Rewrap(r) }; var who = new Dictionary<int, MentorMan>(); all.Add((g, who)); a.Text(r, "Name", s => g.Name = s); a.Ask(r, "UniqueId", v => { g.IdValue = Fm.Rewrap(v); g.Id = Number(v); });
                a.List(r, "Players", ones => { for (int i = 0; i < ones.Count && i < 3; i++) if (!who.ContainsKey(i)) { var m = who[i] = new MentorMan { Src = Fm.Rewrap(ones[i]) }; a.Named(ones[i], "", m.P); Kin(a, ones[i], m); a.Text(ones[i], "PositionCombinedString", s => m.Position = s, false); a.Num(ones[i], "Age", n => m.Age = n, false); } }, most: 3);
            }
        }, most: 40);
        var club = new Named(); a.Named(ClubOurs.Club, "", club, 1); ClubAsk.Colours(a, ClubOurs.Club, c => F.Colour = c);
        p.Put = () =>
        {
            if (club.Is) F.Club = club;
            foreach (var (g, who) in all) foreach (var (i, m) in who) if (m.P.Is) { g.Who[i] = m.P; Keep(g.Ids[i] = Id(m.P), m); }
            // (a group without players stays: it takes one of FM's five places, and can be filled or deleted. Where FM has not said who is in one, what was known of it stands)
            if (!a.AllIn) foreach (var (g, _) in all) if (g.Ids.All(s => s == "") && MentorWrite.Was(g.Id) is { } was) { g.Who = was.Who; g.Ids = was.Ids; }
            F.Groups = all.Select(q => q.G).Where(g => g.Id != "").ToList(); F.GroupsIn |= all.Count > 0 || a.AllIn; MentorWrite.Read(F); Mentors();
        };
    }
    // What FM says of a player as a mentor
    private static void Kin(ClubAsk a, TypedValue r, MentorMan m)
    {
        a.Text(r, "Personality", s => m.Nature = s); a.Text(r, "HierarchyInfluenceCategoryString", s => m.Standing = s); a.Num(r, "HierarchyInfluenceCategory", n => m.Weight = Math.Clamp((int)n, 0, 3)); a.Ask(r, "UniqueId", v => m.No ??= Fm.Rewrap(v));
    }
    private static void Keep(string id, MentorMan m)
    {
        if (F.Kin.TryGetValue(id, out var was) && was != m) { if (m.Nature == "") m.Nature = was.Nature; if (m.Standing == "") (m.Standing, m.Weight) = (was.Standing, was.Weight); m.No ??= was.No; if (m.Position == "") m.Position = was.Position; if (double.IsNaN(m.Age)) m.Age = was.Age; } F.Kin[id] = m;
    }
    // (FM's arrow from one to two gives the first as player one: taken as the influence of the first on the second. The log has who is who, to be held against their standing)
    private static int _sways;
    private static void Sway(ClubAsk a, MentorMan from, MentorMan on) => a.Num(Team, Tt + "MentoringGroupRelationshipScore", n =>
    {
        int k = (int)Math.Clamp(n, 0, 3); F.Sway[(Id(from.P), Id(on.P))] = k; if (_sways++ < 12) Note($"influence of one ({from.Standing}, {from.Age:0}) on another ({on.Standing}, {on.Age:0}): {k}");
    }, true, At(("mentoringgroupplayeroneid", from.No as TypedValue), ("mentoringgroupplayertwoid", on.No as TypedValue)));

    // The same of everyone in training
    private static void AllKin(Part p)
    {
        var a = p.A; a.At = At(); var all = new List<(string Id, MentorMan M)>(); foreach (var q in F.Men) if (q.Src is TypedValue src) { var m = new MentorMan { P = q.P, Src = Fm.Rewrap(src), Position = q.Position, Age = q.Age }; all.Add((q.Id, m)); Kin(a, src, m); } p.Cap = 2.5f;
        p.Put = () => { foreach (var (id, m) in all) Keep(id, m); };
    }
    // How everyone would do beside those already in a group: both ways
    private static bool Sways(Part p, string of)
    {
        var others = of.Split('\t').Select(id => F.Kin.TryGetValue(id, out var m) ? m : null).Where(m => m?.No != null).ToList(); if (others.Count == 0) return false; var a = p.A; a.At = At(); int n = 0;
        foreach (var q in F.Men) if (F.Kin.TryGetValue(q.Id, out var m) && m.No != null) foreach (var o in others) if (o != m && Id(o.P) != q.Id) { n += 2; Sway(a, m, o); Sway(a, o, m); }
        p.Cap = 1.2f; return n > 0;
    }
    // How much each influences each of the others in their own group, both ways; what was known is asked again with it
    private static bool Pulls(Part p)
    {
        var a = p.A; a.At = At(); int n = 0; MentorMan Of(string id) => id != "" && F.Kin.TryGetValue(id, out var m) && m.No != null ? m : null;
        foreach (var g in F.Groups) foreach (string x in g.Ids) foreach (string y in g.Ids) if (x != y && Of(x) is { } from && Of(y) is { } on) { n++; Sway(a, from, on); } p.Cap = 1.2f; return n > 0;
    }
    private static void Mentors() { foreach (var m in F.Men) m.Mentor = F.Groups.Find(g => g.Ids.Contains(m.Id) || g.Who.Any(w => w.Is && w.Name == m.P.Name))?.Name ?? ""; }

    private static void Levels(Part p)
    {
        var a = p.A; a.At = At(("conditionrange", TypedValue.Create(-1))); var conditions = new List<TrainCondition>(); var by = new Dictionary<string, List<TrainLevel>>();
        void Choices(TypedValue from, string path, List<TrainLevel> into, ClubAsk.Place at = null) => a.List(from, path, rows => { into.Clear(); foreach (var r in rows) { var x = new TrainLevel { Value = r }; into.Add(x); a.Text(r, "DisplayValue", s => x.Name = s); a.Num(r, "PropertyValue", n => x.No = (int)n); } }, true, at, 8);
        a.List(Team, Tt + "TrainingIntensitySettingsForConditionRanges", rows =>
        {
            conditions.Clear(); foreach (var r in rows) { var c = new TrainCondition(); conditions.Add(c); a.Ask(r, "Condition", v => { c.No = (int)Zero(ClubAsk.Number(v), -1); c.Value = Fm.Rewrap(v); if (c.No >= 0) Choices(Team, Tt + "TrainingIntensities", c.Choices, At(("conditionrange", (TypedValue)c.Value))); }); a.Num(r, "TrainingSelectedIntensity", n => c.Level = (int)n); a.Num(r, "TrainingSelectedIntensity.PropertyValue", n => c.Level = (int)n, false); }
        }, most: 6);
        // (the rows of a player's own list came without a word in 0.49.0's first run: what they are goes into the log, once)
        foreach (var m in F.Men) if (m.Src is TypedValue src) Choices(src, "PlayerTraining.IndividualTrainingIntensityList", by[m.Id] = new());
        if (F.Men.Find(m => m.Src is TypedValue)?.Src is TypedValue one) a.List(one, "PlayerTraining.IndividualTrainingIntensityList", rows => { if (_rows || rows.Count == 0) return; _rows = true; Note($"a player's intensities, {rows.Count} rows: {Short(Fm.Describe(rows[0]))}"); }, false, null, 8);
        p.Put = () =>
        {
            if (conditions.Find(c => c.Choices.Count > 0) is { } any) F.Levels = any.Choices.Where(x => x.No >= 0).ToList();
            F.Conditions = conditions.Where(c => c.No is >= 0 and <= 4).OrderByDescending(c => c.No).ToList(); foreach (var m in F.Men) if (by.TryGetValue(m.Id, out var l)) m.Choices = l.Where(x => x.Name != "").ToList();
        };
    }

    private static void Coaches(Part p)
    {
        var a = p.A; a.At = At(); var all = new List<TrainCoach>(); var lead = new DealRule.Stars[TrainingRule.CoachAreas.Length]; const string c = Tt + "CoachAssignments.";
        void Range(TypedValue from, string path, Action<DealRule.Stars> sink) { double lo = double.NaN, hi = double.NaN; a.Num(from, path + ".MinValue", n => { lo = n; sink(RecruitRule.Sure(lo, hi)); }); a.Num(from, path + ".MaxValue", n => { hi = n; sink(RecruitRule.Sure(lo, hi)); }); }
        a.List(Team, c + "Assignments", rows =>
        {
            all.Clear();
            foreach (var r in rows)
            {
                var x = new TrainCoach(); all.Add(x); a.Named(r, "Coach", x.P, 0, true, null, src => a.Text(src, "JobString", s => x.Job = s, false));
                for (int i = 0; i < x.Cells.Length; i++)
                {
                    var cell = x.Cells[i]; string at = TrainingRule.CoachAreas[i].Key + "Category"; a.Ask(r, at + ".IsAssigned", v => cell.On = ClubAsk.Yes(v)); a.Ask(r, at + ".CanEdit", v => cell.Edit = ClubAsk.Yes(v)); a.Ask(r, at + ".EventData", v => cell.Data = Fm.Rewrap(v)); Range(r, at + ".StarRange", s => cell.Stars = s);
                }
            }
        }, most: 60);
        for (int i = 0; i < lead.Length; i++) { int k = i; Range(Team, c + "LeadCoachRating." + TrainingRule.CoachAreas[i].Key + "Category", s => lead[k] = s); }
        p.Put = () => { F.Coaches = all.Where(x => x.P.Is).ToList(); F.Lead = lead; F.CoachesIn |= all.Count > 0 || a.AllIn; };
    }
}
