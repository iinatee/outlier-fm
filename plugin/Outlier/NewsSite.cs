using System;
using System.Collections.Generic;
using System.Diagnostics;
using SI.Bindable;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// FM's pages of News, there all at once.
//
// After 0.50.0 (owner 28 Dec 2026, on 0.50: "Loading "News" needs to be smoother and more fluid"). In the log of that session News was shown 302 ms after FM opened it,
// its words and lists filled. The pictures of its stories, up to sixty (what is behind each, a face, a badge), FM asks for only then: 35 to 100 ms each, up to 440, and
// they came one by one on a page already on show. After a Continue the picture kept of the page (PagePicture) stood there first, with the stories of the day before.
//  * The page is held back until no picture in sight is missing, for as long at most as any page with a part of Outlier's on it (PageReveal). The page that is left stays
//    in the meantime, as with every other.
//  * What hasn't come by then fades in where it belongs.
//  * A picture of News from before the game went on isn't shown.
//  * So that there is little to wait for: once nothing has been opened for a few seconds after a Continue or a load, FM's own rows for the stories in sight are made beside
//    the screen, one at a time in idle frames. FM has the stories and their pictures from then on. They go once News has been open, or as the game goes on.
//    To 0.52.0 only the five of the transfers ever were (every "made ready" line of its logs): FM answers for the others only where it finds a team and a place in the list by name (Lists).
internal static class NewsSite
{
    private const string Part = "news", AheadPart = "newsahead";
    // FM's templates: a story in the lists of News > Home, and its two large ones
    private const string Row = "fafb53fb57ec90149bdf6e90e295ce30", Large = "38cfb912246f40a439862e84a53b2435", Square = "4a6b79ae24daec54284a9c3cc63eb824";

    private static int _faults, _notes, _aheadNotes;
    private static bool On => _faults < 4 && Settings.On("NewsWhole") && !Settings.PartOff(Part);
    private static bool AheadOn => _aheadFaults < 3 && !_pace.Off && Settings.On("NewsAhead") && !Settings.PartOff(AheadPart);

    // ---- the page opens --------------------------------------------------------------------------------------------------------------------------

    private sealed class Look
    {
        public VisualElement Page;
        public string Name;
        public float At, ShownAt = -1f, LastAt;
        public int Missing, Looks;
        public double Ms;
        public readonly NewsSiteRule.Wait Wait = new();
        public readonly List<(SIImage I, string Id)> Still = new();
    }
    private static Look _look;
    private static readonly HashSet<string> Never = new();          // FM's names of pictures that didn't come: not waited for again in this save

    // Fade, as FM announces a page, once it is held back
    internal static void Opened(VisualElement page)
    {
        if (!NewsSiteRule.Page(page?.name)) return;
        if (_ahead != null) { _ahead.Wanted = true; _ahead.Used = true; }
        _shown = PagePicture.Day; _closeAt = Time.realtimeSinceStartup + 3f;
        if (!On || MatchMode.Live) return;
        var l = _look = new Look { Page = page, Name = page.name, At = Time.realtimeSinceStartup };
        Fade.Await(page, () => Ready(l));
    }

    // PagePicture: is what it kept of this page of another day?
    internal static bool Old(string name, int taken, int today) => On && NewsSiteRule.Old(name, taken, today);

    private static bool Ready(Look l)
    {
        try
        {
            long from = Stopwatch.GetTimestamp();
            int all = Coming(l.Page, null, out int coming);
            l.Ms += Ms(from); l.Looks++;
            return l.Wait.Seen(all, coming);
        }
        catch (Exception e) { Fault(e); return true; }
    }

    // Every picture of FM's in sight on the page, and how many of them are still to come
    private static int Coming(VisualElement page, List<(SIImage, string)> which, out int coming)
    {
        coming = 0; int all = 0;
        var box = page.worldBound;
        var l = page.Query<VisualElement>((string)null, "unity-image").ToList();
        for (int i = 0; i < l.Count; i++)
        {
            if (l[i]?.TryCast<SIImage>() is not { } image) continue;
            var b = image.worldBound;
            if (!(b.width > 1f && b.height > 1f) || !b.Overlaps(box)) continue;
            string id = image.m_imageAddressableID;
            if (string.IsNullOrEmpty(id)) continue;
            all++;
            if (Never.Contains(id) || Has(image)) continue;
            coming++; which?.Add((image, id));
        }
        return all;
    }
    private static bool Has(UnityEngine.UIElements.Image i) => i.image != null || i.sprite != null;
    private static bool There(SIImage i, string id) { try { return Has(i) || i.panel == null || i.m_imageAddressableID != id; } catch { return true; } }

    // In every beat from then on, until its last picture is there
    private static void Follow(float now)
    {
        var l = _look;
        if (l.Page.panel == null || !ClubStage.Showing(l.Page) && now - l.At > 1f) { _look = null; return; }
        if (l.ShownAt < 0f)
        {
            if (Fade.Holding(l.Page)) { if (now - l.At > 5f) _look = null; return; }
            l.ShownAt = l.LastAt = now;
            Coming(l.Page, l.Still, out l.Missing);
            for (int i = 0; i < l.Still.Count && i < NewsSiteRule.Late; i++)
            {
                var (image, id) = l.Still[i];
                Fade.HoldLater(image, () => There(image, id), NewsSiteRule.LateMost, NewsSiteRule.LateFade);
            }
        }
        if (l.Still.RemoveAll(s => There(s.I, s.Id)) > 0) l.LastAt = now;
        if (l.Still.Count > 0 && now - l.ShownAt < NewsSiteRule.Gone) return;
        foreach (var (_, id) in l.Still) if (Never.Count < 400) Never.Add(id);
        if (_notes++ < 40)
            Out.Line($"news: #{l.Name} shown {(l.ShownAt - l.At) * 1000:0} ms after FM opened it, {l.Wait.All} pictures in sight, {l.Missing} of them still to come"
                + (l.Missing == 0 ? "" : $", the last after {(l.LastAt - l.ShownAt) * 1000:0} ms{(l.Still.Count == 0 ? "" : $", {l.Still.Count} not at all")}")
                + $"; {l.Wait.Most} were on their way at once; {(_ahead?.Made.Count > 0 ? $"{_ahead.Made.Count} stories had been made ready" : "nothing had been made ready")}; looked at {l.Looks} times in {l.Ms:0.0} ms");
        _look = null; _closeAt = now + 3f;
    }

    // ---- before it is opened ---------------------------------------------------------------------------------------------------------------------

    private sealed class Ahead
    {
        public int Day;
        public ClubAsk A = new(AheadPart);
        public readonly TypedValue[] Leads = new TypedValue[NewsSiteRule.Leads];         // the large ones: the first is as wide as two
        public readonly List<TypedValue>[] Lists = { new(), new(), new(), new() };       // NewsSiteRule.Order's
        public List<(int List, int At)> Todo;
        public readonly List<(VisualElement El, IBindingRoot Root)> Made = new();
        public float AskedAt, FirstAt, DoneAt = -1f;
        public bool Wanted, Used, Told;      // Wanted: the page is open, it makes its own; Used: it has been
    }
    private static Ahead _ahead;
    private static readonly NewsSiteRule.Pace _pace = new();
    private static readonly VisualTreeAsset[] _forms = new VisualTreeAsset[3];
    private static readonly List<object> Keep = new();
    private static int _aheadFaults, _shown = -1, _beats;
    private static float _closeAt = -1f;
    private static bool _proven;

    // What FM's page of News gives its lists by name, and answers none but the transfers without (GetContextsInternal, 27.2.1; NewsHomeBlock_Large): the first of each, for the team you manage
    private static ClubAsk.Place Lists(TypedValue team) => ClubAsk.PlaceOf(ClubOurs.Club, team, null, null, null, ("number", TypedValue.Create(0)), ("debugsearchid", TypedValue.Create(0)));

    public static void Tick(float now)
    {
        if (_look != null) try { Follow(now); } catch (Exception e) { _look = null; Fault(e); }
    }

    public static void TickAhead(float now)
    {
        if (_ahead == null && (!AheadOn || _shown == PagePicture.Day)) return;
        try { Prepare(now); } catch (Exception e) { AheadFault(e); }
    }

    private static void Prepare(float now)
    {
        if (_ahead is { } gone && (gone.Day != PagePicture.Day || MatchMode.Live || !AheadOn)) { Drop(); return; }
        if (_ahead == null)
        {
            if (MatchMode.Live || ContinueCard.On || Rail.Holder?.panel == null || !ClubOurs.Ready(now, "news") || ClubOurs.Human is not { } human || ClubOurs.Team is not { } team) return;
            var a = _ahead = new Ahead { Day = PagePicture.Day, AskedAt = now };
            a.A.At = Lists(team);
            string[] leads = { "HumanNewsHeadline", "OtherStoriesHeadline", "TransferStoriesHeadline" };
            for (int i = 0; i < leads.Length; i++) { int at = i; a.A.Ask(human, leads[i], v => { if (v.Get() != null) a.Leads[at] = Fm.Rewrap(v); }); }
            string[] lists = { "HumanTopStories", "OtherStories", "TransferStories" };
            for (int i = 0; i < 3; i++) { var into = a.Lists[i + 1]; a.A.List(human, lists[i], l => { if (a.Todo != null) return; into.Clear(); into.AddRange(l); }, most: i == 0 ? NewsSiteRule.Top : NewsSiteRule.Side); }
            return;
        }
        var h = _ahead;
        if (h.Used && _look == null && now >= _closeAt) { DropOne(); return; }         // the page has them itself now
        if (h.Wanted) return;
        if (h.DoneAt >= 0f) { if (!h.Told && now - h.DoneAt > 1.5f) Tell(h); return; }
        // Nothing of it in a moment in which something moves or FM fills a page
        if (ContinueCard.On || Fade.Busy || PageStay.Moving || PagePicture.Moving || HomeTurn.Holds || Glide.Moving || !Calm.MayRead("news")) return;
        if (!h.A.Empty) { if (Idle.Take(now, out long until)) h.A.Pump(until); return; }
        if (h.Todo == null)
        {
            int leads = 0; foreach (var lead in h.Leads) if (lead != null) leads++;
            if (!NewsSiteRule.Enough(h.A.AllIn, leads, h.Lists[1].Count, h.Lists[2].Count, h.Lists[3].Count, now - h.AskedAt)) return;
            foreach (var lead in h.Leads) if (lead != null) h.Lists[0].Add(lead);
            h.Todo = NewsSiteRule.Order(h.Lists[0].Count, h.Lists[1].Count, h.Lists[2].Count, h.Lists[3].Count);
            h.FirstAt = now;
        }
        if (h.Made.Count >= h.Todo.Count) { h.DoneAt = now; if (h.Made.Count > 0) _proven = true; return; }
        // Team Selection and a match take the side list off the screen, and what holds these with it (0.52.0: a fault, and none that day)
        if (Rail.Holder?.panel is not { } panel) return;
        if (++_beats % 4 != 0 || !Idle.Take(now, out _)) return;
        var (list, place) = h.Todo[h.Made.Count];
        var story = h.Lists[list][place];
        long from = Stopwatch.GetTimestamp();
        int form = list > 0 ? 0 : ReferenceEquals(story, h.Leads[0]) ? 1 : 2; bool first = _forms[form] == null;
        Make(h, panel, form, story);
        _pace.Took(Ms(from), first);
        if (_pace.Off) Note($"no more made ready in this session: one took {_pace.Longest:0} ms");
    }

    // FM's own row for one story, beside the screen and out of sight
    private static void Make(Ahead h, IPanel panel, int form, TypedValue story)
    {
        if (!_proven) BlackBox.Made("newsahead");
        _forms[form] ??= PlayerIcon.LoadTemplate(form == 0 ? Row : form == 1 ? Large : Square, Keep) ?? throw new Exception("FM's template for a story was not found");
        var tree = _forms[form].Instantiate();
        var wrapped = BindingUtils.GetOrWrapInBindingRoot(tree);
        var el = wrapped.Item1 ?? tree;
        float w = form == 0 ? 620f : form == 1 ? 920f : 460f, high = form == 0 ? 112f : 440f;
        tree.style.width = w; tree.style.height = high;
        el.pickingMode = PickingMode.Ignore;
        el.style.position = Position.Absolute; el.style.width = w; el.style.height = high;
        el.style.visibility = Visibility.Hidden;                    // laid out and filled, but nothing of it is drawn
        h.Made.Add((el, wrapped.Item2));
        PlayerIcon.Stash(panel).Add(el);
        var key = Fm.Child(Bindings.RootKey, "olrnews");
        var name = Fm.Span("newsitem");
        Fm.B.Set(ref key, ref name, story);
        Faces.Give(key, default, true, "news");                      // human, and what its pictures of people ask for
        wrapped.Item2?.Bind(ref key);
    }

    // A part of one of those: nothing on a page has turned (Fade's hook on FM's switches)
    internal static bool Beside(VisualElement e)
    {
        if (_ahead == null || _ahead.Made.Count == 0) return false;
        int up = 0;
        for (var a = e; a != null && up < 40; a = a.hierarchy.parent, up++) if (a.name == "olr-icon-stash") return true;
        return false;
    }

    private static void Tell(Ahead h)
    {
        h.Told = true;
        int all = 0, coming = 0;
        foreach (var (el, _) in h.Made)
        {
            var l = el.Query<VisualElement>((string)null, "unity-image").ToList();
            for (int i = 0; i < l.Count; i++) if (l[i]?.TryCast<SIImage>() is { } image && !string.IsNullOrEmpty(image.m_imageAddressableID)) { all++; if (!Has(image)) coming++; }
        }
        Note($"{h.Made.Count} stories made ready beside the screen ({h.Lists[0].Count} large ones, {h.Lists[1].Count} top, {h.Lists[2].Count} other, {h.Lists[3].Count} transfers), asked for {h.FirstAt - h.AskedAt:0.0} s, made over {h.DoneAt - h.FirstAt:0.0} s; not answered: {h.A.Missing};"
            + $" {_pace.Sum / Math.Max(1, _pace.Made):0.0} ms each, {_pace.Longest:0} at most; {all} pictures, {coming} of them not there after 1.5 s");
    }

    // ---- and goes --------------------------------------------------------------------------------------------------------------------------------

    private static void DropOne()
    {
        var h = _ahead;
        if (h.Made.Count == 0) { h.A.End(); _ahead = null; return; }
        var (el, root) = h.Made[^1]; h.Made.RemoveAt(h.Made.Count - 1);
        Drop(el, root);
    }

    private static void Drop(VisualElement el, IBindingRoot root)
    {
        try { root?.Unbind(true); } catch { }
        try { el.RemoveFromHierarchy(); } catch { }
    }

    private static void Drop()
    {
        if (_ahead is not { } h) return;
        _ahead = null;
        h.A.End();
        foreach (var (el, root) in h.Made) Drop(el, root);
    }

    // Continue was pressed: FM works everything that is still bound out again as the day moves
    internal static void DayGoes() { Drop(); _shown = -1; }

    internal static void NewSave() { Drop(); _look = null; Never.Clear(); _shown = -1; _closeAt = -1f; }

    private static double Ms(long from) => (Stopwatch.GetTimestamp() - from) * 1000.0 / Stopwatch.Frequency;
    private static void Note(string s) { if (_aheadNotes++ < 24) Out.Line("news: " + s); }
    private static void Fault(Exception e) { _faults++; Out.Line($"news: {(_faults > 3 ? "off for this session" : "a fault")}: {Settings.FirstLine(e.Message)}"); }
    private static void AheadFault(Exception e) { _aheadFaults++; Drop(); _shown = PagePicture.Day; Out.Line($"news: made ready{(_aheadFaults > 2 ? ", off for this session" : ", a fault")}: {Settings.FirstLine(e.Message)}"); }
}
