using System;
using System.Collections.Generic;
using System.Linq;
using Il2CppInterop.Runtime;
using UnityEngine;
using UnityEngine.UIElements;
using static Outlier.KeyFindings;

namespace Outlier;

// The Leagues menu of the recruitment data list, as drawn (owner 23 Dec 03:31, "Build it as drawn"): one-click picks along
// the top, then the save's leagues by country in three columns, ticked for the list. Which leagues and in what order:
// LeagueBook and LeaguePick. It stays open while leagues are ticked, and is changed in place as they are read.
internal static partial class RecruitData
{
    private const float LeaguesW = 816f, LineH = 29f, GroupGap = 9f, ColGap = 13f, ChipH = 30f;
    private const float RowLeft = 11f, RowRight = 9f, TickW = 29f, FlagW = 29f, FactGap = 10f;      // in a row: edge and padding, tick box, flag
    private static Color Being => Hex(Olr.Accent); private static Color Fact_ => Hex(Olr.Mute); private static Color Name_ => Hex(Olr.Second);

    private sealed class LeagueRow { public string Key; public VisualElement El, Tick; public Label Name, Fact; public string Was; }
    private sealed class CountryRow { public List<LeaguePick.Entry> Leagues; public Label Say; public bool Hot; }
    private sealed class Chip { public LeaguePick.Quick Of; public VisualElement El; public Label Text; public int Was = -1; }

    // the menu as it is on screen; _count null: not open
    private static readonly List<LeagueRow> LeagueRows = new();
    private static readonly List<CountryRow> CountryRows = new();
    private static readonly List<Chip> Chips = new();
    private static Label _count, _ruler, _rulerB;
    private static TextElement _rulerN;
    private static ScrollView _leagueView;
    private static VisualElement _leagues;         // the button it hangs from
    private static float _menuAt;
    private static int _bookSeen;

    private static void LeaguesGone() { LeagueRows.Clear(); CountryRows.Clear(); Chips.Clear(); _count = null; _leagueView = null; }

    // How wide a text is. FM's styles reach a label once it is laid out: until then an estimate, on the wide side.
    // name: a linked name (NameLink) is an SIText of FM's, and those letters run about a tenth wider than a label's: "Roda JC
    // Kerkrade" measured 113 as a label, was given that, and is 125 (the owner's picture of 0.12). It has a ruler of its kind.
    private static float Wide(string s, float size, bool bold, bool name = false)
    {
        if (name)
        {
            float label = Wide(s, size, bold), own = 0f;
            try
            {
                if (_rulerN != null && _rulerN.panel != null && !float.IsNaN(_rulerN.layout.width))
                    own = _rulerN.MeasureTextSize(s, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x * size / FontSize * (bold ? 1.06f : 1f);
            }
            catch { }
            return own > label * 0.9f && own < label * 1.4f ? Mathf.Ceil(own + 2f) : Mathf.Ceil(label * 1.12f);
        }
        var l = bold ? _rulerB : _ruler;
        try
        {
            if (l != null && l.panel != null && !float.IsNaN(l.layout.width))
            {
                float w = l.MeasureTextSize(s, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x * size / FontSize;
                if (w > 0f && !float.IsNaN(w) && !float.IsInfinity(w)) return Mathf.Ceil(w * (bold ? 1.06f : 1f) + 1f);
            }
        }
        catch { }
        return PizzaLabels.TextW(s, size);
    }

    // Twenty leagues bring long names: one longer than its place is set smaller, so that it stands whole
    // (0.13: a name down to 10.5, as "Markús Andri Daníelsson Martin" was cut at 12)
    private static float Sized(string s, float room, float size = FontSize, bool bold = false, float least = 12f, bool name = false)
    {
        if (name && least == 12f) least = 10.5f;
        if (s.Length * size * 0.7f <= room) return size;      // surely fits: no measuring
        float w = Wide(s, size, bold, name);
        return w <= room ? size : Mathf.Max(least, Mathf.Floor(size * (room - 1f) / w * 4f) / 4f);
    }

    private static void Rulers(VisualElement into)
    {
        Label One(bool bold)
        {
            var l = Lbl(into, "", FontSize, Ink, bold);
            l.style.position = Position.Absolute; l.style.left = 0; l.style.top = 0; l.style.visibility = Visibility.Hidden; l.style.whiteSpace = WhiteSpace.NoWrap;
            return l;
        }
        _ruler = One(false); _rulerB = One(true);
        var n = new SI.Bindable.SIText();
        n.AddToClassList("sitext");
        n.style.fontSize = FontSize; n.style.whiteSpace = WhiteSpace.NoWrap; n.style.position = Position.Absolute; n.style.left = 0; n.style.top = 0; n.style.visibility = Visibility.Hidden;
        n.pickingMode = PickingMode.Ignore;
        into.Add(n);
        _rulerN = n;
    }

    private static string Country(string nation, List<LeaguePick.Entry> l) => nation != "" ? nation : l.Exists(e => e.Ours) ? "Your league" : "Other leagues";

    private static void LeagueMenu(VisualElement under) => LeagueMenu(under, null);

    private static void LeagueMenu(VisualElement under, Rect? was)
    {
        LeaguesGone();
        _bookSeen = LeagueBook.Version; _menuAt = Time.realtimeSinceStartup;
        var all = RecruitStore.Choices();
        var groups = LeaguePick.Countries(all);
        string home = RecruitStore.Home;

        // the columns: as wide as their longest name with its figure, and fewer of them where that is more than the page has
        float fact = Mathf.Max(Wide("reading", 13.5f, false), Wide("no data", 13.5f, false)), most = _root.layout.width - 12f;
        float Need(int g)
        {
            var (nation, l) = groups[g];
            float w = RowLeft + FlagW + Wide(Country(nation, l), FontSize, true) + FactGap + Wide(LeaguePick.CountryWords(l.Count, true), 13.5f, false) + RowRight;
            foreach (var e in l) w = Mathf.Max(w, RowLeft + TickW + Wide(e.Name, FontSize, false) + FactGap + fact + RowRight);
            return w;
        }
        var heights = groups.Select(g => LineH * (g.Leagues.Count + 1) + GroupGap).ToList();
        var needs = groups.Select((_, i) => Need(i)).ToList();
        int columns = 3;
        int[] at;
        float[] widths;
        float width;
        while (true)
        {
            at = LeaguePick.Share(heights, columns);
            widths = new float[columns];
            for (int i = 0; i < groups.Count; i++) widths[at[i]] = Mathf.Max(widths[at[i]], needs[i]);
            float free = LeaguesW - 14f - (columns - 1) * ColGap, sum = widths.Sum();
            if (sum < free) for (int i = 0; i < columns; i++) widths[i] += (free - sum) / columns;
            width = widths.Sum() + (columns - 1) * ColGap + 14f;
            if (width + Gutter <= most || columns == 1) break;
            columns--;
        }
        width = Mathf.Min(width, most - Gutter);
        float tall = 0;
        for (int c = 0; c < columns; c++) { float h = 0; for (int i = 0; i < groups.Count; i++) if (at[i] == c) h += heights[i]; tall = Mathf.Max(tall, h); }
        tall -= GroupGap;       // none above a column's first

        // the page's room: what doesn't fit of a long list scrolls, beside a bar of its own
        var quicks = LeaguePick.Quicks(all);
        float line = 22f;
        int lines = 1;
        foreach (var q in quicks) { float w = Wide(q.Text, 14, false) + 32f; if (line + w > width) { lines++; line = 22f; } line += w; }
        float place = (was ?? _root.WorldToLocal(under.worldBound)).yMax + 4f;
        float room = _root.layout.height - 8f - place - (10 + 30 + lines * (ChipH + 6) + 7 + 14 + (LeagueBook.Whole ? 54 : 72) + 9);
        bool scrolls = tall > room;

        var box = Floating(under, width + (scrolls ? Gutter : 0f), out _, was);
        box.style.paddingTop = 10; box.style.paddingBottom = 9;
        var head = Row(box);
        head.style.alignItems = Align.Center; head.style.justifyContent = Justify.SpaceBetween; head.style.height = 22; head.style.marginBottom = 8; head.style.paddingLeft = 16; head.style.paddingRight = 16; head.style.flexShrink = 0;
        HeadLbl(head, "LEAGUES TO LIST").style.whiteSpace = WhiteSpace.NoWrap;
        _count = Lbl(head, "", 14, Quiet);
        _count.style.whiteSpace = WhiteSpace.NoWrap;

        var chips = Row(box);
        chips.style.flexWrap = Wrap.Wrap; chips.style.paddingLeft = 14; chips.style.paddingRight = 8; chips.style.paddingBottom = 6; chips.style.flexShrink = 0;
        chips.style.borderBottomWidth = 1; chips.style.borderBottomColor = Hex(Olr.Edge);
        foreach (var q in quicks)
        {
            var b = new VisualElement();
            b.style.height = ChipH; b.style.paddingLeft = 12; b.style.paddingRight = 12; b.style.marginRight = 6; b.style.marginBottom = 6; b.style.flexShrink = 0; b.style.justifyContent = Justify.Center;
            Radius(b, 4);
            var t = Lbl(b, q.Text, 14, Name_);
            t.style.whiteSpace = WhiteSpace.NoWrap;
            chips.Add(b);
            var chip = new Chip { Of = q, El = b, Text = t };
            Chips.Add(chip);
            Slots.Click(b, () => Took(LeaguePick.After(q, RecruitStore.Picked, home), true), MenuKeep);
            if (q.Keys.Count > 1) Tip.Add(b, (_, __) => new Tip.Info { Title = q.Text, Accent = Mark, Note = q.Of });
        }

        VisualElement into = box;
        if (scrolls)
        {
            _leagueView = new ScrollView(ScrollViewMode.Vertical);
            _leagueView.style.height = Mathf.Max(room, LineH * 4); _leagueView.style.marginTop = 8; _leagueView.style.marginBottom = 6; _leagueView.style.flexShrink = 0;
            SlimScroll(_leagueView);
            _leagueView.contentContainer.style.paddingRight = 0;
            box.Add(_leagueView);
            into = _leagueView.contentContainer;
        }
        var cols = Row(into);
        cols.style.paddingLeft = 6; cols.style.paddingRight = 6; cols.style.flexShrink = 0;
        if (_leagueView == null) { cols.style.paddingTop = 8; cols.style.paddingBottom = 6; }
        var col = new VisualElement[columns];
        for (int c = 0; c < columns; c++)
        {
            col[c] = new VisualElement();
            col[c].style.width = widths[c] + (c > 0 ? ColGap : 0); col[c].style.flexShrink = columns == 1 ? 1 : 0;
            if (c > 0) { col[c].style.borderLeftWidth = 1; col[c].style.borderLeftColor = at.Contains(c) ? Hex(Olr.Rule) : Clear; col[c].style.marginLeft = 0; col[c].style.paddingLeft = 6; col[c].style.paddingRight = 6; }
            cols.Add(col[c]);
        }
        for (int i = 0; i < groups.Count; i++) CountryOf(col[at[i]], groups[i].Nation, groups[i].Leagues);

        string say = LeagueBook.Whole ? $"Every league your save runs in full: your country first, then the strongest. The number is its players with 300+ minutes. Up to {LeaguePick.Most} leagues at once."
            : LeagueBook.Busy || LeagueBook.All.Count == 0 ? "The other leagues show here in a moment, once FM has listed them."
            : $"The leagues of the players in FM\u2019s search and of those you met. The number is a league\u2019s players with 300+ minutes. Up to {LeaguePick.Most} leagues at once.";
        var f = Lbl(box, say, 13, Fact_);
        f.style.whiteSpace = WhiteSpace.Normal; f.style.flexShrink = 0; f.style.marginTop = 4; f.style.paddingTop = 8; f.style.paddingLeft = 16; f.style.paddingRight = 16;
        f.style.borderTopWidth = 1; f.style.borderTopColor = Hex(Olr.Edge);
        LeaguesNow();
    }

    private static void CountryOf(VisualElement into, string nation, List<LeaguePick.Entry> leagues)
    {
        var r = Row(into);
        r.style.height = LineH; r.style.alignItems = Align.Center; r.style.flexShrink = 0; r.style.paddingLeft = 8; r.style.paddingRight = RowRight;
        r.style.borderLeftWidth = 3; r.style.borderLeftColor = Clear;
        if (into.childCount > 1) r.style.marginTop = GroupGap;
        var flag = new VisualElement();
        flag.style.width = FlagW; flag.style.flexShrink = 0;
        r.Add(flag);
        var from = leagues.Select(e => (e.Tag as LeagueBook.Source)?.Flag).FirstOrDefault(o => o != null);
        if (nation != "" && from != null) Faces.Crest(flag, 20, "", nation, () => from, Faces.Of.Nation);
        var n = Fill(Lbl(r, Country(nation, leagues), FontSize, Color.white, true));
        n.style.whiteSpace = WhiteSpace.NoWrap; n.style.marginRight = FactGap;
        var row = new CountryRow { Leagues = leagues, Say = Lbl(r, "", 13.5f, Being) };
        row.Say.style.whiteSpace = WhiteSpace.NoWrap; row.Say.style.flexShrink = 0;
        CountryRows.Add(row);
        Tip.Hot(r, Clear, Hex(Olr.Picked), Clear, Mark);
        Slots.Click(r, () => Took(LeaguePick.Country(leagues, RecruitStore.Picked, RecruitStore.Can), false), MenuKeep);
        Action<PointerEnterEvent> enter = _ => { row.Hot = true; Say(row); };
        Action<PointerLeaveEvent> leave = _ => { row.Hot = false; Say(row); };
        var de = DelegateSupport.ConvertDelegate<EventCallback<PointerEnterEvent>>(enter);
        var dl = DelegateSupport.ConvertDelegate<EventCallback<PointerLeaveEvent>>(leave);
        MenuKeep.Add(enter); MenuKeep.Add(leave); MenuKeep.Add(de); MenuKeep.Add(dl);
        r.RegisterCallback(de); r.RegisterCallback(dl);

        foreach (var e in leagues)
        {
            var l = Row(into);
            l.style.height = LineH; l.style.alignItems = Align.Center; l.style.flexShrink = 0; l.style.paddingLeft = 10; l.style.paddingRight = RowRight;
            l.style.borderLeftWidth = 3; l.style.borderLeftColor = Clear;
            var name = Fill(Lbl(l, e.Name, FontSize, Name_));
            name.style.whiteSpace = WhiteSpace.NoWrap; name.style.marginRight = FactGap;
            var one = new LeagueRow { Key = e.Key, El = l, Name = name, Fact = Lbl(l, "", 13.5f, Fact_) };
            one.Fact.style.whiteSpace = WhiteSpace.NoWrap; one.Fact.style.flexShrink = 0;
            LeagueRows.Add(one);
            Slots.Click(l, () => { RecruitStore.Pick(one.Key); Took(null, false); }, MenuKeep);
        }
    }

    // What a click on a country would do, while the mouse is on it
    private static void Say(CountryRow r)
    {
        try { r.Say.text = !r.Hot ? "" : LeaguePick.CountryWords(r.Leagues.Count, r.Leagues.All(e => RecruitStore.Picked.Exists(p => PeerPool.Same(p, e.Key)))); }
        catch { }
    }

    // Other leagues are ticked: the list, the button and the menu follow; the menu stays open for the next one
    private static void Took(List<string> keys, bool whole)
    {
        if (keys != null) RecruitStore.Pick(keys, whole);
        Again();
        LeaguesNow();
    }

    // The menu as things stand now: only what changed is touched, so it doesn't jump under the mouse
    private static void LeaguesNow()
    {
        if (_count == null) return;
        var picked = RecruitStore.Picked;
        string home = RecruitStore.Home;
        string count = LeaguePick.Count(picked.Count, picked.Sum(RecruitStore.Count), RecruitStore.Waiting);
        if (_count.text != count) _count.text = count;
        foreach (var c in Chips)
        {
            int lit = LeaguePick.Lit(c.Of, picked, home) ? 1 : 0;
            if (c.Was == lit) continue;
            c.Was = lit;
            Color bg = lit == 1 ? On : Hex(Olr.Bar), bd = lit == 1 ? OnEdge : Hex(Olr.EdgeStrong);
            c.El.style.backgroundColor = bg; Border(c.El, 1, bd);
            c.Text.style.color = lit == 1 ? Color.white : Name_;
            Tip.Hot(c.El, bg, lit == 1 ? Hex(Olr.Main) : Hex(Olr.Rule), bd, lit == 1 ? Hex(Olr.Accent) : Hex(Olr.MainEdge));
        }
        foreach (var r in LeagueRows)
        {
            bool on = picked.Exists(p => PeerPool.Same(p, r.Key)), able = on || RecruitStore.Able(r.Key);
            var st = RecruitStore.Of(r.Key);
            string fact = st switch { RecruitStore.State.Ready => RecruitStore.Count(r.Key).ToString(System.Globalization.CultureInfo.InvariantCulture), RecruitStore.State.Reading => "reading", RecruitStore.State.None => "no data", _ => "" };
            string now = $"{on}{able}{fact}";
            if (r.Was == now) continue;
            r.Was = now;
            r.Tick?.RemoveFromHierarchy();
            Tick_(r.El, on, able);
            r.Tick = r.El.hierarchy[r.El.hierarchy.childCount - 1];
            r.Tick.SendToBack();
            r.Tick.style.marginLeft = 0; r.Tick.style.marginRight = TickW - 18f; r.Tick.style.flexShrink = 0;
            r.Name.style.color = on ? Color.white : able ? Name_ : None_;
            r.Fact.text = fact;
            r.Fact.style.color = st == RecruitStore.State.Reading ? Being : Fact_;
            if (able) Tip.Hot(r.El, Clear, Hex(Olr.Picked), Clear, Mark); else { Tip.NotHot(r.El); r.El.style.backgroundColor = Clear; r.El.style.borderLeftColor = Clear; }
        }
        foreach (var r in CountryRows) if (r.Hot) Say(r);
    }

    // Each frame while it is open: four times a second, and drawn anew when FM has another list of leagues
    private static void LeaguesTick(float now)
    {
        if (_count == null || now - _menuAt < 0.25f) return;
        _menuAt = now;
        if (_bookSeen == LeagueBook.Version) { LeaguesNow(); return; }
        var at = _leagueView?.scrollOffset;
        var place = _menuPlace;
        CloseMenu();
        LeagueMenu(_leagues, place);
        if (at != null && _leagueView != null) _leagueView.scrollOffset = at.Value;
    }
}
