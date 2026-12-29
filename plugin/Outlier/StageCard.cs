using System;
using SI.Bindable;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Outlier;

// What opens over a page of a match: a player's card (MatchStageCard.cs) or the whole table. The match page, the squad bar, Tactics and the pages like it
// each have one. It is lived on like the page under it: at most once a second where something is another, sooner while FM is still saying what his season was.
internal sealed class StageCard
{
    internal readonly VisualElement Host; internal string Open { get; private set; } = "";
    private readonly ClubView _view; private readonly string _part; private bool _new, _marked, _shown, _menu; private int _heard, _step; private float _at, _w, _h, _k = 1;

    // pressed: what the page itself answers. menu: FM's own menu of a player can be opened from here
    internal StageCard(string part, Action<string> pressed)
    {
        _part = part; Host = new VisualElement { name = $"olr-{part}-pop", pickingMode = PickingMode.Position };
        var s = Host.style; s.position = Position.Absolute; s.overflow = Overflow.Hidden; s.display = DisplayStyle.None; ClubStage.Dress(Host);
        _view = new ClubView($"olr-{part}-pop-view", part, what => { if (!Press(what)) pressed(what); }); Host.Add(_view.Root);
    }
    internal Func<NowMan, string> Pick;                                        // what the page under the card can do with a man, in words; null: nothing
    internal Func<StageFacts, NowMan, StageMan, float, float, Bx> Own;         // a man the page under the card has a card of its own for (a substitute on Tactics); null: the usual one
    internal void End() { try { _view.Dispose(); } catch { } try { Host.RemoveFromHierarchy(); } catch { } Open = ""; }

    // On the grid (MatchGrid): exactly over his own side's columns, with the rest of the match still to be seen. The whole page's place; side: where he lies on it
    private (float X, float Y, float W, float H, float K)? _over; private Func<float, float, bool, (float X, float Y, float W, float H)> _side; private bool _home;
    internal void Beside(float x, float y, float w, float h, float k, Func<float, float, bool, (float X, float Y, float W, float H)> side = null) { if (_over == (x, y, w, h, k)) return; _over = (x, y, w, h, k); _side = side ?? MatchGrid.ManAt; Lay(); }
    internal void Whole() => _over = null;
    private void Lay() { if (_over is not { } o) return; var (x, y, w, h) = _side(o.W / o.K, o.H / o.K, _home); float k = Math.Min(o.K, h * o.K / MatchGrid.ManH); Place(o.X + x * o.K, o.Y + y * o.K, w * o.K, h * o.K, k); }

    // Another side's man: the card stands where it is until his is whole, and goes over with him
    private (float X, float Y, float W, float H) _at4; private bool _stays;
    private void Stand() { _stays = false; var s = Host.style; s.left = _at4.X; s.top = _at4.Y; s.width = _at4.W; s.height = _at4.H; }
    internal void Place(float x, float y, float w, float h, float k)
    {
        _at4 = (x, y, w, h); if (!_stays) Stand(); if (w == _w && h == _h && k == _k) return;
        _w = w; _h = h; _k = _view.Zoom = k; _new = true;
    }

    // Match or Season, chosen on any card: it holds for every player, in later matches too, until the other is pressed. Match until somebody has chosen (owner 29 Dec 2026, of
    // 0.52: "If season is selected, it should hold until Match is selected. Match should just be the default.")
    internal static bool OnSeason; internal static Action<bool> Store;

    // A press beside the card. It may be on another player, whose card then takes the place of this one: to 0.52 the first was closed at once and the page was bare until the
    // second had been made (owner 29 Dec 2026: "Can there not be a flash when clicking between player cards"). Closed when the button is up and nobody else was opened
    private int _left = -1, _held; private float _leftAt; private Vector2 _leftOn;
    internal void Leave() { if (Open == "" || _left >= 0) return; _left = _held = Beat.Count; _leftAt = Time.realtimeSinceStartup; _leftOn = Mouse.current is { } m ? m.position.ReadValue() : default; }
    internal bool Stays => Open != "" && _left < 0;
    private bool Gone(float now)
    {
        if (_left < 0) return false;
        // the mouse is known to be up before the page is told of it, or after: whom it was on opens in the frames right after the last one with it down
        if (Mouse.current is not { } m || !m.leftButton.isPressed || now > _leftAt + 2f) return Beat.Count > _held + 3;
        _held = Beat.Count; return (m.position.ReadValue() - _leftOn).sqrMagnitude > 36;          // somebody is being dragged
    }

    // True: it was for the card
    internal bool Press(string what)
    {
        switch (what)
        {
            case "card": if (_list != "") { _list = ""; _new = true; } return true;
            case "stay": return true;
            case "close": Shut(); return true;
            case "pie:season": case "pie:match": OnSeason = what == "pie:season"; try { Store?.Invoke(OnSeason); } catch { } _new = true; return true;
            case "man:next": case "man:back": _step = what == "man:next" ? 1 : -1; _list = ""; return true;
        }
        if (what.StartsWith("list:", StringComparison.Ordinal)) { _list = _list == what[5..] ? "" : what[5..]; _new = true; return true; }
        if (_list != "" && what.StartsWith("say:", StringComparison.Ordinal)) { _list = ""; _new = true; return false; }
        if (what != "table" && !what.StartsWith("man:", StringComparison.Ordinal)) return false;
        Open = what; _left = -1; _new = true; _list = ""; return true;
    }
    // One of his lists, opened over its button; "did:": what FM has just been told, for a moment in its place
    private string _list = ""; private float _didAt;
    internal void Did(string what) { if (Open == "") return; _list = "did:" + what; _didAt = Time.realtimeSinceStartup; _new = true; }

    internal void Shut()
    {
        if (Open == "") return;
        Open = _list = _up = ""; _left = -1; _wait = 0; _shown = false; if (_stays) Stand(); Host.style.display = DisplayStyle.None; _view.Show(new Bx { Kids = new() }); _view.Pump(5);
    }
    internal void Mark() => _marked = true;

    // Whose card is up, and which of his two profiles; since when another is awaited. It stays until that one is whole, for no longer than this
    private string _up = ""; private float _wait; private const float Patience = 0.8f;
    private bool Waits(MatchNow.Match m, StageRead stage, float now)
    {
        if (Man(m) is not { } man) { _up = Open; _wait = 0; return false; }
        bool season = MatchStage.OnSeason(m.F, man, OnSeason); string to = Open + (season ? " season" : " match"); if (to == _up) return false; var k = stage.Of(man);
        if (_shown && !MatchStage.Ready(m.F, man, k, season)) { if (_wait == 0) _wait = now; if (now < _wait + Patience) return true; }
        _up = to; _wait = 0; return false;
    }

    internal void Tick(MatchNow.Match m, float now, bool menu)
    {
        if (Gone(now)) { Shut(); return; }
        if (Open == "" || m.Stage is not { } stage || !(_w > 0)) return;
        if (_step != 0 && Man(m) is { } was) { _wait = 0; Open = "man:" + MatchStage.Next(m.F, was, _step).Id; _new = true; }
        _step = 0; if (_list.StartsWith("did:", StringComparison.Ordinal) && now > _didAt + 2.5f) { _list = ""; _new = true; }
        if (menu != _menu) { _menu = menu; _new = true; }
        if (!_new && (stage.Version != _heard && now > _at + 0.3f || _marked && now > _at + 1)) _new = true;
        bool waits = Waits(m, stage, now);
        if (!waits && _over != null && Man(m) is { } whose && whose.Home != _home) { _home = whose.Home; _stays = _shown; Lay(); _new = true; }
        if (_new && !waits)
        {
            _new = _marked = false; _heard = stage.Version; _at = now;
            if (Draw(m, stage, menu) is not { } page) { Shut(); return; }
            _view.Show(page.Zoom(_k));
        }
        if (!_view.Pump(6)) return; if (_stays) Stand(); if (_shown) return;
        _shown = true; Host.style.display = DisplayStyle.Flex;
    }

    private NowMan Man(MatchNow.Match m) => Open.StartsWith("man:", StringComparison.Ordinal) ? m.F.Man(Open[4..]) : null;
    private Bx Draw(MatchNow.Match m, StageRead stage, bool menu)
    {
        if (Open == "table") return MatchStage.Whole(stage.F, _w / _k, _h / _k);
        if (Man(m) is not { } man) return null;
        // asked anew each time: a substitute who comes on while his card is open has a match to show from then on
        bool season = MatchStage.OnSeason(m.F, man, OnSeason);
        if (_over != null && Own?.Invoke(stage.F, man, stage.Of(man), _w / _k, _h / _k) is { } own) return own; if (_over != null) return MatchGrid.Man(stage.F, man, stage.Of(man), season, _w / _k, _h / _k, menu, Pick?.Invoke(man), _list);
        return MatchStage.Card(stage.F, man, stage.Of(man), season, _w / _k, _h / _k, menu, Pick?.Invoke(man));
    }
}

// FM's own menus, opened by a press on a page of ours
internal static class FmMenu
{
    // FM shuts an open menu at the next click anywhere beside it (SIDropdown.OnClickRoot), and a click is over when the mouse comes up. A press of ours is
    // answered as the mouse goes down: a menu opened for it at once was shut again by the end of the same click. In 0.22.0 Substitute, Roles and the others did
    // nothing that way; the clicks of the test runs have no length, and left it open. down: the last frame with a button of the mouse held
    internal static bool Free(ref int down)
    {
        if (Mouse.current is { } m && (m.leftButton.isPressed || m.rightButton.isPressed)) down = Beat.Count;
        return Beat.Count > down + 2;
    }

    // What FM would put in it now. FM asks for the lines only while a menu is open, and leaves the old ones in it when it lets go: they are never brought up to
    // date, and FM goes on saying that they are awaited
    internal static void Afresh(SIDropdown menu)
    {
        if (!menu.ShouldLazyBindChoices || menu.IsOpen) return;
        menu.ReleaseLazyChoices(); menu.ClearLazyChoices(); menu.LazyBindChoices();
    }
}
