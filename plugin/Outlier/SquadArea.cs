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
    private static string _man = ""; private static int _notes;      // who was chosen last, for as long as FM runs

    internal readonly VisualElement Root = new() { name = "olr-squad-area" }, Bar = new() { name = "olr-squad-area-pinned" };
    private readonly VisualElement _left = new(), _right = new(); private readonly ClubView _table, _player, _heads; private readonly AreaFacts _f = new() { Ink = Sheet.UsMark, Least = League.MinMinutes };
    private readonly float _tw, _mw; private readonly Func<float> _over; private float _tall, _at; private bool _more;

    // over: how far the table's top is above the view's (less than nothing: it is lower)
    internal SquadArea(float w, Func<float> over)
    {
        _over = over; (_tw, _mw) = SquadAreaPlan.Widths(w); ClubStage.Dress(Root); ClubStage.Dress(Bar);
        _table = new ClubView("olr-squad-area-table", Part, Clicked); _player = new ClubView("olr-squad-area-man", Part, Clicked); _heads = new ClubView("olr-squad-area-heads", Part, Clicked);
        Put(Root, _left, 0, _tw); Put(Root, _right, _tw + 52, _mw); _left.Add(_table.Root); _right.Add(_player.Root); _right.style.top = 0;
        var rule = new VisualElement { pickingMode = PickingMode.Ignore }; var s = rule.style; s.position = Position.Absolute; s.left = _tw + 26; s.top = 4; s.bottom = 4; s.width = 1; s.backgroundColor = KeyFindings.Hex(Olr.Rule); Root.Add(rule);
        var hold = new VisualElement(); Put(Bar, hold, 0, _tw); hold.style.height = SquadAreaPlan.HeadRow; hold.Add(_heads.Root); Bar.style.height = SquadAreaPlan.HeadRow;
    }
    private static void Put(VisualElement on, VisualElement e, float x, float w) { e.pickingMode = PickingMode.Ignore; var s = e.style; s.position = Position.Absolute; s.left = x; s.width = w; s.top = 0; on.Add(e); }

    // Worked out and made a piece at a time; true: there is more
    internal IEnumerable<bool> Steps(Squad.Player[] players)
    {
        _f.Pool = GroupPeers.Pool; yield return true; int i = 0;
        foreach (var p in players)
        {
            var m = new AreaMan { P = new Named { Name = p.Name, Raw = p.Raw, Ref = p.Obj }, Id = (i++).ToString(Sheet.Inv) + p.Name, Place = p.Pos ?? "", Set = p.Template?.Short, Part = GroupPeers.Key(p.Template), Mins = p.Minutes }; _f.Men.Add(m);
            if (m.Part == null || !(p.Minutes >= League.MinMinutes) || (m.Ranks = _f.Pool.ForScore(m.Part, p.Values)) == null) continue;
            m.Row = p.Values; m.Areas = _f.Pool.Areas(m.Part, m.Ranks, p.Minutes, m.Set); m.Score = League.Home.Score(m.Set, p.Values, m.Set)?.Score;      // by exact position, whatever the measures are set to
             yield return true;
        }
        _f.Man = _f.Men.Find(m => m.P.Name == _man)?.Id ?? ""; Draw(true); _heads.Show(new Bx { W = _tw, H = SquadAreaPlan.HeadRow }.With(SquadAreaPlan.Heads(_tw)));
        while (!(_table.Pump(2) & _player.Pump(1) & _heads.Pump(1))) yield return true;
        if (_notes++ < 4) Out.Line($"squadarea: {_f.Men.Count(m => m.Areas != null)} of {_f.Men.Count} players by area, {_table.Made + _player.Made} elements, {_tw:0} and {_mw:0} wide, {_tall:0} high");
    }

    private void Draw(bool table)
    {
        var him = SquadAreaPlan.Chosen(_f); var t = SquadAreaPlan.Table(_f, _tw); _table.Show(t); var m = SquadAreaPlan.Man(_f, him, _mw); _player.Show(m); _more = true;
        // pressed far down the list: beside it, not above the view
        if (!table) _at = Math.Clamp(_over() + 8, 0, Math.Max(0, Math.Max(t.H, m.H) - m.H)); _right.style.top = _at; _left.style.height = t.H; _right.style.height = m.H;
        float tall = Math.Max(t.H, _at + m.H); if (tall != _tall) { _tall = tall; Root.style.height = tall; }
    }

    private void Clicked(string what)
    {
        if (!what.StartsWith("man:", StringComparison.Ordinal)) return; _f.Man = what[4..]; _man = _f.Men.Find(m => m.Id == _f.Man)?.P.Name ?? ""; Draw(false);
    }

    internal void Tick() { if (_more) _more = !(_table.Pump(3) & _player.Pump(3)); }
    internal void End() { foreach (var v in new[] { _table, _player, _heads }) try { v.Dispose(); } catch { } try { Bar.RemoveFromHierarchy(); } catch { } }
}
