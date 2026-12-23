using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using SI.Bindable;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;
using static Outlier.KeyFindings;
using static Outlier.OppPlan.Col;

namespace Outlier;

// "How they might line up" down the right of a team report's Overview (the next opposition's above all).
// 0.10.5 (WTS idea 18) to 0.10.16: "How they line up", the team's shapes this season, right of the page's lowest row.
// 0.10.18 (Nathan 22 Dec 20:31 on 0.10.16: "Jittery load. I don't like the unused block in the middle of the screen.
// Redraw the screen and give me an idea of how they might line up"; 20:42 "Build it as drawn": Fm Skin/screens/opposition/
// v2-overview-before-and-after.png): the page's tiles end at column 21 (opposition.py) and this is the 6 x 8 column after
// them, top to bottom:
//  * the expected shape and its share of minutes this season;
//  * FM's expected eleven on a pitch, attacking upwards (FM's Team Report > Expected team: Team.TeamReportExpectedTactic,
//    which FM answers only with the team the report is for, TeamRequestingReport, and InPossession given by name): each
//    man his picture with FM's hover icon beside it and his shirt name under it, placed by OppPlan.LineUp; an injured man
//    has a red cross, and the line under the pitch names him and what is wrong;
//  * their shapes this season: FM's Formation Analysis lists (Team.ExpectedFormations.FormationsUsed), the three they used
//    most with the ball (share of minutes, clear-cut chances made a 90) and without it (chances let in a 90).
// 0.10.23 (Nathan 23 Dec 00:17 on 0.10.22, the first time he saw it: "Cleaner, player hovers needed, key players
// highlighted"): the position letters lay on the names, "MINUTES" met "CCC AGST /90" and the 84% stood twice; the numbered
// discs became pictures, the letters, bars, row lines and the caption "Shapes this season" went. Key men: FM's own three
// (its Notable Players tile), ringed in gold, with what they lead in under the name (screens/opposition/v3-line-up-options.png, A).
// 00:29, his answer to the drawing: "Show what each player leads in, with the key players highlighted for note. Each player
// should have a hover able icon to see further data": under each of the others what he is first of the team in ("Most
// tackles"), else, quieter, the measure he stands highest in in his league ("Tackles 91st"), else his minutes; from
// Outlier's own measures (League), which are there in the first frame for a team of our league; the tooltips have the rest.
// Loading (Nathan: "Jittery load"; "these screens should all be instant"): the page FM opens is held until this is built
// (Fade.Await, PageReveal.PartCap at most), the asks go out at once (Idle.ForPage), nothing fades on its own inside the held
// page, and what was read for a team is kept for the session: the page again is drawn in its first frames. Should FM answer
// later than the page can be held, the column stands in its place with its caption from the page's first frame, then with
// the passing move (Loader), and its contents come in softly once: no empty column, nothing that jumps.
// Shown only where the free column is at least MinW x MinH (none at 16:9); a fault takes it away for the session.
// [Views] NextOpposition. Log: "oppshape:".
internal static class OppShape
{
    private const string TileName = "TeamReportManagerInformation";   // a tile only the team report's Overview has
    public static bool Wants(string nm) => nm == TileName;
    private const float MinW = 370f, MinH = 600f;
    private const int MaxUp = 16;   // layers looked at over the grid

    private sealed class Man
    {
        public string Shirt = "", Why = "";
        public readonly Named P = new();   // his name with FM's link in it, and FM's player (the picture, the hover card)
        public string Name => P.Name;
        public int Pos, No;
        public bool Hurt;
        public readonly List<(OppPlan.Lead What, double Value)> Leads = new();   // what he leads them in (Eleven)
        public Fact Has;                      // what Outlier's own measures say of him (Judge); null: not read
        public Label Line; public float Room; // the line under his name, and its width
        public string Shown => Shirt != "" ? Shirt : Name.Split(' ').LastOrDefault() ?? "";
    }

    // A man on Outlier's measures (League.Measures): those he is first of the team in, the one he stands highest in in his league
    private sealed class Fact
    {
        public readonly List<(int I, float V)> Tops = new();
        public int Of, Best = -1, Pct, Mins = -1;   // Of: the men of the team compared
        public int? Score;
        public string Peers = "";
        public bool Few, Waits;                     // too few minutes; his league is being read
    }

    private sealed class Leader { public OppPlan.Lead What; public Named P = new(); public double Value; }

    // what the column draws, kept for the session by team
    private sealed class Facts
    {
        public string Team = "", Expected = "", From = "";   // From: which of FM's two expected elevens this is
        public readonly List<Man> Eleven = new();
        public readonly List<OppPlan.Shape> With = new(), Without = new();
        // their top scorer, most assists and best average rating (FM's Notable Players tile's three)
        public readonly List<Leader> Lead = new();
        // the men with a place and a name; Whole: all eleven (what the reading waits for); ElevenIn: enough to draw (a place
        // FM leaves without a player is left out of the pitch)
        public List<Man> Men => Eleven.Take(11).Where(m => Spots.Line(m.Pos).Row >= 0 && m.Shown != "").ToList();
        public bool Whole => Men.Count == 11;
        public bool ElevenIn => Men.Count >= 9;
        public string Sig() => string.Join("|", new[] { Team, Expected }
            .Concat(Eleven.Take(11).Select(m => $"{m.Pos},{m.No},{m.Shirt},{m.Name},{m.Hurt},{m.Why},{(m.P.Ref != null ? 1 : 0)}"))
            .Concat(Lead.Select(l => $"k{(int)l.What},{l.P.Name},{l.Value}"))
            .Concat(With.Select(s => $"w{s.Name},{s.Min},{s.Starts},{s.Ccc}")).Concat(Without.Select(s => $"o{s.Name},{s.Min},{s.Ccc}")));
    }
    private static readonly Dictionary<string, Facts> Seen = new(StringComparer.Ordinal);

    private static VisualElement _tile, _grid, _host, _root, _body, _off;
    private static TypedValue _team, _ours;
    private static ClubAsk _a;
    private static ClubAsk.Place _at;
    private static Facts _f, _shown;             // what is being read; what is on screen (the session's reading, or _f)
    private static string _drawn;                 // the facts on screen (Facts.Sig), null before the first build
    private static int _notes, _state, _builds, _tintVer = -1;   // _state: 0 nothing asked, 1 asked, 2 settled, -1 no room, -2 no team
    private static float _since, _next, _askedAt, _noRoomSince = -1f;
    private static bool _broken, _done, _oursAsked, _framed, _waiting, _second;
    private static int _faults;
    private static int _read;                     // the answers in when they were last looked at (ClubAsk.Version)
    private const float FrameAt = 0.25f, WaitAt = 0.6f;   // after the page's opening: the empty frame (the page is still held), the passing move
    private static Rect _rect;
    private static readonly List<object> Keep = new();
    private static readonly List<(VisualElement Disc, Label No)> Discs = new();

    private static void Note(string s) { if (_notes++ < 24) Out.Line("oppshape: " + s); }

    // For the build after 0.11: OppReport's page draws the eleven and the shapes itself, and has them read here. While it is up nothing of
    // the column is made; Version tells it that something is new, Give hands it over. Should it give the page back to FM's tiles, the
    // column comes as it did in 0.11.
    public static bool Quiet { get; private set; }
    public static int Version { get; private set; }
    public static bool Known => _shown != null;
    public static bool In => _done || _tile == null;
    public static bool Broken => _broken;
    public static bool Failed => _broken || Quiet && _tile == null && _off != null;     // it fell over the page
    private static string _toldAs = "";

    // hold: FM's page waits for the eleven too, so that it doesn't come onto the pitch in view. Not when the page is drawn from what was
    // read before: that is there at once.
    public static void Read(VisualElement tile, bool again, bool hold)
    {
        if (again) Drop();
        _off = null;
        Quiet = true;
        Notice(tile, hold);
    }
    // Outlier's page went: nothing is read for it any more
    public static void Rest() { if (!Quiet) return; Quiet = false; Drop(); _off = null; }

    // What is known by now, for OppReport's page
    public static void Give(ReportFacts to)
    {
        to.Men.Clear();
        if (_shown == null) return;
        var f = _shown;
        to.With = OppPlan.Order(f.With); to.Without = OppPlan.Order(f.Without);
        to.Shape = f.Expected != "" ? f.Expected : to.With.Count > 0 ? to.With[0].Name : "";
        if (!f.ElevenIn) return;
        foreach (var m in f.Men)
        {
            var tip = ManTip(m);
            var rows = tip.Rows.ToList();
            if (tip.Note != null) rows.Add(("", tip.Note));
            to.Men.Add(new Likely { P = m.P, Shown = m.Shown, Pos = m.Pos, Key = m.Leads.Count > 0, Hurt = m.Hurt, Said = Said(m), Tip = rows });
        }
    }

    // the line under a man from its fullest wording to its shortest (Words picks one for the column)
    private static string[] Said(Man m)
    {
        if (m.Leads.Count > 0) return OppPlan.KeySaid(m.Leads);
        var h = m.Has;
        if (h == null || h.Waits) return Array.Empty<string>();
        if (h.Tops.Count > 0) { var x = League.Measures[h.Tops[0].I]; return OppPlan.LeadSaid(x.Key, x.Label); }
        if (h.Best >= 0) { var x = League.Measures[h.Best]; return OppPlan.BestSaid(x.Key, x.Label, h.Pct); }
        return h.Mins < 0 ? Array.Empty<string>() : new[] { h.Mins.ToString("#,0", CultureInfo.InvariantCulture) + (h.Mins == 1 ? " minute" : " minutes") };
    }

    private static void Tell()
    {
        string now = _shown == null ? "" : _shown.Sig() + string.Join("|", _shown.Men.Select(m => $"{string.Join("/", Said(m))}{m.Has?.Mins}{m.Has?.Score}{m.Has?.Peers}"));
        if (now == _toldAs) return;
        _toldAs = now; Version++;
    }

    // The column's facts without the column
    private static void Take(Facts f)
    {
        _shown = f;
        var men = f.Men;
        if (f.ElevenIn)
        {
            Keys(f, men);
            var team = Squad(f, out bool ours);
            if (team != null) Judge(f, team, ours, false);
        }
        _judged = -1;
        _drawn = f.Sig();
        _done = true;
        Tell();
    }

    public static void Notice(VisualElement tile, bool hold = true)
    {
        if (_broken) return;
        if (_tile != null && _tile.Pointer == tile.Pointer && _tile.panel != null) return;
        if (_off != null && _off.Pointer == tile.Pointer && _off.panel != null) return;   // it failed on this page
        _off = null;
        Drop();
        _tile = tile;
        _since = Time.realtimeSinceStartup;
        _next = 0;
        // FM's page is held until the column is drawn, or there is none to draw (PartCap at most)
        var me = tile;
        if (hold) Fade.Await(tile, () => _broken || _done || _tile == null || _tile.Pointer != me.Pointer);
    }

    // the teams of other leagues as read for their page (Outlier's own read has our league's), by name
    private static readonly Dictionary<string, List<League.Known>> Squads = new(StringComparer.Ordinal);
    private static ClubAsk _b;                    // that read
    private static OtherLeagues.Whose _whose;     // and the league those players are ranked in
    private static readonly List<(Bindings.Key, Bindings.ValueChangedCallback)> WhoseAsks = new();
    private static int _judged = -1;              // League.Reads when the men were last judged for good; -1: still to do
    private static float _judgeFrom, _judgeAt, _squadAt;
    private static bool _judgeNoted;
    private const float JudgeFor = 15f;           // seconds a man waits for his league's figures, then his minutes stand

    // Another save: its teams and players are other ones under the same names, and FM's players kept here are gone (0.10.23;
    // up to 0.10.22 a team read in the last save was drawn from it first)
    public static void NewSave() { Drop(); Seen.Clear(); Squads.Clear(); }

    private static void Drop()
    {
        _a?.End(); _a = null; _at = null;
        _b?.End(); _b = null; _whose = null; Fm.Release(WhoseAsks);
        _judged = -1; _judgeFrom = _judgeAt = _squadAt = 0; _judgeNoted = false;
        try { _root?.RemoveFromHierarchy(); } catch { }
        _tile = _grid = _host = _root = _body = null; _team = _ours = null; _f = _shown = null; _drawn = null;
        _state = 0; _builds = _read = 0; _rect = default; _done = _oursAsked = _framed = _waiting = _second = false; _noRoomSince = -1f; _tintVer = -1;
        Keep.Clear(); Discs.Clear(); _toldAs = "";
    }

    public static void Tick(float now)
    {
        if (_tile == null) return;
        try
        {
            if (_tile.panel == null) { Drop(); return; }
            if (_a != null && !_a.Empty) _a.Pump(Idle.ForPage());
            if (_b != null && !_b.Empty) _b.Pump(Idle.ForPage(SquadMs));
            if (now < _next) return;
            // every frame until it is drawn, then 4 a second (a resize, late answers, the club's colour)
            _next = now + (_drawn == null && _state >= 0 ? 0f : 0.25f);
            if (_root != null && _root.panel == null) { var t = _tile; Drop(); _tile = t; return; }
            if (!Quiet && !Place(now)) return;
            Read(now);
            if (_drawn == null && !Quiet) Waiting(now);
            if (_drawn != null && !Quiet && _tintVer != ClubTint.Version) Recolour();
            if (_drawn != null) Figures(now);
        }
        catch (Exception e)
        {
            // off this page; off for the session only at the third fault (0.10.20's club page was gone for the session over one)
            _broken = ++_faults >= 3;
            try { _root?.RemoveFromHierarchy(); } catch { }
            _a?.End(); _b?.End();
            _done = true; _off = _tile; _tile = null;
            Out.Line($"oppshape: {(_broken ? "off for this session" : "off this page")}: " + Hover.FirstLine(e.Message));
        }
    }

    // The free column right of the page's tiles (OppPlan.FreeColumn); the panel kept on it (FM's grid lays out after the
    // screen opens and again at a resize).
    private static bool Place(float now)
    {
        _grid ??= _tile.hierarchy.parent;
        if (_grid == null) return false;
        // FM's tiles stand in #GridLayoutElementContent, which is only as wide as its columns (20 of the page's 25 beside the
        // side list; 0.10.20 looked for room inside it: "no free column", with 400 units empty beside it), and the scroll
        // view's content over it is the page's width (run 0.8.1's dump w18opp.txt). On other pages FM's scroll view is as
        // narrow as the grid, so the first layer with the room is looked for.
        var gl = _grid.layout;
        if (float.IsNaN(gl.width) || gl.width < 100) return false;
        var tiles = new List<(float X, float Y, float W, float H)>();
        for (int i = 0; i < _grid.hierarchy.childCount; i++)
        {
            var c = _grid.hierarchy[i];
            if (c.resolvedStyle.display == DisplayStyle.None) continue;
            var r = c.layout;
            if (float.IsNaN(r.width) || r.width < 20 || r.height < 20) continue;
            tiles.Add((r.x, r.y, r.width, r.height));
        }
        if (tiles.Count < 3) return false;   // FM hasn't laid the page out yet
        var over = new List<VisualElement>(); var layers = new List<(float X, float Y, float W)>();
        float ox = gl.x, oy = gl.y;
        for (var e = _grid.hierarchy.parent; e != null && layers.Count < MaxUp; e = e.hierarchy.parent)
        {
            var l = e.layout;
            // from here up FM changes between the page's tabs: a panel put there could stay over another tab
            string type = e.GetIl2CppType().Name;
            if (type.Contains("Switch") || type.Contains("MultiGrid")) break;
            over.Add(e); layers.Add((ox, oy, l.width));
            ox += l.x; oy += l.y;
        }
        var free = OppPlan.FreeLayer(tiles, layers, MinW, MinH);
        if (free == null)
        {
            if (_root != null) _root.style.display = DisplayStyle.None;
            if (_noRoomSince < 0) _noRoomSince = now;
            // a grid still settling is not "no room": given up once it has been so for 0.3 s
            if (now - _noRoomSince > 0.3f && _state != -1)
            {
                Note($"no free column right of the tiles ({tiles.Count} tiles to {tiles.Max(t => t.X + t.W):0}, grid {gl.width:0} x {gl.height:0}; over it, width @ the grid's left: {string.Join(", ", layers.Select(l => $"{l.W:0} @ {l.X:0}"))}): nothing shown");
                _state = -1; _done = true;
            }
            return false;
        }
        _noRoomSince = -1f;
        if (_state == -1) _state = 0;
        var (at, x, y, w, h) = free.Value;
        var rect = new Rect(x, y, w, h);
        _host = over[at];
        if (_root == null) Mount();
        else if (_root.hierarchy.parent == null || _root.hierarchy.parent.Pointer != _host.Pointer) _host.hierarchy.Add(_root);   // FM's layers got their widths since
        if (rect != _rect)
        {
            bool moved = _rect != default;
            _rect = rect;
            _root.style.left = rect.x; _root.style.top = rect.y; _root.style.width = rect.width; _root.style.height = rect.height;
            Note($"placed at {rect.x:0},{rect.y:0} {rect.width:0}x{rect.height:0} right of the tiles ({tiles.Count} tiles; in {_host.GetIl2CppType().Name} #{_host.name}, {layers[at].W:0} wide, {at + 1} over the grid of {gl.width:0})");
            if (moved && _shown != null) Build(_shown, now);   // a resize: drawn again for the new height
        }
        if (_drawn != null || _framed) _root.style.display = DisplayStyle.Flex;
        return true;
    }

    private static void Mount()
    {
        BlackBox.Made("oppshape");
        _root = new VisualElement { name = "olr-opp-shape" };
        var s = _root.style;
        s.position = Position.Absolute;
        s.backgroundColor = Base;
        Border(_root, 1f, LineStrong);   // it stands among FM's outlined tiles
        Radius(_root, 6);
        s.paddingLeft = PadX; s.paddingRight = PadX; s.paddingTop = PadY; s.paddingBottom = PadY;
        s.overflow = Overflow.Hidden;
        s.display = DisplayStyle.None;   // until drawn
        s.flexDirection = FlexDirection.Column;
        var cap = Row(_root);
        cap.style.height = CapH; cap.style.alignItems = Align.Center; cap.style.flexShrink = 0;
        var t = Lbl(cap, "HOW THEY MIGHT LINE UP", 14, Soft, true);
        t.style.letterSpacing = 1.2f; t.style.flexGrow = 1;
        _body = new VisualElement();
        _body.style.flexGrow = 1; _body.style.flexDirection = FlexDirection.Column;
        _root.Add(_body);
        _host.hierarchy.Add(_root);
    }

    // Nothing to draw yet: the frame with its caption by the time the held page is shown, the passing move if it goes on.
    private static void Waiting(float now)
    {
        if (_state < 0) { if (_framed) { _framed = false; _root.style.display = DisplayStyle.None; } return; }
        if (!_framed && now - _since > FrameAt) { _framed = true; _root.style.display = DisplayStyle.Flex; }
        if (!_waiting && now - _since > WaitAt) { _waiting = true; Loader.Wait(_body, "Reading their expected team\u2026", 264f, true); }
    }

    // ---- reading ------------------------------------------------------------------------------------------------------

    private static void Read(float now)
    {
        if (_state == 0)
        {
            _team = Fm.Context(_tile, "team", out var where, true);
            if (_team == null)
            {
                if (now - _since > 5f) { Note("no team above the tile: nothing shown"); _state = -2; _done = true; }
                return;
            }
            // the team the report is for (ours): FM's own expected-team tile reads it from the page, else from the manager
            _ours ??= Fm.Context(_tile, "teamrequestingreport", out _, true);
            if (_ours == null && !_oursAsked)
            {
                _oursAsked = true;
                Fm.Once("game.GameCurrentManager.team", v => { try { if (v?.Get() != null) _ours ??= Fm.Rewrap(v); } catch { } });
            }
            if (_ours == null && now - _since < 0.5f) return;
            Start(where, now);
            return;
        }
        if (_a == null || !_a.Empty) return;
        // answers that came after it was drawn (an injury's name, a late figure): drawn again where they change anything
        if (_state == 2 && _read != _a.Version) { _read = _a.Version; if (_drawn != _f.Sig() && (_f.Whole || !_shown.ElevenIn)) { Build(_f, now); if (_f.Team != "") Seen[_f.Team] = _f; } }
        if (_state != 1) return;
        if (!_second && _f.From == "" && now - _askedAt > 0.2f)
        {
            _second = true;
            Expected("ExpectedTactic");
            Note("no expected eleven from the team report after 0.2 s: the team's own expected one asked too");
            return;
        }
        // in: everything asked, or the eleven and the shapes with nothing more coming, or 2 s
        if (!_a.Settled(now, _f.Whole && _f.With.Count + _f.Without.Count > 0, 2f)) return;
        _state = 2; _read = _a.Version;
        if (_f.Team != "" && _f.ElevenIn) Seen[_f.Team] = _f;
        Note($"in after {now - _since:0.00} s ({_a.Count} asks; still open: {_a.Missing}): eleven {(_f.ElevenIn ? "in, from " + _f.From : $"not in ({_f.Eleven.Count} rows)")}, "
            + $"expected {(_f.Expected != "" ? _f.Expected : "-")}, {_f.With.Count} shapes with the ball, {_f.Without.Count} without");
        // this session's earlier reading stays on screen if FM gave no eleven this time
        if (_drawn != _f.Sig() && (_f.ElevenIn || _shown == null || !_shown.ElevenIn)) Build(_f, now);
        else _done = true;
    }

    private static void Start(string where, float now)
    {
        _f = new Facts();
        var f = _f;
        _a = new ClubAsk("oppshape");
        _at = PlaceFor(_team, _ours);
        _a.At = null;   // the formations lists are answered from the team alone (0.10.5 on)
        _a.Text(_team, "Name", s =>
        {
            if (s == "" || f.Team != "") return;
            f.Team = s;
            ClubTint.LearnTeam(s, _team);
            // read before: drawn at once, and again only if what comes now differs
            if (_drawn == null && Seen.TryGetValue(s, out var old) && f == _f) { Note($"{s}: drawn from this session's reading"); Build(old, Time.realtimeSinceStartup); }
        });
        Expected("TeamReportExpectedTactic");
        // who leads them in what: the key men (the club page asks the same of FM; Whole does not wait for them)
        foreach (var (what, path) in new[] { (OppPlan.Lead.Goals, "TopGoalscorerPlayer"), (OppPlan.Lead.Assists, "MostAssistsPlayer"), (OppPlan.Lead.Rating, "HighestAverageRatingPlayer") })
        {
            var l = new Leader { What = what };
            f.Lead.Add(l);
            _a.Named(_team, path + ".Player", l.P, at: _at);
            _a.Ask(_team, path + ".StatValue", v => { double n = ClubAsk.Number(v); l.Value = double.IsNaN(n) || n < 0 ? 0 : n; }, true, _at);
        }
        _a.List(_team, "ExpectedFormations.FormationsUsed.InPossessionFormations", rows => Shapes(rows, f.With, true), true, null, 16);
        _a.List(_team, "ExpectedFormations.FormationsUsed.OutPossessionFormations", rows => Shapes(rows, f.Without, false), true, null, 16);
        _state = 1; _askedAt = now;
        Note($"team from {where}, {(_ours != null ? "with" : "WITHOUT")} the team the report is for: expected eleven and formations asked");
    }

    // FM's expected shape and eleven. of: TeamReportExpectedTactic (FM's own Expected team tile), or ExpectedTactic, which
    // needs one thing less and is asked only if FM gives the first no players. The first that has an eleven is kept.
    // A row's Position is FM's position number: its tactics panel turns the same list's numbers into places with
    // FMPositionHelper.PosMaskToPosID, whose bits are Spots' (left and right of the middle too).
    private static void Expected(string of)
    {
        var f = _f; var a = _a;
        a.Text(_team, of + ".FormationType", s => { if (f.Expected == "") f.Expected = s; }, true, _at);
        a.List(_team, of + ".Players", rows =>
        {
            if (rows.Count < 11 || f.From != "" && f.From != of) return;
            f.From = of;
            f.Eleven.Clear();
            foreach (var row in rows.Take(11))
            {
                var m = new Man();
                f.Eleven.Add(m);
                a.Ask(row, "Position", v => m.Pos = Spot(v), true, _at);
                a.Text(row, "Player.ShirtName", s => m.Shirt = s, true, _at);
                a.Named(row, "Player", m.P, at: _at);
                a.Num(row, "Player.SquadNumber", n => m.No = (int)n, true, _at);
                var r0 = row;
                a.Ask(row, "Player.IsInjured", v =>
                {
                    if (!ClubAsk.Yes(v) || m.Hurt) return;
                    m.Hurt = true;
                    a.Text(r0, "Player.CurrentInjury.InjuryDescription", s => m.Why = s, true, _at);
                }, true, _at);
            }
        }, true, _at, 16);
    }

    // FM answers the expected eleven only where it finds the team, the team the report is for and the side of the ball by
    // name (tools/fm-names/reference-contexts.txt: TeamReportExpectedTactic(TeamRequestingReport, InPossession))
    private static ClubAsk.Place PlaceFor(TypedValue team, TypedValue ours)
    {
        var p = new ClubAsk.Place();
        var ball = TypedValue.Create(true);
        foreach (var v in new[] { team, ours, ball }) if (v != null) p.Held.Add(v);
        p.Key = Fm.Place((name, e) => Note($"{name} set, but: {Hover.FirstLine(e.Message)}"), ("team", team), ("teamrequestingreport", ours), ("inpossession", ball));
        return p;
    }

    private static int Spot(TypedValue v)
    {
        double n = ClubAsk.Number(v);
        return double.IsNaN(n) ? Spots.Mask(ClubAsk.Str(v)) : (int)n;
    }

    private static void Shapes(List<TypedValue> rows, List<OppPlan.Shape> into, bool ball)
    {
        into.Clear();
        foreach (var row in rows)
        {
            var s = new OppPlan.Shape();
            into.Add(s);
            float F(double d) => double.IsNaN(d) || double.IsInfinity(d) ? float.NaN : (float)d;
            _a.Text(row, "FormationType", t => s.Name = t);
            _a.Ask(row, "FormationUsedMinutes", v => s.Min = F(ClubAsk.Number(v)));
            if (ball) _a.Ask(row, "FormationStarted", v => s.Starts = F(ClubAsk.Number(v)));
            _a.Ask(row, "ChancesCreated", v => s.Ccc = F(ClubAsk.Number(v)));
        }
    }

    // ---- what each man leads in (Nathan 23 Dec 00:29) -------------------------------------------------------------------

    private const double SquadMs = 2.0;   // a frame, for a team outside our league (about 600 asks: the page is up by then)
    private static readonly int[] Volume = League.Measures.Select(m => m.Key.EndsWith("%") && m.Key != "Sv%" ? Array.FindIndex(League.Measures, x => x.Key == m.Key.TrimEnd('%')) : -1).ToArray();

    private static League.Known Find(Man m, List<League.Known> team)
    {
        League.Known hit = null;
        foreach (var k in team)
        {
            if (!string.Equals(k.Name, m.Name, StringComparison.OrdinalIgnoreCase)) continue;
            if (hit != null) return null;   // two of that name
            hit = k;
        }
        return hit;
    }

    // The team as Outlier has it: our league's by its own read, else as read for this page. Null: not yet.
    private static List<League.Known> Squad(Facts f, out bool ours)
    {
        ours = false;
        if (!League.Ready || f.Team == "") return null;
        var l = League.TeamPlayers(f.Team);
        // that it is this team and not one named alike: most of the eleven are in it
        if (l != null && f.Men.Count(m => Find(m, l) != null) >= 6) { ours = true; return l; }
        return Squads.TryGetValue(f.Team, out var o) ? o : null;
    }

    // Fills each man's facts from the team's figures; false: something is still to come (their league's figures)
    private static bool Judge(Facts f, List<League.Known> team, bool ours, bool last)
    {
        int nm = League.Measures.Length;
        var men = f.Men;
        var rated = new List<OppPlan.Rated>(team.Count);
        var tpls = new List<League.Template>(team.Count);
        foreach (var k in team)
        {
            var v = ours ? k.Values : League.Trusted(k.Values);   // our league's read has that done
            var t = Hover.Template(v);
            float mins = v[nm + 1];
            tpls.Add(t);
            rated.Add(new OppPlan.Rated { V = v, W = t?.W, Keeper = t != null && t.Short == "GK", Mins = float.IsNaN(mins) || float.IsInfinity(mins) ? -1 : (int)mins });
        }
        int of = rated.Count(r => r.W != null && r.Mins >= League.MinMinutes);
        bool all = true;
        foreach (var m in men)
        {
            var k = Find(m, team);
            int at = k == null ? -1 : team.IndexOf(k);
            if (at < 0) { m.Has = null; continue; }
            var r = rated[at]; var t = tpls[at];
            var h = new Fact { Mins = r.Mins, Of = of, Few = t == null || r.Mins < League.MinMinutes };
            if (!h.Few)
            {
                foreach (int i in OppPlan.Tops(at, rated, Volume)) h.Tops.Add((i, r.V[i]));
                // a player of another league needs his league's figures for a percentile: read for those who have nothing else
                PeerPool pool = null;
                if (ours) pool = League.Home;
                else if (h.Tops.Count == 0 && m.Leads.Count == 0 && !last)
                {
                    _whose ??= OtherLeagues.Ask(k.Src, WhoseAsks);
                    pool = OtherLeagues.For(_whose, t);
                    if (pool == null) { h.Waits = true; all = false; }
                }
                if (pool != null)
                {
                    var pct = new int?[nm];
                    for (int i = 0; i < nm; i++) if (t.W[i] > 0) pct[i] = League.Pct(t, i, r.V[i], pool);
                    (h.Best, h.Pct) = OppPlan.Best(t.W, pct);
                    h.Score = League.Score(t, r.V, null, pool)?.score;
                    h.Peers = Guards.PeerPhrase(League.Peers(t, pool), t.Short, pool.League, pool.Ours, League.MinMinutes);
                }
            }
            // his league read anew while he is on screen, or not answered this time: what it said last stands
            if (!ours && !h.Few && h.Tops.Count == 0 && h.Best < 0 && m.Has is { Best: >= 0 }) continue;
            m.Has = h;
        }
        return all;
    }

    // After the column is drawn: whatever wasn't in yet (our league read some seconds after a load; a team of another
    // league), put on the lines kept free for it. Nothing moves.
    private static void Figures(float now)
    {
        if (_shown == null || !_shown.ElevenIn || !League.Ready || _judged == League.Reads || now < _judgeAt) return;
        _judgeAt = now + 0.2f;
        var f = _shown;
        if (f.Team == "" || f.Men.All(m => m.Name == "")) return;
        if (_judgeFrom == 0) _judgeFrom = now;
        var team = Squad(f, out bool ours);
        if (!ours && _b == null && _squadAt == 0) ReadSquad(f.Team, now);
        if (_b != null && _b.Empty && (_b.AllIn || _b.Settled(now, true, 4f) || now - _squadAt > 8f))
        {
            var l = _squad;
            _b.End(); _b = null;
            foreach (var k in l) for (int i = 0; i < k.Values.Length; i++) if (float.IsNaN(k.Values[i])) k.Values[i] = float.NegativeInfinity;
            l.RemoveAll(k => k.Name == "");
            if (l.Count >= 11) Squads[f.Team] = team = l;
        }
        bool last = now - _judgeFrom > JudgeFor;
        if (team == null) { if (last) _judged = League.Reads; return; }
        bool done = Judge(f, team, ours, last) && _b == null;
        foreach (var m in f.Men) Say(m, true);
        if (Quiet) Tell();
        if (!done) return;
        _judged = League.Reads; _judgeFrom = 0;
        if (_judgeNoted) return;
        _judgeNoted = true;
        Note($"figures {now - _since:0.00} s after the page, {(ours ? "from our league's read" : $"{team.Count} players asked")}: {Told(f)}");
    }

    private static List<League.Known> _squad;
    private static void ReadSquad(string name, float now)
    {
        _squadAt = now;
        var into = _squad = new List<League.Known>();
        var b = _b = new ClubAsk("oppsquad");
        b.List(_team, "Players", rows =>
        {
            if (into.Count > 0) return;
            foreach (var p in rows)
            {
                var row = new float[League.Fields.Length];
                Array.Fill(row, float.NaN);
                var k = new League.Known { Name = "", Team = name, Values = row, Src = p };
                into.Add(k);
                b.Text(p, "Name", s => k.Name = s);
                for (int i = 0; i < row.Length; i++)
                {
                    int at = i;
                    b.Ask(p, League.Fields[i], v => { float x = (float)ClubAsk.Number(v); row[at] = float.IsNaN(x) ? float.NegativeInfinity : x; });
                }
            }
        }, true, null, 40);
    }

    private static string Told(Facts f) => string.Join(", ", f.Men.Select(m => $"{m.Shown} {(m.Leads.Count > 0 ? "KEY " + OppPlan.Leads(m.Leads, 400f).Text : Words(m, 400f).Text)}"));

    // The words under a man: what he is their key man for, in gold; else what he leads the team in; else, quieter, the
    // measure he stands highest in in his league; else his minutes
    private static (string Text, float Size, Color Ink) Words(Man m, float room)
    {
        if (m.Leads.Count > 0) { var (t, z) = OppPlan.Leads(m.Leads, room); return (t, z, KeyInk); }
        var h = m.Has;
        if (h == null || h.Waits) return ("", 11f, Muted);
        if (h.Tops.Count > 0) { var x = League.Measures[h.Tops[0].I]; var (t, z) = OppPlan.LeadLine(x.Key, x.Label, room); return (t, z, Text); }
        if (h.Best >= 0) { var x = League.Measures[h.Best]; var (t, z) = OppPlan.BestLine(x.Key, x.Label, h.Pct, room); return (t, z, Muted); }
        var (mt, mz) = OppPlan.Fit(room, h.Mins < 0 ? "" : h.Mins.ToString("#,0", CultureInfo.InvariantCulture) + (h.Mins == 1 ? " min" : " mins"));
        return (mt, mz, Muted);
    }

    private static void Say(Man m, bool late)
    {
        if (m.Line == null) return;
        var (t, z, ink) = Words(m, m.Room);
        bool was = m.Line.text != "";
        if (m.Line.text != t) m.Line.text = t;
        m.Line.style.fontSize = z; m.Line.style.color = ink;
        m.Line.style.display = t != "" ? DisplayStyle.Flex : DisplayStyle.None;
        if (late && !was && t != "") Fade.Reveal(m.Line, 0.16f);
    }

    // ---- drawing --------------------------------------------------------------------------------------------------------

    // the column's sizes: OppPlan.Col (checked in tools/page-sim/tiles, opp_check.py "lineup", and OppPlanTests)
    private static readonly Color KeyInk = Hex(0xF2C14E), Injury = Hex(0xE5484D), PitchGround = Hex(0x18232E), Marking = Hex(0xCDDAE8, 0.16f), NoClub = Hex(0x4A5A6E);

    private static void Build(Facts f, float now)
    {
        BlackBox.Made("oppshape");
        if (Quiet) { Take(f); return; }
        if (_body == null) return;
        _body.Clear(); Keep.Clear(); Discs.Clear();
        _shown = f;
        float w = _rect.width - 2 * PadX - 2f;   // the border's 1 a side
        var with = OppPlan.Order(f.With);
        var without = OppPlan.Order(f.Without);
        var men = f.Men;
        bool pitch = f.ElevenIn;

        // the shape they are expected in (the caption is Mount's)
        string shape = f.Expected != "" ? f.Expected : with.Count > 0 ? with[0].Name : "";
        var sl = Row(_body);
        sl.style.height = ShapeH - 4; sl.style.marginTop = 4; sl.style.alignItems = Align.Center; sl.style.flexShrink = 0;
        sl.style.justifyContent = Justify.SpaceBetween;
        Lbl(sl, shape, 13, Text, true).style.flexShrink = 0;   // its share of their minutes is in the table below
        if (pitch) Lbl(sl, "FM's expected team", 12, Muted).style.flexShrink = 0;

        // the pitch as high as the rest leaves it
        var hurt = men.Where(m => m.Hurt).Select(m => (m.Shown, m.Why)).ToList();
        var (doubts, dsize) = OppPlan.Doubts(hurt, w - 16f);
        var (ph, shown) = Pitch(_rect.height, doubts != "", with.Count, without.Count);
        var pe = new VisualElement { name = "olr-opp-pitch" };
        pe.style.marginTop = PitchTop; pe.style.height = ph; pe.style.width = w; pe.style.flexShrink = 0;
        pe.style.backgroundColor = PitchGround; Radius(pe, 5); pe.style.overflow = Overflow.Hidden;
        _body.Add(pe);
        float step = OppPlan.Step(ph);
        Paint(pe, (p, r) => Markings(p, r.width, r.height, OppPlan.Top + 1.55f * step), Keep);
        string keys = "";
        if (pitch)
        {
            Keys(f, men);
            // our league's figures are there already: in the first frame with the rest
            var team = Squad(f, out bool ours);
            if (team != null) Judge(f, team, ours, false);
            _judged = -1;   // Figures looks once more (and says so in the log)
            keys = Eleven(pe, men, w, ph);
        }
        else
        {
            var none = Lbl(pe, "FM has no expected team for them yet", 13, Muted);
            none.style.position = Position.Absolute; none.style.left = 0; none.style.right = 0; none.style.top = ph / 2 - 9;
            none.style.unityTextAlign = TextAnchor.MiddleCenter;
        }
        if (doubts != "")
        {
            var k = Row(_body);
            k.style.height = KeyH - 6; k.style.marginTop = 6; k.style.alignItems = Align.Center; k.style.flexShrink = 0;
            var dot = Cross();
            dot.style.marginRight = 7; dot.style.flexShrink = 0;
            k.Add(dot);
            Fill(Lbl(k, doubts, dsize, Muted));
        }

        // the shapes this season at the panel's foot, under a rule
        var spacer = new VisualElement();
        spacer.style.flexGrow = 1;
        _body.Add(spacer);
        var rule = new VisualElement();
        rule.style.height = 1; rule.style.marginTop = 8; rule.style.marginBottom = RuleH - 9; rule.style.backgroundColor = Line; rule.style.flexShrink = 0;
        _body.Add(rule);
        float nameW = w - MinCol - ChanceCol;
        Table(_body, "With the ball", with, true, nameW, shown);
        var gap = new VisualElement(); gap.style.height = TableGap; gap.style.flexShrink = 0; _body.Add(gap);
        Table(_body, "Without the ball", without, false, nameW, shown);

        _drawn = f.Sig(); _builds++;
        _tintVer = ClubTint.Version;
        _root.style.display = DisplayStyle.Flex;
        // inside FM's held page it comes with the page; a late one (past the hold) comes in softly
        if (!_done && now - _since > 0.5f) Fade.Reveal(_body, 0.16f);
        _done = true;
        Note($"drawn ({_builds}) {now - _since:0.00} s after the page: {f.Team}, {(pitch ? $"eleven {string.Join(" ", men.Select(m => $"{Spots.Name(m.Pos)}:{m.Shown}{(m.Hurt ? "*" : "")}"))}" : "no eleven")}; "
            + $"pitch {w:0}x{ph:0}; {with.Count} / {without.Count} shapes ({shown} a table){(doubts != "" ? "; " + doubts : "")}; key men: {(keys != "" ? keys : "none of the eleven")}");
    }

    // the half of the pitch they defend and some of the other: touchlines, halfway line and centre circle, their area
    private static void Markings(Painter2D p, float w, float h, float half)
    {
        p.strokeColor = Marking; p.lineWidth = 1.2f;
        const float e = 6f;
        p.BeginPath(); p.MoveTo(new Vector2(e, e)); p.LineTo(new Vector2(w - e, e)); p.LineTo(new Vector2(w - e, h - e)); p.LineTo(new Vector2(e, h - e)); p.ClosePath(); p.Stroke();
        p.BeginPath(); p.MoveTo(new Vector2(e, half)); p.LineTo(new Vector2(w - e, half)); p.Stroke();
        p.BeginPath(); p.Arc(new Vector2(w / 2, half), 34f, Angle.Degrees(0), Angle.Degrees(360)); p.Stroke();
        float bw = w * 0.39f, bh = h * 0.17f, top = h - e - bh;
        p.BeginPath(); p.MoveTo(new Vector2(w / 2 - bw / 2, h - e)); p.LineTo(new Vector2(w / 2 - bw / 2, top)); p.LineTo(new Vector2(w / 2 + bw / 2, top)); p.LineTo(new Vector2(w / 2 + bw / 2, h - e)); p.Stroke();
    }

    private static Color Ink()
    {
        var name = _f?.Team ?? "";
        if (name == "" || !ClubTint.Knows(name)) return NoClub;
        var t = ClubTint.For(name);
        return t != null && t.Any ? t.Mark : NoClub;
    }
    private static Color On(Color c) => 0.299f * c.r + 0.587f * c.g + 0.114f * c.b > 0.6f ? Hex(0x15181C) : Color.white;

    // The key men: those of the eleven FM's three leaders are
    private static void Keys(Facts f, List<Man> men)
    {
        foreach (var m in men) m.Leads.Clear();
        var names = men.Select(m => (m.P.Raw, m.Name)).ToList();
        foreach (var l in f.Lead)
        {
            int i = l.Value > 0 && l.P.Is ? OppPlan.Is(l.P.Raw, l.P.Name, names) : -1;
            if (i >= 0) men[i].Leads.Add((l.What, l.Value));
        }
    }

    // The eleven; back: the key men among them, for the log. Each is FM's picture of him with FM's hover icon beside it (his
    // card; over the picture or the name: what is known here), and under his name what he leads them in or is best at (Words).
    private static string Eleven(VisualElement pe, List<Man> men, float w, float h)
    {
        // (the line under a name is worded to the room there, so one that comes late moves nothing)
        var at = OppPlan.LineUp(men.Select(m => m.Pos).ToList(), w, h, men.Select(m => m.Shown).ToList());
        Color ink = Ink();
        const float D = OppPlan.Disc;
        for (int i = 0; i < men.Count; i++)
        {
            var m = men[i]; var a = at[i];
            bool key = m.Leads.Count > 0;
            var mm = m;
            Func<Vector2, Rect, Tip.Info> tip = (_, __) => ManTip(mm);
            VisualElement Box(float left, float top, float width, float height)
            {
                var e = new VisualElement();
                e.style.position = Position.Absolute; e.style.left = left; e.style.top = top; e.style.width = width;
                if (height > 0) e.style.height = height;
                e.pickingMode = PickingMode.Position;
                pe.Add(e);
                return e;
            }
            // the words first: their ground keeps the pitch's lines off them and never covers a picture
            var lab = Box(a.LabelX - a.Room / 2, a.Y + D / 2 + OppPlan.WordsGap, a.Room, 0);
            lab.style.alignItems = Align.Center;
            lab.pickingMode = PickingMode.Ignore;
            var words = new VisualElement();
            words.style.alignItems = Align.Center; words.style.maxWidth = a.Room; words.style.backgroundColor = PitchGround; Radius(words, 3);
            words.pickingMode = PickingMode.Position;
            lab.Add(words);
            float room = a.Room;
            // never cut, never with dots: OppPlan gave it the room it needs
            var nl = Lbl(words, m.Shown, a.Size, Hex(0xF1F4F7), true);
            nl.style.height = OppPlan.NameLine; nl.style.whiteSpace = WhiteSpace.NoWrap; nl.style.flexShrink = 0; nl.style.unityTextAlign = TextAnchor.MiddleCenter;
            var kl = m.Line = Lbl(words, "", 11, Muted);
            m.Room = room;
            Clip(kl); kl.style.maxWidth = room; kl.style.unityTextAlign = TextAnchor.MiddleCenter; kl.style.marginTop = -OppPlan.Tuck;
            Say(m, false);
            var disc = Box(a.X - D / 2, a.Y - D / 2, D, D);
            if (key)
            {
                var ring = new VisualElement { pickingMode = PickingMode.Ignore };
                ring.style.position = Position.Absolute;
                ring.style.left = -OppPlan.Ring; ring.style.top = -OppPlan.Ring; ring.style.width = D + 2 * OppPlan.Ring; ring.style.height = D + 2 * OppPlan.Ring;
                Radius(ring, D / 2 + OppPlan.Ring); Border(ring, OppPlan.Ring, KeyInk);
                disc.Add(ring);
            }
            // no pictures ([Views] PlayerPictures): his number in the club's colour
            if (Faces.Add(disc, D, () => Faces.Id(mm.P.Raw, mm.Name), () => mm.P.Ref as Il2CppSystem.Object) == null)
            {
                disc.style.backgroundColor = ink; Radius(disc, D / 2);
                disc.style.alignItems = Align.Center; disc.style.justifyContent = Justify.Center;
                Discs.Add((disc, m.No > 0 ? Lbl(disc, m.No.ToString(CultureInfo.InvariantCulture), 12, On(ink), true) : null));
            }
            if (m.Hurt)
            {
                var flag = Cross();
                flag.style.position = Position.Absolute; flag.style.left = -5; flag.style.top = -4;
                disc.Add(flag);
            }
            if (m.P.Ref is Il2CppSystem.Object who)
            {
                var by = Box(a.X + D / 2 + 4f, a.Y - PlayerIcon.Size / 2 - 3f, PlayerIcon.Room, PlayerIcon.Size + 6f);
                by.pickingMode = PickingMode.Ignore;
                PlayerIcon.For(by, who, () => ManTip(mm));
            }
            Tip.Add(disc, tip); Tip.Add(words, tip);
        }
        return string.Join(", ", men.Where(m => m.Leads.Count > 0).Select(m => $"{m.Shown} ({OppPlan.Leads(m.Leads, 400f).Text})"));
    }

    // FM's sign for an injury: a white cross on red
    private static VisualElement Cross()
    {
        var c = new VisualElement { pickingMode = PickingMode.Ignore };
        c.style.width = 11; c.style.height = 11; Radius(c, 5.5f); c.style.backgroundColor = Injury;
        foreach (var (x, y, cw, ch) in new[] { (4.75f, 2.5f, 1.5f, 6f), (2.5f, 4.75f, 6f, 1.5f) })
        {
            var b = new VisualElement { pickingMode = PickingMode.Ignore };
            b.style.position = Position.Absolute; b.style.left = x; b.style.top = y; b.style.width = cw; b.style.height = ch; b.style.backgroundColor = Color.white;
            c.Add(b);
        }
        return c;
    }

    // "Prog. passes" inside a sentence; "xG" and the like stay
    private static string LowerFirst(string s) => s.Length > 1 && char.IsUpper(s[0]) && char.IsLower(s[1]) ? char.ToLowerInvariant(s[0]) + s.Substring(1) : s;

    private static Tip.Info ManTip(Man m)
    {
        var i = new Tip.Info { Title = m.Name != "" ? m.Name : m.Shown, Accent = m.Leads.Count > 0 ? KeyInk : Ink() };
        i.Row("Expected at", Spots.Name(m.Pos));
        if (m.No > 0) i.Row("Squad number", m.No.ToString(CultureInfo.InvariantCulture));
        foreach (var (what, v) in m.Leads)
            i.Row(what switch { OppPlan.Lead.Goals => "Their top scorer", OppPlan.Lead.Assists => "Their most assists", _ => "Their best average rating" },
                v.ToString(what == OppPlan.Lead.Rating ? "0.00" : "0", CultureInfo.InvariantCulture), KeyInk);
        if (m.Has is { } h)
        {
            foreach (var (at, v) in h.Tops.Take(4))
            {
                string label = League.Measures[at].Label;
                i.Row(label.EndsWith("%") ? $"Their best {LowerFirst(label)}" : $"Their most {LowerFirst(label)} a 90", Num(v), Text);
            }
            if (h.Best >= 0) i.Row("Stands highest in", $"{League.Measures[h.Best].Label}, {OppPlan.Nth(Math.Min(99, h.Pct))} percentile");
            if (h.Score is { } sc) i.Row("Data score", sc.ToString(CultureInfo.InvariantCulture));
            if (h.Mins >= 0) i.Row("Minutes", h.Mins.ToString("#,0", CultureInfo.InvariantCulture));
            var note = new List<string>();
            if (h.Few) note.Add($"Under {League.MinMinutes} minutes: too few to compare.");
            if (h.Tops.Count > 0) note.Add($"\u201cTheir\u201d: of the {h.Of} in the team with {League.MinMinutes}+ minutes.");
            if (h.Best >= 0) note.Add($"Percentiles against {h.Peers}.");
            if (note.Count > 0) i.Note = string.Join(" ", note);
        }
        if (m.Hurt) i.Row("Injured", m.Why != "" ? m.Why : "yes", Injury);
        return i;
    }

    // the club's colour came after the column was drawn: the discs take it
    private static void Recolour()
    {
        _tintVer = ClubTint.Version;
        Color ink = Ink();
        foreach (var (d, n) in Discs) { d.style.backgroundColor = ink; if (n != null) n.style.color = On(ink); }
    }

    private static void Table(VisualElement parent, string title, List<OppPlan.Shape> shapes, bool ball, float nameW, int shown)
    {
        var head = Row(parent);
        head.style.height = HeadH; head.style.alignItems = Align.Center; head.style.flexShrink = 0;
        Lbl(Cell(head, 0, false), title, 12, Soft, true);
        Lbl(Cell(head, MinCol, true), "Minutes", 12, Muted);
        Lbl(Cell(head, ChanceCol, true), ball ? "Chances /90" : "Against /90", 12, Muted);
        if (shapes.Count == 0)
        {
            var r0 = Row(parent);
            r0.style.height = RowH; r0.style.alignItems = Align.Center; r0.style.flexShrink = 0;
            Lbl(r0, "None yet this season", 12, Muted);
            return;
        }
        // the rated shape with the most chances a 90 (made with the ball, let in without it) in bold
        var rated = shapes.Where(s => s.Rated).ToList();
        var mark = rated.Count >= 2 ? OppPlan.Most(rated) : null;
        foreach (var s in shapes.Take(shown))
        {
            var r = Row(parent);
            r.style.height = RowH; r.style.alignItems = Align.Center; r.style.flexShrink = 0;
            r.pickingMode = PickingMode.Position;
            bool top = s == shapes[0];
            var (size, bold) = OppPlan.NameFit(s.Name, nameW - 4f, top);
            Fill(Lbl(Cell(r, 0, false), s.Name, size, top ? Text : Soft, bold));
            Lbl(Cell(r, MinCol, true), Math.Round(s.Share * 100).ToString("0", CultureInfo.InvariantCulture) + "%", OppPlan.RowText, top ? Text : Soft, top);
            bool marked = mark != null && s == mark;
            Lbl(Cell(r, ChanceCol, true), s.Rated ? OppPlan.Rate(s.Per90) : "-", OppPlan.RowText, top || marked ? Text : Soft, top);
            var shape = s;
            Tip.Add(r, (_, __) => ShapeTip(shape, ball, marked));
        }
    }

    private static VisualElement Cell(VisualElement row, float w, bool right)
    {
        var c = new VisualElement();
        c.style.flexDirection = FlexDirection.Row; c.style.alignItems = Align.Center;
        c.style.justifyContent = right ? Justify.FlexEnd : Justify.FlexStart;
        c.style.overflow = Overflow.Hidden;
        if (w > 0) { c.style.width = w; c.style.flexBasis = w; c.style.minWidth = w; c.style.flexShrink = 0; c.style.flexGrow = 0; }
        else { c.style.flexGrow = 1; c.style.flexBasis = 0; c.style.minWidth = 60; }
        c.pickingMode = PickingMode.Ignore;
        row.Add(c);
        return c;
    }

    private static Tip.Info ShapeTip(OppPlan.Shape s, bool ball, bool marked)
    {
        var i = new Tip.Info { Title = s.Name + (ball ? " with the ball" : " without the ball"), Accent = Hex(0x9DB9DA) };
        i.Row("Their minutes in it", float.IsNaN(s.Min) ? "-" : s.Min.ToString("0", CultureInfo.InvariantCulture) + $"  ({Math.Round(s.Share * 100):0}%)");
        if (ball && !float.IsNaN(s.Starts)) i.Row("Matches started in it", s.Starts.ToString("0", CultureInfo.InvariantCulture));
        i.Row(ball ? "Clear-cut chances made" : "Clear-cut chances against them", float.IsNaN(s.Ccc) ? "-" : s.Ccc.ToString("0", CultureInfo.InvariantCulture));
        i.Row("A 90", s.Rated ? OppPlan.Rate(s.Per90) : $"under {OppPlan.MinMinutes:0} minutes: not rated");
        if (marked) i.Row(ball ? "Most chances made a 90" : "Most chances let in a 90", "of their shapes with 90+ minutes");
        return i;
    }
}
