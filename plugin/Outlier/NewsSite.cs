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
//  * With [Views] MorePagesKept News > Home stays standing once it was open (PageKeep). To 0.53.0 its stories were also made beside the screen after each Continue, so that FM had their pictures: with all 23 of
//    them ready the page came after 317, 330 and 406 ms, with none after 312 and 334 (0.53.0's run). It is FM's making of the page that takes that long, so that is gone.
internal static class NewsSite
{
    private const string Part = "news";
    private static int _faults, _notes;
    private static bool On => _faults < 4 && Settings.On("NewsWhole") && !Settings.PartOff(Part);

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
                + $"; {l.Wait.Most} were on their way at once; looked at {l.Looks} times in {l.Ms:0.0} ms");
        _look = null;
    }

    public static void Tick(float now)
    {
        if (_look != null) try { Follow(now); } catch (Exception e) { _look = null; Fault(e); }
    }

    internal static void NewSave() { _look = null; Never.Clear(); }

    private static double Ms(long from) => (Stopwatch.GetTimestamp() - from) * 1000.0 / Stopwatch.Frequency;
    private static void Fault(Exception e) { _faults++; Out.Line($"news: {(_faults > 3 ? "off for this session" : "a fault")}: {Settings.FirstLine(e.Message)}"); }
}
