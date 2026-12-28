using System;
using System.Collections.Generic;
using SI.Bindable;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// 0.9.4: the club's own colour for what is marked as ours on Outlier's graphs (dots, columns, names, rows): the managed
// club's for our players (FM marks ours on other clubs' profiles too, seen 21 Dec), the club's own for a club. FM is asked for the colour of its header stripe, then the club's
// first and second colours (ClubInk picks and lightens); until an answer comes, Outlier's pink. A Tint is one object for as
// long as its club is known: what is drawn reads it each time, what is built with it is built again when Version moves.
// Logged as "clubtint:".
internal static class ClubTint
{
    internal sealed class Tint
    {
        public string Club = "";
        public uint MarkRgb = ClubInk.None, InkRgb = ClubInk.None;
        public Color Mark = KeyFindings.Hex(ClubInk.None), Ink = KeyFindings.Hex(ClubInk.None);   // dots and columns; text
        public bool Settled;             // every answer is in, or waited for long enough
        internal bool Any;
        internal int Left, Round;
        internal float AskedAt;
        internal readonly uint?[] Got = new uint?[3];
        internal Color Wash(float a) => new(Mark.r, Mark.g, Mark.b, a);
    }

    private const string Root = "game.GameCurrentManagerClubTeam.";
    private static readonly string[] Paths = { "Teamcontainer.TitlebarBackgroundColour", "Club.PrimaryColor", "Club.SecondaryColor" };
    private const float Wait = 1f, Again = 5f;

    private static readonly Tint _ours = new();
    private static readonly Dictionary<string, Tint> ByClub = new(StringComparer.OrdinalIgnoreCase);
    private static readonly List<(Bindings.Key, Bindings.ValueChangedCallback)> Handles = new();
    private static readonly List<Tint> Open = new();
    private static bool _stale = true;
    private static int _tries, _notes;

    internal static int Version { get; private set; }

    internal static Tint Ours => _ours;

    // A club by name: its own colour once a graph has marked it (Learn), else the managed club's.
    internal static Tint For(string club) => !string.IsNullOrEmpty(club) && ByClub.TryGetValue(club, out var t) && (t.Any || !t.Settled) ? t : _ours;

    // The managed club may have changed (a save loaded, the game moved on): asked again, the colours kept meanwhile.
    internal static void Stale() { _stale = true; _tries = 0; }

    // Each frame (with the team's name): asks what is due, settles what has waited long enough.
    internal static void Tick()
    {
        if (Charts.Count > 0) try { PaintFm(Time.realtimeSinceStartup); } catch (Exception e) { Charts.Clear(); if (_notes++ < 12) Out.Line("clubtint: FM's own graphs left pink: " + Settings.FirstLine(e.Message)); }
        if (!_stale && Open.Count == 0 && (_ours.Any || _tries >= 6)) return;
        if (Fm.B == null) return;
        float now = Time.realtimeSinceStartup;
        if ((_stale || !_ours.Any && _tries < 6) && !Open.Contains(_ours) && (_ours.AskedAt == 0f || now - _ours.AskedAt >= Again))
        {
            _stale = false;
            _tries++;
            Ask(_ours, null, Root);
        }
        for (int i = Open.Count - 1; i >= 0; i--)
            if (Open[i].Left <= 0 || now - Open[i].AskedAt >= Wait) Settle(Open[i]);
    }

    // A club a graph marks, from its point's record.
    internal static bool Knows(string club) => ByClub.ContainsKey(club);

    internal static void Learn(string club, TypedValue record)
    {
        if (string.IsNullOrEmpty(club) || record == null || ByClub.ContainsKey(club)) return;
        if (ByClub.Count > 200) ByClub.Clear();
        var t = new Tint { Club = club };
        ByClub[club] = t;
        Ask(t, record, "Team.");
    }

    // A club from its team (a Team value FM handed over, as the next opposition's team report): asked as our own is (0.10.14).
    internal static void LearnTeam(string club, TypedValue team)
    {
        if (string.IsNullOrEmpty(club) || team == null || ByClub.ContainsKey(club)) return;
        if (ByClub.Count > 200) ByClub.Clear();
        var t = new Tint { Club = club };
        ByClub[club] = t;
        Ask(t, team, "");
    }

    // ---- FM's own small scatters (a player's Performance Data): Outlier does not draw those, and the skin marks our players in
    // its pink, a style sheet's one colour for every club. Their dots get the club's here, once FM has made them (0.9.9).
    private static readonly List<(FM.UI.FMScatterChart Chart, float Until)> Charts = new();
    private static readonly List<VisualElement> Painted = new();
    private static float _paintAt;

    internal static void Watch(FM.UI.FMScatterChart ch)
    {
        if (ch == null || Expand.DataHubSwitch != null || Projection.Owns(ch)) return;
        float until = Time.realtimeSinceStartup + 4f;
        for (int i = 0; i < Charts.Count; i++) if (Charts[i].Chart.Pointer == ch.Pointer) { Charts[i] = (Charts[i].Chart, until); return; }
        if (Charts.Count < 40) Charts.Add((ch, until));
    }

    private static void PaintFm(float now)
    {
        if (now < _paintAt) return;
        _paintAt = now + 0.2f;
        for (int i = Painted.Count - 1; i >= 0; i--)
        {
            var e = Painted[i];
            if (e.panel == null) Painted.RemoveAt(i);
            else if (!e.ClassListContains(OwnDot)) { e.style.backgroundColor = StyleKeyword.Null; Painted.RemoveAt(i); }   // FM gave the dot to another
        }
        for (int i = Charts.Count - 1; i >= 0; i--)
        {
            var (ch, until) = Charts[i];
            if (now > until) { Charts.RemoveAt(i); continue; }
            if (ch.panel == null || !_ours.Any) continue;
            var pts = ch.ChartData?.DataPoints;
            if (pts == null) continue;
            for (int k = 0; k < pts.Count; k++)
            {
                VisualElement dot = null;
                try { var e = pts[k]?.ChartPoint?.m_element; if (e != null) dot = e.ClassListContains(OwnDot) ? e : e.Q((string)null, OwnDot); } catch { }
                if (dot == null || Painted.Exists(q => q.Pointer == dot.Pointer)) continue;
                dot.style.backgroundColor = _ours.Mark;
                Painted.Add(dot);
            }
        }
    }

    private const string OwnDot = "scattergraph_simple_geometry_highlighted";

    private static void Ask(Tint t, TypedValue from, string root)
    {
        t.AskedAt = Time.realtimeSinceStartup;
        t.Left = Paths.Length;
        int round = ++t.Round;
        var had = new bool[Paths.Length];
        if (!Open.Contains(t)) Open.Add(t);
        for (int i = 0; i < Paths.Length; i++)
        {
            int k = i;
            void Sink(TypedValue v)
            {
                if (round != t.Round) return;
                var c = v == null ? null : Kits.Parse(v, out _);
                if (c is { a: < 0.05f }) c = null;     // an empty colour
                t.Got[k] = c is { } x ? Rgb(x) : null;
                if (!had[k]) { had[k] = true; t.Left--; }
                else if (!Open.Contains(t)) Open.Add(t);   // FM changed its answer: settled again
            }
            try
            {
                if (from == null) Fm.Once(root + Paths[i], Sink);
                else Handles.Add(Fm.Request(from, root + Paths[i], Sink));
            }
            catch (Exception e) { t.Left--; if (_notes++ < 12) Out.Line($"clubtint: {root}{Paths[i]}: {Settings.FirstLine(e.Message)}"); }
        }
    }

    private static void Settle(Tint t)
    {
        Open.Remove(t);
        bool first = !t.Settled;
        t.Settled = true;
        if (t == _ours) ThemeUi.Ours(t.Got);
        uint? pick = ClubInk.Pick(t.Got);
        if (pick is { } c)
        {
            t.Any = true;
            uint mark = ClubInk.Lift(c, ClubInk.MarkRatio), ink = ClubInk.Lift(c, ClubInk.InkRatio);
            if (mark != t.MarkRgb || ink != t.InkRgb)
            {
                t.MarkRgb = mark; t.InkRgb = ink; if (t == _ours) { Sheet.UsMark = mark; Sheet.UsInk = ink; }
                t.Mark = KeyFindings.Hex(mark); t.Ink = KeyFindings.Hex(ink);
                first = true;
            }
        }
        if (!first) return;
        Version++;
        static string H(uint? x) => x is { } q ? "#" + q.ToString("X6") : "none";
        if (_notes++ < 12)
            Out.Line($"clubtint: {(t == _ours ? "our club" : "'" + t.Club + "'")}: header {H(t.Got[0])}, first {H(t.Got[1])}, second {H(t.Got[2])} -> marks #{t.MarkRgb:X6}, text #{t.InkRgb:X6} ({(Time.realtimeSinceStartup - t.AskedAt) * 1000f:0} ms{(t.Left > 0 ? $", {t.Left} never answered" : "")})");
        if (Handles.Count > 60 && Open.Count == 0) Fm.Release(Handles);
    }

    private static uint Rgb(Color c)
    {
        static uint B(float x) => (uint)Math.Clamp((int)Math.Round(x * 255f), 0, 255);
        return B(c.r) << 16 | B(c.g) << 8 | B(c.b);
    }
}
