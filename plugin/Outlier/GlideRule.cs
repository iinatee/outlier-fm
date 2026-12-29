using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// After 0.50.0 (owner 29 Dec 2026, on 0.50: "Highlights need to follow the screen more fluidly throughout the game.", of the menus): how the mark of the open page moves and which
// page it stands at. Glide.cs draws it. Free of Unity and FM types, so Outlier.Tests checks it.

// One mark: a field that lies under the lit row or tab, and goes from one to the next
internal sealed class GlideRule
{
    internal readonly record struct Box(float X, float Y, float W, float H)
    {
        public bool Valid => W > 1f && H > 1f && !float.IsNaN(X) && !float.IsNaN(Y) && !float.IsNaN(W) && !float.IsNaN(H);
        public bool Near(Box o) => Math.Abs(X - o.X) < 0.25f && Math.Abs(Y - o.Y) < 0.25f && Math.Abs(W - o.W) < 0.25f && Math.Abs(H - o.H) < 0.25f;
    }

    public const float Way = 0.16f;        // from one to another, however far, where nothing waits for it
    public const float Shade = 0.09f;      // coming where none was, and going where the next page has none
    // After 0.51.0 (owner 29 Dec 2026, on 0.51: "Menu highlights when transitioning to FM screens still stutter."): as FM makes a page, it holds single frames for 40 to 217 ms (his
    // log), and nothing of FM's screen can move in one. All of that lay within Way, so the mark stood still half-way and then jumped. Now it is there before FM begins: FM waits
    // for it (Glide.Then), and so it goes quicker than elsewhere, a short way more than a long one
    public const float Near = 0.07f, Far = 0.12f, PerUnit = 0.0001f, Quickly = 0.05f;
    public const float Wait = 0.15f;       // FM is never kept for longer, whatever the frames
    public const float Begins = 0.1f, Most = 0.8f;       // a page nothing was pressed for: FM has begun on it by then; and it is there, or takes too long
    // since: it was asked for; busy: a picture lies over it, or it isn't shown yet
    public static bool Holds(float since, bool busy) => since < Begins || busy && since < Most;
    public static float Swift(Box a, Box b) => Math.Clamp(Near + PerUnit * Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y)), Near, Far);

    public Box At { get; private set; }
    public float Alpha { get; private set; }
    public string Of { get; private set; } = "";      // what it stands at or is on its way to. "": nothing
    public bool Moving => _t < 1f || Alpha != (Of == "" ? 0f : 1f);
    private Box _from, _to;
    private float _t = 1f, _way = Way, _shade = Shade;

    // How far it still has to go; and whether what is left can't be seen
    public float Left => _t >= 1f ? 0f : Math.Max(Math.Max(Math.Abs(_to.X - At.X), Math.Abs(_to.Y - At.Y)), Math.Abs(_to.W - At.W));
    public bool There => Left <= 1f && (Of == "" || Alpha >= 0.95f);

    // It belongs there. snap: at once, nothing of the way is to be seen (a picture lies over it, or the bar has only just come); swift: FM waits for it. True: something changed
    public bool To(string of, Box at, bool snap = false, bool swift = false)
    {
        if (string.IsNullOrEmpty(of) || !at.Valid) return None();
        bool other = of != Of; Of = of; if (other) _shade = swift ? Quickly : Shade;
        if (snap || Alpha <= 0f) { bool same = _t >= 1f && At.Near(at) && !(snap && Alpha != 1f); At = _from = _to = at; _t = 1f; if (snap) Alpha = 1f; return !same || other; }
        if (other) { _from = At; _to = at; _way = swift ? Swift(At, at) : Way; _t = At.Near(at) ? 1f : 0f; if (_t >= 1f) At = at; return true; }
        if (_to.Near(at)) return false;
        // the same row or tab, elsewhere: the words before it have changed. On its way it goes there instead, else it stays with its words
        _to = at; if (_t >= 1f) At = _from = at;
        return true;
    }

    // The open page has none
    public bool None() { bool was = Of != ""; Of = ""; if (was) _shade = Shade; return was; }
    public void Forget() { Of = ""; Alpha = 0f; _t = 1f; At = _from = _to = default; }

    // One frame. pace: how much of the time movements take (Preferences > Outlier), 0: none
    public void Step(float dt, float pace)
    {
        if (float.IsNaN(dt) || dt < 0f) dt = 0f;
        if (_t < 1f)
        {
            _t = pace <= 0f ? 1f : Math.Min(1f, _t + dt / (_way * pace));
            float r = 1f - _t, k = 1f - r * r * r;        // most of the way at once, then softly to its place
            At = _t >= 1f ? _to : new Box(_from.X + (_to.X - _from.X) * k, _from.Y + (_to.Y - _from.Y) * k, _from.W + (_to.W - _from.W) * k, _from.H + (_to.H - _from.H) * k);
        }
        float end = Of == "" ? 0f : 1f; if (Alpha == end) return;
        float by = pace <= 0f ? 1f : dt / (_shade * pace);
        Alpha = end > Alpha ? Math.Min(end, Alpha + by) : Math.Max(end, Alpha - by);
        if (Alpha <= 0f) { _t = 1f; }
    }
}

// Where the open page stands: FM lights a row or tab once its page is ready, 0.1 to 0.25 s after it was asked for (his log of 0.50). What it will be is mostly known in the moment it
// is asked for (Glide), and that counts until FM has named the bar and the list for the page asked for last. After that it is FM's word again, whatever it is.
internal sealed class GlideAim
{
    public const float Sure = 0.15f;       // FM has named the page for this long: what it lit is what it means
    public const float Same = 0.5f;        // the page asked for has the number of the one that is open (another player's): by the clock then
    public const float Late = 1.5f;        // nothing came of it
    public const float Gone = 0.2f;        // FM puts everything out for a moment as it changes the tabs: only what stays out is out

    public bool On { get; private set; }
    public string What { get; private set; } = "";
    private uint _uid; private bool _same; private float _at = -100f, _named = -1f, _out = -1f; private string _last = "";

    // what: the row or tab the page asked for belongs to, "" for none; uid: its number, 0: not known yet; open: the one FM last named the bar for
    public void Aim(string what, uint uid, uint open, float now) { On = true; What = what ?? ""; _uid = uid; _same = uid != 0 && uid == open; _at = now; _named = -1f; }
    // The page asked for is one nothing is known of: FM's word
    public void Leave() { On = false; }
    public void Forget() { On = false; What = _last = ""; _out = -1f; }

    // fm: what FM has lit now; open: the number of the page it last named the bar for. The row or tab the mark belongs to, "" for none
    public string Look(string fm, uint open, float now)
    {
        fm ??= "";
        if (On)
        {
            if (_uid != 0 && open == _uid && !_same) { if (_named < 0f) _named = now; } else _named = -1f;
            if (_named >= 0f && now - _named >= Sure || (_same || _uid == 0) && now - _at >= Same && (_same || fm == What) || now - _at >= Late) { On = false; if (fm != "" || What == "") _last = fm; else _last = What; }
            else { _out = -1f; return _last = What; }
        }
        if (fm != "") { _out = -1f; return _last = fm; }
        if (_last == "") return "";
        if (_out < 0f) _out = now;
        return now - _out < Gone ? _last : _last = "";
    }
}

// Whose page one is, by what tells it from every other (PagePictureRule.Id: "number name=kind:number ...")
internal static class GlideWhose
{
    // The clubs, teams, players, leagues ... in it, by their names
    private static Dictionary<string, string> Named(string key)
    {
        var o = new Dictionary<string, string>();
        foreach (string part in key.Split(' ').Skip(1))
        {
            int i = part.IndexOf('='); if (i <= 0) continue;
            string of = part[(i + 1)..], name = part[..i].TrimStart('+');
            if (of.Contains(':')) o[name] = of;
        }
        return o;
    }

    // About nobody, or only about the manager, the club and the team that are ours
    public static bool Ours(string key, ICollection<string> ours) => key != null && Named(key).Values.All(ours.Contains);

    // About the same: FM has one set of tabs for a player, a club or a league, whichever of them it is
    public static bool Same(string a, string b, ICollection<string> ours)
    {
        if (a == null || b == null) return false;
        var x = Named(a); var y = Named(b);
        if (x.Values.All(ours.Contains) && y.Values.All(ours.Contains)) return true;
        int same = 0; foreach (var (name, of) in x) if (y.TryGetValue(name, out string o)) { if (o != of) return false; if (!ours.Contains(of)) same++; }
        return same > 0;
    }
}
