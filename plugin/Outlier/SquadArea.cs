using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// Key Findings' squad by area (SquadAreaPlan; the owner, 1 Jan 2027: "I want a truer, more expansive and intricate analysis throughout", then "Build both as drawn"). It stands in
// the squad's part of the page, made of figures Outlier has read anyway: the data score's areas among the league's players of the same part of the team (GroupPeers).
// The player who is pressed comes up at the right, at the height that is being looked at. Log: "squadarea:".
internal sealed class SquadArea
{
    private const string Part = "squadarea";
    private static (string Man, float At, float When) _kept = ("", 0, 0);      // a player was given another position: the page is made again, and this part comes back as it was
    private static string _man = ""; private static int _notes;      // who was chosen last, for as long as FM runs

    internal readonly VisualElement Root = new() { name = "olr-squad-area" }, Bar = new() { name = "olr-squad-area-pinned" };
    private readonly VisualElement _left = new(), _right = new(); private readonly ClubView _table, _player, _heads, _keep, _name, _menu; private readonly List<Squad.Player> _men = new(); private Bx _drawn; private bool _menuUp; private bool _keeping; private float _turn = -1; private readonly AreaFacts _f = new() { Ink = Sheet.UsMark, Least = League.MinMinutes };
    private readonly float _tw, _mw; private readonly Func<float> _over; private readonly Func<VisualElement> _in; private ScrollView _sv; private float _tall, _at; private bool _more;
    private readonly VisualElement _named = new(); private bool _nameUp; private float[] _edges = Array.Empty<float>(); private float _was = float.NaN, _still, _goal = float.NaN, _from, _began, _foot; private int _way; private (float, float, float) _fit;

    // over: how far the table's top is above the view's (less than nothing: it is lower)
    internal SquadArea(float w, Func<float> over, Func<VisualElement> view)
    {
        _over = over; _in = view; (_tw, _mw) = SquadAreaPlan.Widths(w); ClubStage.Dress(Root); ClubStage.Dress(Bar);
        _table = new ClubView("olr-squad-area-table", Part, Clicked); _player = new ClubView("olr-squad-area-man", Part, Clicked); _heads = new ClubView("olr-squad-area-heads", Part, Clicked); _keep = new ClubView("olr-squad-area-keepers", Part, Clicked); _keep.Root.style.display = DisplayStyle.None; _name = new ClubView("olr-squad-area-name", Part, Clicked);
        Put(Root, _left, 0, _tw); Put(Root, _right, _tw + 52, _mw); _left.Add(_table.Root); _right.Add(_player.Root); _right.style.top = 0;
        var rule = new VisualElement { pickingMode = PickingMode.Ignore }; var s = rule.style; s.position = Position.Absolute; s.left = _tw + 26; s.top = 4; s.bottom = 4; s.width = 1; s.backgroundColor = KeyFindings.Hex(Olr.Rule); Root.Add(rule);
        _menu = new ClubView("olr-squad-area-menu", Part, Clicked); _menu.Root.style.display = DisplayStyle.None; Root.Add(_menu.Root);
        var hold = new VisualElement(); Put(Bar, hold, 0, _tw); hold.style.height = SquadAreaPlan.HeadRow; hold.Add(_heads.Root); hold.Add(_keep.Root); Put(Bar, _named, _tw + 52, _mw); _named.style.height = SquadAreaPlan.HeadRow; _named.style.display = DisplayStyle.None; _named.Add(_name.Root); Bar.style.height = SquadAreaPlan.HeadRow;
    }
    private void Menu(AreaMan m, float x, float y)
    {
        _menuUp = m != null; if (m == null) { _menu.Root.style.display = DisplayStyle.None; _menu.Show(new Bx()); return; } float h = Math.Max(_tall, y + 10);
        _menu.Root.style.display = DisplayStyle.Flex; _menu.Root.BringToFront(); _menu.Show(new Bx { W = _tw + 52 + _mw, H = h }.With(SquadAreaPlan.Menu(m, _tw + 52 + _mw, h, x, y))); while (!_menu.Pump(4)) { }
    }

    private static void Put(VisualElement on, VisualElement e, float x, float w) { e.pickingMode = PickingMode.Ignore; var s = e.style; s.position = Position.Absolute; s.left = x; s.width = w; s.top = 0; on.Add(e); }

    // Worked out and made a piece at a time; true: there is more
    internal IEnumerable<bool> Steps(Squad.Player[] players)
    {
        _f.Pool = GroupPeers.Pool; yield return true; int i = 0;
        foreach (var p in players)
        {
            var m = new AreaMan { P = new Named { Name = p.Name, Raw = p.Raw, Ref = p.Obj }, Id = (i++).ToString(Sheet.Inv) + p.Name, Mins = p.Minutes, As = PlayAsRule.Of(p.Own, p.Can) }; _f.Men.Add(m); _men.Add(p); Stand(m, p);
            if (m.Areas == null) continue;
            yield return true;
        }
        _f.Man = _f.Men.Find(m => m.P.Name == _man)?.Id ?? ""; if (_kept.Man != "" && _kept.Man == _man && Time.realtimeSinceStartup - _kept.When < 15f) _at = _kept.At; Draw(true); _heads.Show(new Bx { W = _tw, H = SquadAreaPlan.HeadRow }.With(SquadAreaPlan.Heads(_tw))); _keep.Show(new Bx { W = _tw, H = SquadAreaPlan.HeadRow }.With(SquadAreaPlan.Heads(_tw, areas: SquadAreaPlan.Columns(_f, true))));
        while (!(_table.Pump(2) & _player.Pump(1) & _heads.Pump(1) & _keep.Pump(1) & _name.Pump(1))) yield return true;
        if (_notes++ < 4) Out.Line($"squadarea: {_f.Men.Count(m => m.Areas != null)} of {_f.Men.Count} players by area, {_table.Made + _player.Made} elements, {_tw:0} and {_mw:0} wide, {_tall:0} high");
    }

    // Where a player is compared, and how they stand there
    private void Stand(AreaMan m, Squad.Player p)
    {
        m.Place = p.Pos ?? ""; m.Set = p.Template?.Short; m.Part = GroupPeers.Key(p.Template); m.Mask = p.Mask; m.Own = p.Mask != p.Own ? League.PosName(p.Own) : ""; m.Areas = null; m.Score = null; m.Ranks = null;
        if (m.Part == null || m.Set == null || p.Values == null || !(p.Minutes >= League.MinMinutes)) return;
        try { Rate(m, p); } catch (Exception x) { m.Areas = null; m.Score = null; if (_notes++ < 8) Out.Line($"squadarea: one player isn't rated: {x.Message} {ClubPage.Where(x)}"); }      // one without, not the whole squad
    }

    private void Rate(AreaMan m, Squad.Player p)
    {
        if ((m.Ranks = _f.Pool.ForScore(m.Part, p.Values)) == null) return; m.Row = p.Values; m.Score = League.Home.Score(m.Set, p.Values, m.Set)?.Score;      // by exact position, whatever the measures are set to
        m.Areas = _f.Pool.Areas(m.Part, m.Ranks, p.Minutes, m.Set); SquadAreaPlan.Rest(_f.Pool, m);
    }

    private void Draw(bool table)
    {
        var him = SquadAreaPlan.Chosen(_f); var t = _drawn = SquadAreaPlan.Table(_f, _tw); _table.Show(t); var m = SquadAreaPlan.Man(_f, him, _mw); _player.Show(m); _name.Show(new Bx { W = _mw, H = SquadAreaPlan.HeadRow }.With(SquadAreaPlan.ManBar(him, _mw))); _edges = SquadAreaPlan.Edges(t); _turn = SquadAreaPlan.Turn(_f, t); _more = true;
        // pressed far down the list: beside it, under the heads that stay, not above the view
        float over = table ? 0 : _over(); if (!table) _at = Math.Clamp(over > 0 ? over + SquadAreaPlan.HeadRow + 8 : 0, 0, Math.Max(0, Math.Max(t.H, m.H) - m.H)); _right.style.top = _at; _left.style.height = t.H; _right.style.height = m.H;
        float tall = Math.Max(t.H, _at + m.H); if (tall != _tall) { _tall = tall; Root.style.height = tall + _foot; }
    }

    private void Clicked(string what)
    {
        if (what.StartsWith("stat:", StringComparison.Ordinal)) { if (int.TryParse(what[5..], out int fig) && SquadAreaPlan.Chosen(_f) is { } him) StatGraph.Open(_in()?.hierarchy.parent, _f, him, fig); return; }
        if (what == "asclose") { Menu(null, 0, 0); return; }
        if (what.StartsWith("as", StringComparison.Ordinal)) { As(what); return; }
        if (!what.StartsWith("man:", StringComparison.Ordinal)) return; _f.Man = what[4..]; _man = _f.Men.Find(m => m.Id == _f.Man)?.P.Name ?? ""; Draw(false);
    }

    // "as:<who>" and "ashead:<who>": the menu, under the position in the list or at the player's own figures; "as:<who>><position>": chosen
    private void As(string what)
    {
        string of = what[(what.IndexOf(':') + 1)..]; int c = of.LastIndexOf('>'); int i = _f.Men.FindIndex(m => m.Id == (c < 0 ? of : of[..c])); if (i < 0) { Menu(null, 0, 0); return; } var man = _f.Men[i];
        if (c < 0)
        {
            if (_menuUp) { Menu(null, 0, 0); return; } bool head = what.StartsWith("ashead", StringComparison.Ordinal); float y = head ? _at + 52 : (_drawn?.Kids.Find(b => b.Key == "man" + man.Id)?.Y ?? 0) + SquadAreaPlan.LineH - 4;
            float mh = SquadAreaPlan.MenuH(man); if (!head && y + mh > _tall) y = Math.Max(0, y - SquadAreaPlan.LineH - mh + 8); Menu(man, head ? _tw + 52 + 56 : SquadAreaPlan.PlaceAt(man, _tw), y); return;
        }
        Menu(null, 0, 0); if (!int.TryParse(of[(c + 1)..], out int mask)) return; var p = _men[i]; if (!Squad.Players.Contains(p)) return;      // the squad has been read again meanwhile: the page is about to be another
        PlayAs.Choose(p, mask); Stand(man, p); _f.Man = man.Id; _man = man.P.Name; _kept = (_man, _at, Time.realtimeSinceStartup); Draw(true); _more = true;
    }

    internal void Tick()
    {
        StatGraph.Tick(); if (StatGraph.Up) { _kept = (_man, _at, Time.realtimeSinceStartup); return; }
        if (_more) _more = !(_table.Pump(3) & _player.Pump(3) & _name.Pump(1));
        if (Root.panel == null || Root.resolvedStyle.display == DisplayStyle.None) { if (_menuUp) Menu(null, 0, 0); return; } float over = _over(); if (float.IsNaN(over)) return;
        bool name = over - _at > 15; if (name != _nameUp) { _nameUp = name; _named.style.display = name ? DisplayStyle.Flex : DisplayStyle.None; }      // from where their own name goes under the heads
        // whose columns are named in the heads that stay: those of the players right under them
        bool keep = over + SquadAreaPlan.HeadRow <= _turn; if (keep != _keeping) { _keeping = keep; _keep.Root.style.display = keep ? DisplayStyle.Flex : DisplayStyle.None; _heads.Root.style.display = keep ? DisplayStyle.None : DisplayStyle.Flex; }
        Rest(over, Time.unscaledTime);
    }

    // When the list has stopped it goes on to where no line is half under the heads, in a moment. Anybody who scrolls meanwhile goes first
    private void Rest(float over, float now)
    {
        _sv ??= _in()?.TryCast<ScrollView>(); if (_sv == null) return; float y = _sv.scrollOffset.y;
        if (!float.IsNaN(_goal))
        {
            if (Math.Abs(y - _was) > 1f) _goal = float.NaN;
            else { float k = Math.Min(1, (now - _began) / 0.14f); _was = _from + (_goal - _from) * (1 - (1 - k) * (1 - k)); _sv.scrollOffset = new Vector2(0, _was); if (k >= 1) _goal = float.NaN; return; }
        }
        if (float.IsNaN(_was)) { _was = y; _still = now; _way = 0; }
        if (Math.Abs(y - _was) > 0.5f) { _way = y > _was ? 1 : -1; _was = y; _still = now; return; }
        if (now - _still < 0.12f) return;
        float view = _sv.layout.height, all = _sv.contentContainer.layout.height; if (!(view > 100) || !(all > 0)) return;
        var fit = (view, (float)Math.Round(all - _foot), _tall);
        if (fit != _fit) { _fit = fit; float foot = SquadAreaPlan.Foot(_edges, all - _foot - view - y + over); if (Math.Abs(foot - _foot) > 0.5f) { _foot = foot; Root.style.height = _tall + foot; return; } }
        if (_way == 0) return; float d = SquadAreaPlan.Settle(_edges, over, _way); _way = 0; if (d == 0) return;
        float to = Math.Clamp(y + d, 0, Math.Max(0, all - view)); if (Math.Abs(to - y) < 0.5f) return; _from = y; _goal = to; _began = now;
    }
    internal void End() { foreach (var v in new[] { _table, _player, _heads, _keep, _name, _menu }) try { v.Dispose(); } catch { } try { Bar.RemoveFromHierarchy(); } catch { } }
}
