using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using SI.Bindable;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// The small round player picture at the start of a player's row (owner 21 Dec 22:59: "Wherever there are outlier screens,
// I want the small player image shown on the player row, like it is in the squad screen").
//
// FM shows it with its template PersonPicture: about 25 elements that find the player's picture (a licensed one, or the
// face FM draws for a made-up player) and put it in an image. One of those a row would be thousands of elements in a list
// of 80, so Outlier's rows have one plain round element each, and FM's template is only used to fetch: a few at a time, off
// screen, bound to a player the way the hover card is (PlayerIcon). Once its image is there it is copied into a small
// texture of Outlier's own and the template goes. The copy is kept for the session, so a list sorted or opened again has
// its pictures at once, and a picture outlives the FM screen it was fetched on.
//
// Sharpness (0.10.13; the owner 21 Dec 23:56: "The headshots/images need to be higher resolution"). FM never shows a small
// picture from its full image: SI.UI.Image makes a copy of it, filtered and sharpened, of exactly the points it fills on
// the screen (GetResampleSize: up to 128, and where the full image is at least twice that; else the full image is shown).
// Off screen our template's image was laid out 8 units wide, so the copy taken from it was 12 x 12 points for a circle of
// 37 (his log: "texture 12x12 kept at 12x12"). Now FM's image is given a size at which it shows its full picture, and is
// then asked for its own copy at each of the sizes Outlier's rows have, in whole points of the screen (FaceSize.Px).
//
// Until the picture comes (or where there is none) the circle holds a quiet head and shoulders.
//
// 0.10.14: club badges too (Crest): a row that names a club has its badge as FM's own rows do. Kept a club, so a list of 50
// deals fetches each club's once.
// 0.10.15: not one badge came in the game from FM's template TeamIcon24px (bound to the team off screen, no picture in 6 s).
// They are asked for by the steps FM's own badge takes (its function DatabaseObjectWithColourReplacementFallback): the club's
// ObjectLookupData gives the picture's name, its three colours fill in a badge FM draws itself, and FM's image loads it.
// And a page read ahead has its pictures fetched ahead too (Fetch): FM takes half a second over each, Outlier under 1 ms.
// 0.10.21: that never began (the panel they load in was noted by a part retired in 0.7.59: "0 before their rows" in every log).
// Now it does, your own squad's first, and a picture is taken as soon as FM has it (FacePace).
internal static class Faces
{
    private const string Guid = "a3126e03e5bea6348ba86f23b5c5d7de";   // FM's PersonPicture
    private const int MaxLive = 12;      // FM templates fetching at once
    private const int MaxCrests = 30;    // badges fetching at once: an image and five asks each, no template
    private const int MaxKept = 3000;    // players kept (about 11 KB each); past it all are let go and fetched as asked for
    private const float Large = 160f;    // FM's image off screen, in units: over FM's 128 points, so it shows its full picture
    private const float GiveUp = 6f;     // no badge by then: none for now (pictures: FacePace)

    private enum St { Wanted, Loading, Ready, None }

    private sealed class Face
    {
        public St State;
        public readonly Dictionary<int, Texture2D> Tex = new();   // by how many points of the screen wide
        public readonly HashSet<int> Want = new();                // the widths asked for
        public int Tries;
        public float RetryAt, At;
        public bool Crest;        // a club's badge, not a player
        public bool Early;        // asked for before a row was there (Fetch)
        public bool Squad;        // of those, one of your own squad's
        public float Next, Held = -1f;   // not to be started before; when it was first held back for your names
        public string Fm = "";    // FM's name for the picture ("person_1234")
        public bool Has(int px) => Tex.TryGetValue(px, out var t) && t != null;
    }

    private sealed class Slot
    {
        public VisualElement El;
        public float Size;
        public int Px;               // its size in points of the screen; 0: not known yet
        public bool Crest;
        public Of Kind;
        public Func<string> Id;
        public Func<Il2CppSystem.Object> Find;
        public VisualElement View;   // the scrolling list it is in, if any
        public bool Looked;
        public float OffAt = -1f;
    }

    private sealed class Source
    {
        public Face For;
        public VisualElement El;
        public IBindingRoot Root;
        public float At, Since, LookAt;
        public string Seen;
        public Badge Of;     // a club's
        public string Page;  // which of the names FM's picture needs the page had itself
    }

    // Whose badge, and FM's object for it: a team (its club's badge), a club, a competition or a nation (0.10.15).
    internal enum Of { Team, Club, Comp, Nation }
    private static string Mark(Of kind) => kind switch { Of.Comp => "k", Of.Nation => "f", _ => "c" };

    // What FM has answered about a club's badge.
    private sealed class Badge
    {
        public readonly List<(Bindings.Key Key, Bindings.ValueChangedCallback Cb)> Asks = new();
        public SI.Bindable.SIImage Img;
        public string Id;                     // FM's name for its picture
        public Of Kind;
        public bool Recolour, Set;
        public readonly Color32?[] Colours = new Color32?[3];
    }

    private static readonly Dictionary<string, Face> Known = new();
    private static readonly List<Slot> Waiting = new();
    private static readonly List<Source> Live = new();
    private static readonly List<object> Keep = new();
    private static VisualTreeAsset _vta;
    private static bool _failed, _noCrests;   // _noCrests: badges alone given up
    private static int _at, _errors, _firsts, _crestFirsts, _crestNone, _sums;
    // for the log: one line a batch
    private static int _done, _none;
    private static double _startMs, _startMax;
    private static float _batchAt = -1f;

    // What a picture is kept under: FM's link to the player where the name has one (it holds the player's own number), else
    // the name.
    internal static string Id(string raw, string name, bool own = false)
    {
        if (!string.IsNullOrEmpty(raw))
        {
            int a = raw.IndexOf('\x01'), b = raw.IndexOf('\x02');
            if (b > a + 1) return "l:" + raw.Substring(a + 1, b - a - 1);
        }
        return string.IsNullOrEmpty(name) ? null : (own ? "o:" : "n:") + name.ToLowerInvariant();
    }

    // A picture in a row. id: asked for until it has an answer (a name can still be on its way when the row is made); find:
    // FM's player, asked for once the row is on screen.
    internal static VisualElement Add(VisualElement parent, float size, Func<string> id, Func<Il2CppSystem.Object> find, bool cut = false)
    {
        if (parent == null || size <= 0f || !Settings.On("PlayerPictures")) return null;
        return Add(parent, size, id, find, false, Of.Team, cut: cut);
    }

    // A club's badge in a row: its shape as it is, nothing behind it, and an empty place where FM has none. find: FM's team.
    internal static VisualElement Crest(VisualElement parent, float size, string raw, string name, Func<Il2CppSystem.Object> find, Of kind = Of.Team, int most = 0)
    {
        string id = Id(raw, name);
        return parent == null || size <= 0f || id == null ? null : Add(parent, size, () => Mark(kind) + id, find, true, kind, most);
    }

    // Has every place for a picture in here got one, or is known to get none?
    internal static bool All(VisualElement root)
    {
        if (root == null) return true;
        foreach (var w in Waiting)
        {
            int up = 0; for (var a = w.El; a != null && up < 40; a = a.hierarchy.parent, up++) if (a.Pointer == root.Pointer) return false;
        }
        return true;
    }

    private static VisualElement Add(VisualElement parent, float size, Func<string> id, Func<Il2CppSystem.Object> find, bool crest, Of kind, int most = 0, bool cut = false)
    {
        var e = new VisualElement { name = crest ? "olr-crest" : "olr-face" };
        e.pickingMode = PickingMode.Ignore;
        var s = e.style;
        s.flexShrink = 0;
        if (!crest && !cut) s.backgroundColor = new Color(1f, 1f, 1f, 0.12f);   // FM's own ground for it (colours-alpha-light-12)
        bool boxed = Scale(parent);
        Box(e, size, crest || cut);
        parent.Add(e);
        // one made for another width is shown until its own is there
        int px = boxed ? FaceSize.Px(size, _scale) : 0;
        if (most > 0) px = Math.Min(px, most);
        bool near = false, shown = Known.TryGetValue(SafeId(id) ?? "", out var f) && Put(e, f, px, out near);
        if (px > 0) f?.Want.Add(px);
        if (shown && f.State == St.Ready) return e;
        if (!shown && !near && !crest) Blank(e, size);
        if (!_failed && !(crest && _noCrests)) Waiting.Add(new Slot { El = e, Size = size, Px = px, Crest = crest, Kind = kind, Id = id, Find = find });
        return e;
    }

    // Points of the screen a unit where Outlier's rows are (1.52 at 3440 wide), read from any row on a panel. Another one
    // (a match loaded, the window's size) means other widths, made as they are asked for; those there are stay.
    private static float _scale;
    private static int _scales;
    private static bool Scale(VisualElement on)
    {
        if (on?.panel == null) return false;
        float k = on.scaledPixelsPerPoint;
        if (float.IsNaN(k) || k < 0.2f || k > 8f) return false;
        if (Mathf.Abs(k - _scale) < 0.002f) return true;
        if (_scale > 0f)
        {
            if (_scales++ < 6) Out.Line($"faces: {_scale:0.000} to {k:0.000} points a unit");
        }
        _scale = k;
        return true;
    }

    private static void Box(VisualElement e, float size, bool crest)
    {
        float w = FaceSize.Width(size, _scale);
        var s = e.style;
        s.width = w; s.height = w; s.marginRight = FaceSize.Pad(size, _scale);
        if (!crest) KeyFindings.Radius(e, w / 2f);
    }

    private static string SafeId(Func<string> id) { try { return id?.Invoke(); } catch { return null; } }

    // Head and shoulders in the circle, kept inside it, until there is a picture.
    private static void Blank(VisualElement e, float size)
    {
        e.style.overflow = Overflow.Hidden;
        for (int i = 0; i < 2; i++)
        {
            var d = new VisualElement();
            d.pickingMode = PickingMode.Ignore;
            var s = d.style;
            float w = size * (i == 0 ? 0.36f : 0.72f);
            s.position = Position.Absolute;
            s.width = w; s.height = w; s.left = (size - w) / 2f; s.top = size * (i == 0 ? 0.2f : 0.62f);
            s.backgroundColor = new Color(1f, 1f, 1f, 0.22f);
            KeyFindings.Radius(d, w / 2f);
            e.Add(d);
        }
    }

    // near: not there in this size yet, but in another, which is shown until it is
    private static bool Put(VisualElement e, Face f, int px, out bool near)
    {
        near = false;
        if (px <= 0) return false;
        f.Tex.TryGetValue(px, out var tex);
        // Unity let it go, or it was made without this size: fetched again, from the first try on. (The second asks for the badge of a
        // club's successor, which none has: Arsenal's was missing in Arteta's header for that, 0.10.16 to 0.10.20.)
        if (tex == null) 
        {
            if (f.State == St.Ready) { f.State = St.Wanted; f.Tries = 0; }
            if (FaceSize.Near(px, f.Tex.Where(t => t.Value != null).Select(t => t.Key)) is not (> 0 and var other)) return false;
            near = true;
            if (e.style.backgroundImage.value.texture == null) Show(e, f.Tex[other]);
            return false;
        }
        Show(e, tex);
        return true;
    }
    private static void Show(VisualElement e, Texture2D tex)
    {
        e.Clear();
        e.style.overflow = StyleKeyword.Null;   // the element's own round corners cut its picture: no mask needed
        e.style.backgroundImage = new StyleBackground(Background.FromTexture2D(tex));
        if (tex.width != tex.height) e.style.backgroundSize = new StyleBackgroundSize(new BackgroundSize(BackgroundSizeType.Contain));
    }

    // Another save: its players are other people under the same links and names. openedAt: when its loading screen opened
    // (pictures fetched since are the new save's).
    internal static void NewSave(float openedAt)
    {
        foreach (var s in Live) { s.For.Squad = false; if (s.At < openedAt) s.For.State = St.None; }
        Soon.Clear(); First.Clear(); _squad = _squadLeft = 0;
        Forget(f => f.At < openedAt);
    }

    private static void Destroy(IEnumerable<Texture2D> all)
    {
        foreach (var t in all) try { if (t != null) UnityEngine.Object.Destroy(t); } catch { }
    }

    private static void Forget(Func<Face, bool> which)
    {
        var gone = new List<string>();
        foreach (var kv in Known) if (kv.Value.State != St.Loading && which(kv.Value)) gone.Add(kv.Key);
        foreach (var id in gone)
        {
            var f = Known[id];
            Destroy(f.Tex.Values);
            f.Tex.Clear();
            Known.Remove(id);
        }
    }

    // ---- before its row is there: a page read ahead opens with its pictures too -------------------------------------------------

    private static readonly Queue<(string Id, Func<Il2CppSystem.Object> Find, bool Crest, float Size, Of Kind)> Soon = new(), First = new();
    private static int Ahead => First.Count + Soon.Count;
    private static int _early;
    private static float _slowest;   // the longest frame while some were on their way
    // your own squad's: how many there are, of them still to come and not found, and since when
    private static int _squad, _squadLeft, _squadNone;
    private static float _squadAt;

    // The screen FM opened last: its panel is where the templates load (it may join the panel only after this).
    private static VisualElement _opened, _root;
    internal static void Opened(VisualElement screen) => _opened = screen;
    private static IPanel Panel()
    {
        if (_opened?.panel is { } p) { _root = p.visualTree; _opened = null; }
        return _root?.panel;
    }

    // Your squad was read: the pictures the contract, transfer and club pages have, before anyone else's.
    internal static void Yours(IEnumerable<Squad.Player> squad)
    {
        if (!Settings.On("PlayerPictures")) return;
        int before = First.Count;
        foreach (var p in squad) if (p.Obj != null) Fetch(p.Raw, p.Name, () => p.Obj, false, squad: true);
        if (First.Count == before) return;
        _squad = _squadLeft = First.Count; _squadNone = 0; _squadAt = Time.realtimeSinceStartup;
    }

    private static void SquadIn(Face f, bool found)
    {
        if (!f.Squad) return;
        f.Squad = false;
        if (!found) _squadNone++;
        SquadLess();
    }

    private static void SquadLess()
    {
        if (--_squadLeft > 0 || _squad == 0) return;
        Out.Line($"faces: your squad's {_squad} pictures are there {Time.realtimeSinceStartup - _squadAt:0.0} s after it was read{(_squadNone > 0 ? $"; {_squadNone} did not come" : "")}");
        _squad = 0;
    }

    // raw, name: as the row will give them. Fetched in quiet moments, after whatever a row on screen waits for.
    internal static void Fetch(string raw, string name, Func<Il2CppSystem.Object> find, bool crest, float size = FaceSize.Row, Of kind = Of.Team, bool squad = false)
    {
        string id = Id(raw, name);
        if (id == null || (!crest && !Settings.On("PlayerPictures"))) return;
        if (crest) id = Mark(kind) + id;
        if (!Known.TryGetValue(id, out var f) || f.State == St.Ready && !f.Has(FaceSize.Px(size, _scale))) (squad ? First : Soon).Enqueue((id, find, crest, size, kind));
        else if (_scale > 0f) f.Want.Add(FaceSize.Px(size, _scale));   // on its way: in this size too
    }

    // The largest there is of a badge or a picture asked for before, or null. It stays this class's own
    internal static Texture2D Kept(string raw, string name, Of kind) => Id(raw, name) is { } id && Known.TryGetValue(Mark(kind) + id, out var f) ? f.Tex.Where(t => t.Value != null).OrderByDescending(t => t.Key).Select(t => t.Value).FirstOrDefault() : null;

    // For the title of a right-click menu (Menus.cs): the copy of the very picture FM is loading, by FM's own name for it, as wide as size
    // wants it. Null: there is none. It stays this class's own
    internal static Texture2D OfFm(VisualElement on, string fm, float size)
    {
        if (string.IsNullOrEmpty(fm) || !Scale(on)) return null;
        foreach (var f in Known.Values)
        {
            if (f.Fm != fm) continue;
            int px = FaceSize.Near(FaceSize.Px(size, _scale), f.Tex.Where(t => t.Value != null).Select(t => t.Key));
            if (px > 0) return f.Tex[px];
        }
        return null;
    }

    // Head and shoulders, or the picture itself, with nothing behind it and no circle: as FM shows it there.
    internal static VisualElement Still(string name, float size, Texture2D tex)
    {
        var e = new VisualElement { name = name, pickingMode = PickingMode.Ignore };
        var s = e.style;
        s.position = Position.Absolute; s.left = 0; s.top = 0; s.width = size; s.height = size;
        if (tex != null) Show(e, tex);
        else { KeyFindings.Radius(e, size / 2f); Blank(e, size); }
        return e;
    }

    // One a page that is opening will have, before it makes its row: on: an element of the page (what it is asked from).
    internal static void Now(VisualElement on, string id, Func<Il2CppSystem.Object> find)
    {
        if (_failed || id == null || !Settings.On("PlayerPictures") || !Scale(on)) return;
        float now = Time.realtimeSinceStartup;
        if (!Known.TryGetValue(id, out var f)) Known[id] = f = new Face { At = now };
        f.Want.Add(FaceSize.Px(FaceSize.Row, _scale));
        if (f.State == St.Wanted && now >= f.Next) Start(new Slot { El = on, Kind = Of.Team, Find = find }, f, now);
    }

    private static void Next(float now)
    {
        var panel = Panel();
        if (panel == null || !ClubOurs.Who(now) || ClubOurs.Human == null || !Idle.Take(now, out _)) return;
        var at = PlayerIcon.Stash(panel);
        if (!Scale(at)) return;
        bool squad = First.Count > 0;
        var (id, find, crest, size, kind) = (squad ? First : Soon).Dequeue();
        if (crest && _noCrests) return;
        int px = FaceSize.Px(size, _scale);
        if (Known.TryGetValue(id, out var f))
        {
            f.Want.Add(px);
            if (f.State != St.Ready || f.Has(px))   // on its way, or there
            {
                if (squad) SquadLess();
                return;
            }
            f.Tries = 0;
        }
        else
        {
            if (Known.Count >= MaxKept) Forget(_ => true);
            f = Known[id] = new Face { At = now, Crest = crest, Early = true };
            f.Want.Add(px);
        }
        f.Squad = squad;
        var s = new Slot { El = at, Crest = crest, Kind = kind, Find = find };
        if (crest) StartCrest(s, f, now); else Start(s, f, now);
    }

    public static void Tick(float now)
    {
        if (_failed || (Waiting.Count == 0 && Live.Count == 0 && Ahead == 0 && _batchAt < 0f)) return;
        _copied = 0;
        foreach (var l in Live) if (l.For.Early) { _slowest = Math.Max(_slowest, Time.unscaledDeltaTime); break; }
        for (int i = 0; i < Live.Count; i++) if (Look(Live[i], now)) Live.RemoveAt(i--);
        int faces = 0, crests = 0, liveCrests = 0;   // started this frame; fetching
        foreach (var l in Live) if (l.Of != null) liveCrests++;
        // a slice a frame: a list of 300 rows is gone through in 12 frames
        for (int n = Math.Min(25, Waiting.Count); n > 0 && Waiting.Count > 0; n--)
        {
            if (_at >= Waiting.Count) _at = 0;
            var s = Waiting[_at];
            if (Gone(s, now) || (s.Crest && _noCrests)) { Waiting.RemoveAt(_at); continue; }
            _at++;
            if (s.OffAt >= 0f) continue;
            if (s.Px == 0) { if (!Scale(s.El)) continue; s.Px = FaceSize.Px(s.Size, _scale); Box(s.El, s.Size, s.Crest); }
            string id = SafeId(s.Id);
            if (id == null) continue;
            if (!Known.TryGetValue(id, out var f)) { if (Known.Count >= MaxKept) Forget(_ => true); Known[id] = f = new Face { At = now, Crest = s.Crest }; }
            f.Want.Add(s.Px);
            if (f.State == St.Ready && Put(s.El, f, s.Px, out _)) { Waiting.RemoveAt(--_at); continue; }
            if (f.State == St.None && now >= f.RetryAt && f.Tries < FacePace.Tries) f.State = St.Wanted;
            // two a frame (four badges, which cost less); the rows on screen first, the rest of a list while nothing on screen
            // is waiting
            if (f.State != St.Wanted || now < f.Next || (s.Crest ? crests >= 4 || liveCrests >= MaxCrests : faces >= FacePace.AFrame || Live.Count - liveCrests >= MaxLive)) continue;
            if (!(OnScreen(s) || (Live.Count == 0 && !Calm.Busy))) continue;
            if (s.Crest) { crests++; liveCrests++; StartCrest(s, f, now); }
            else { faces++; Start(s, f, now); }
        }
        if (Ahead > 0 && faces + crests == 0 && Live.Count < FacePace.Ahead(First.Count > 0) && !Calm.Busy && !MatchMode.Live) Next(now);
        if (_batchAt >= 0f && (Live.Count == 0 && Ahead == 0 ? now - _batchAt > 2f : now - _batchAt > 30f)) Summary();
    }

    // A row out of the screen for a minute is let go (lists are made again on each visit and sort).
    private static bool Gone(Slot s, float now)
    {
        if (s.El.panel != null) { s.OffAt = -1f; return false; }
        if (s.OffAt < 0f) s.OffAt = now;
        return now - s.OffAt > 60f;
    }

    private static bool OnScreen(Slot s)
    {
        if (!s.El.areAncestorsAndSelfDisplayed) return false;
        if (!s.Looked)
        {
            s.Looked = true;
            for (var a = s.El.hierarchy.parent; a != null && s.View == null; a = a.hierarchy.parent)
                if (a.ClassListContains("unity-scroll-view__content-viewport")) s.View = a;
        }
        var b = s.El.worldBound;
        if (float.IsNaN(b.width) || b.width < 1f || b.x < -100f) return false;
        return s.View == null || s.View.worldBound.Overlaps(b);
    }

    private static readonly Stopwatch Sw = new();

    // FM's template for one player, off screen, bound under the view the row is in.
    private static void Start(Slot s, Face f, float now)
    {
        Bindings.Key view = default;
        try { view = BindingUtils.GetViewKey(s.El.hierarchy.parent ?? s.El); } catch { }
        // your names are asked for as the first picture without them comes up (a page opened right after a load)
        if (!ClubOurs.Who(now) && Has(view).Count < Names.Length)
        {
            if (f.Held < 0f) f.Held = now;
            if (now - f.Held < FacePace.Hold) { f.Next = now + 0.1f; return; }
        }
        f.Tries++;
        f.State = St.Loading;
        Il2CppSystem.Object who = null;
        try { who = s.Find?.Invoke(); } catch { }
        if (who == null) { None(f, now); return; }
        Sw.Restart();
        VisualElement el = null;
        try
        {
            if (_vta == null && !Load()) return;
            var tree = _vta.Instantiate();
            var wrapped = BindingUtils.GetOrWrapInBindingRoot(tree);
            el = wrapped.Item1 ?? tree;
            el.pickingMode = PickingMode.Ignore;
            tree.style.width = Large; tree.style.height = Large;
            el.style.position = Position.Absolute;
            el.style.width = Large; el.style.height = Large;
            PlayerIcon.Stash(s.El.panel).Add(el);
            Bindings.Key key;
            if (view.IsValid()) key = Fm.Child(view, "olrface");
            else { var span = Fm.Span("olrface" + (++_seq)); key = Fm.B.Create(ref span); }
            var pspan = Fm.Span("person");
            Fm.B.Set(ref key, ref pspan, Fm.AsTyped(who));
            string page = Give(key, view, f.Tries > 1);
            wrapped.Item2?.Bind(ref key);
            Live.Add(new Source { For = f, El = el, Root = wrapped.Item2, At = now, Page = page });
        }
        catch (Exception e)
        {
            try { el?.RemoveFromHierarchy(); } catch { }
            None(f, now);
            Error("fetch", e);
        }
        Started(now);
    }
    private static int _seq, _given;

    // What FM's template looks for by name besides the player (UseNonLicensedPicture: human, team, the human's team, a competition). Most
    // of FM's pages have them all; Club > Overview has not, nor a contract opened from Tactics, nor the place off screen a picture is
    // fetched ahead in, and without one of them no picture comes (0.10.20). Yours are given where the page has none, and in place of the
    // page's own once those brought none: they say who is looking, not whose picture it is. Returns which the page had, for the log.
    private static readonly string[] Names = { "human", "team", "comp" };
    internal static string Give(Bindings.Key key, Bindings.Key view, bool all, string what = "picture")
    {
        var has = Has(view);
        string gave = "";
        foreach (var name in Names)
        {
            if (!all && has.Contains(name)) continue;
            var v = name == "human" ? ClubOurs.Human : name == "team" ? ClubOurs.Team : ClubOurs.Comp;
            if (v == null) continue;
            try
            {
                var k = key; var at = Fm.Span(name);
                Fm.B.Set(ref k, ref at, v);
                if (name == "comp") { k = key; at = Fm.Span("competition"); Fm.B.Set(ref k, ref at, v); }
                gave += " " + name;
            }
            catch (Exception e) { Error("context " + name, e); }
        }
        if (gave != "" && _given++ < 3) Out.Line($"faces: given to FM's {what}{(all ? ", the page's own having brought none" : ", the page having none")}:{gave}");
        return string.Join(" ", has);
    }

    // which of them can be found from where a row is
    private static List<string> Has(Bindings.Key view)
    {
        var has = new List<string>();
        if (!view.IsValid()) return has;
        foreach (var name in Names)
            try
            {
                var k = view; var at = Fm.Span(name);
                if (Fm.B.FindNodeWithName(ref k, ref at).IsValid()) has.Add(name);
            }
            catch (Exception e) { Error("context " + name, e); }
        return has;
    }

    private static void Started(float now)
    {
        double ms = Sw.Elapsed.TotalMilliseconds;
        if (_batchAt < 0f) _batchAt = now;
        _startMs += ms;
        if (ms > _startMax) _startMax = ms;
    }

    // A club's badge: FM's image off screen, and what FM draws the badge from. Asked from the row's own scope, as FM's rows do.
    private static void StartCrest(Slot s, Face f, float now)
    {
        f.Tries++;
        f.State = St.Loading;
        Il2CppSystem.Object team = null;
        try { team = s.Find?.Invoke(); } catch { }
        if (team == null) { None(f, now); return; }
        Sw.Restart();
        var b = new Badge { Kind = s.Kind };
        VisualElement el = null;
        try
        {
            b.Img = new SI.Bindable.SIImage();
            b.Img.pickingMode = PickingMode.Ignore;
            var i = b.Img.style;
            i.width = Large; i.height = Large; i.flexShrink = 0;
            b.Img.scaleMode = ScaleMode.ScaleToFit;
            el = new VisualElement { name = "olr-crest-fetch" };
            el.pickingMode = PickingMode.Ignore;
            el.style.position = Position.Absolute;
            el.style.width = Large; el.style.height = Large;
            el.Add(b.Img);
            PlayerIcon.Stash(s.El.panel).Add(el);
            var from = Fm.AsTyped(team);
            var scope = Fm.Scope(s.El.hierarchy.parent ?? s.El, out _);
            // a club that no longer exists has its successor's (the second try)
            string club = (s.Kind == Of.Team ? "ClubForObjectLookupData." : "") + (f.Tries == 2 && s.Kind is Of.Team or Of.Club ? "NewClubForExtinctClub." : "");
            b.Asks.Add(Fm.Request(from, club + "ObjectLookupData", v => { try { Named(b, v); } catch (Exception e) { CrestError("badge's name", e); } }, scope));
            for (int c = 0; c < 3; c++)
            {
                int at = c;
                b.Asks.Add(Fm.Request(from, club + ColourOf[c], v => { try { if (v != null) b.Colours[at] = Rgb(v); } catch (Exception e) { CrestError("badge's colour", e); } }, scope));
            }
            Live.Add(new Source { For = f, El = el, At = now, Of = b });
        }
        catch (Exception e)
        {
            try { el?.RemoveFromHierarchy(); } catch { }
            Fm.Release(b.Asks);
            None(f, now);
            CrestError("badge", e);
        }
        Started(now);
    }
    private static readonly string[] ColourOf = { "PrimaryColor", "SecondaryColor", "TertiaryColor" };

    // Read at once: FM can use the value it hands over for something else later.
    private static void Named(Badge b, TypedValue v)
    {
        if (v == null || b.Id != null) return;
        var of = SI.Bindable.BindableWidgetUtils.GetDynamicReference(v);
        if (of == null) return;
        // the club's own badge (resource type 0; a competition's 1, a nation's flag 3), as FM's function asks for it. In this order: naming the picture is what tells
        // whether it is one to colour in.
        string id = FM.UI.DatabaseObjectImageHelpers.ConvertDynamicReferenceToAddressableID(of, (FM.Graphics.GraphicsUtils.ResourceType)(b.Kind == Of.Comp ? 1 : b.Kind == Of.Nation ? 3 : 0), "", false, out _);
        b.Recolour = FM.UI.DatabaseObjectImageHelpers.RequiresRecolouring(of);
        if (!string.IsNullOrEmpty(id)) b.Id = id;
    }

    private static Color32 Rgb(TypedValue v)
    {
        SI.VisualScripting.TypedValueVisualFunctionLibrary.GetRGBTypedValuesAsColor32(v, v, v, out var red, out _, out _);
        return red;
    }

    // Once FM has named the picture, and given the colours where it wants them, its image loads it.
    private static void Dress(Source s, float now)
    {
        var b = s.Of;
        if (b.Set || b.Id == null) return;
        if (b.Recolour)
        {
            if (b.Colours.Any(c => c == null) && now - s.At < 1.5f) return;
            Color32 Of(int i) => b.Colours[i] ?? new Color32(255, 255, 255, 255);
            b.Img.SetupImageRecolouring(Of(0), Of(1), Of(2));
        }
        else b.Img.ClearRecolouring();
        b.Img.SetImage(b.Id, null);
        b.Set = true;
    }

    private static void None(Face f, float now, bool byPage = false)
    {
        _none++;
        SquadIn(f, false);
        if (f.Early) { f.Early = false; f.State = St.Wanted; f.Tries = 0; return; }   // its row asks again, from its own place
        f.State = St.None; f.RetryAt = now + (f.Crest ? 20f : FacePace.Again(f.Tries, byPage));
    }

    private static void Error(string what, Exception e)
    {
        if (_errors++ < 4) Out.Line($"faces: {what}: {e.GetType().Name}: {Settings.FirstLine(e.Message)}");
        if (_errors >= 12 && !_failed) { _failed = true; Out.Line("faces: stopped after 12 errors; rows keep the plain circle"); }
    }

    // FM's own picture part, for one shown larger than a row's (RecruitData)
    internal static VisualTreeAsset Template() => !_failed && (_vta != null || Load()) ? _vta : null;

    private static int _crestErrors;
    private static void CrestError(string what, Exception e)
    {
        if (_crestErrors++ < 4) Out.Line($"faces: {what}: {e.GetType().Name}: {Settings.FirstLine(e.Message)}");
        if (_crestErrors >= 12 && !_noCrests) { _noCrests = true; Out.Line("faces: badges stopped after 12 errors; rows name the club only"); }
    }

    // A template fetching: true when it is finished with (its image copied, or none came).
    private static bool Look(Source s, float now)
    {
        try
        {
            if (s.El.panel == null) { s.For.State = St.Wanted; s.For.Tries--; Drop(s); return true; }   // its panel went: again elsewhere
            if (now < s.LookAt) return false;
            s.LookAt = now + (s.Of != null ? FacePace.LookBadge : FacePace.Look);
            if (s.Of != null) Dress(s, now);
            var img = Picture(s.El, 0);
            var fm = img?.TryCast<SI.UI.Image>();
            // FM's name for the picture: the image itself is another one each time FM makes it to a new size
            string seen = img == null ? null : fm?.m_imageAddressableID ?? "";
            if (seen != s.Seen)
            {
                s.Seen = seen; s.Since = now;
                // whatever FM's layout gives it: at this size it shows its full picture
                if (img != null) { img.style.width = Large; img.style.height = Large; img.style.flexShrink = 0; }
            }
            if (seen == null)
            {
                bool byPage = s.Of == null && s.Page != "" && ClubOurs.Human != null;
                if (now - s.At < (s.Of != null ? GiveUp : FacePace.GiveUp(s.For.Tries, byPage))) return false;
                if (s.Of == null && _faceNone++ < 6)
                    Out.Line($"faces: no picture for a player (try {s.For.Tries}{(s.For.Early ? ", ahead of its row" : "")}); the page had: {(s.Page == "" ? "no names" : s.Page)}; yours known: {(ClubOurs.Human != null ? "human " : "")}{(ClubOurs.Team != null ? "team " : "")}{(ClubOurs.Comp != null ? "comp" : "")}");
                if (s.Of != null && _crestNone++ < 4)
                    Out.Line($"faces: no badge for a club (try {s.For.Tries}): " + (s.Of.Id == null ? "FM did not say which picture it is" : $"FM's '{s.Of.Id}' did not load{(s.Of.Set ? "" : ", never asked for")}") + $"; {s.Of.Colours.Count(c => c != null)} of 3 colours{(s.Of.Recolour ? ", needed" : "")}");
                None(s.For, now, byPage);
                Drop(s);
                return true;
            }
            if (s.Of == null && now - s.Since < FacePace.Settled(seen, fm != null && !_noAsk)) return false;   // a badge's image has had its size from the start
            if (_copied >= FacePace.AFrame) { s.LookAt = now; return false; }   // two a frame: the next has it
            _copied++;
            Sw.Restart();
            var made = Make(img, fm, s.For, out string how);
            double ms = Sw.Elapsed.TotalMilliseconds;
            _copyMs += ms;
            if (ms > _copyMax) _copyMax = ms;
            if (!made) None(s.For, now);
            else
            {
                s.For.State = St.Ready;
                s.For.Fm = seen;
                _done++;
                _came += now - s.At; _cameMax = Math.Max(_cameMax, now - s.At);
                SquadIn(s.For, true);
                if (s.For.Early) { s.For.Early = false; _early++; }
            }
            if (s.For.Crest ? _crestFirsts++ < 2 : _firsts++ < 3) Out.Line($"faces: a {(s.For.Crest ? "badge" : "picture")} in {(now - s.At) * 1000f:0} ms ({how}; {_scale:0.000} points a unit; FM's '{seen}')");
            Drop(s);
            return true;
        }
        catch (Exception e)
        {
            None(s.For, now);
            Drop(s);
            if (s.Of != null) CrestError("badge's picture", e); else Error("picture", e);
            return true;
        }
    }

    private static void Drop(Source s)
    {
        try { s.Root?.Unbind(true); } catch { }
        if (s.Of != null)
        {
            Fm.Release(s.Of.Asks);
            try { s.Of.Img?.ClearImage(); } catch { }   // the rows have their own copy
        }
        try { s.El.RemoveFromHierarchy(); } catch { }
    }

    // The image in FM's template that has something in it (it has one a kind of picture).
    private static UnityEngine.UIElements.Image Picture(VisualElement e, int depth)
    {
        if (e == null || depth > 24) return null;
        var img = e.TryCast<UnityEngine.UIElements.Image>();
        if (img != null && (img.sprite != null || img.image != null)) return img;
        for (int i = 0; i < e.hierarchy.childCount; i++)
        {
            var hit = Picture(e.hierarchy[i], depth + 1);
            if (hit != null) return hit;
        }
        return null;
    }

    private static bool _noAsk;
    private static int _copied, _faceNone;   // copied this frame
    private static float _came, _cameMax;    // how long they took to come
    private static double _copyMs, _copyMax;
    private static int _small;   // pictures with fewer points than their circle: soft ones, for the log

    // The picture at each of the widths wanted that isn't there yet. FM's image makes them itself, as for its own rows (its filter sharpens small
    // ones): told how many points it fills, it is asked to make its picture again, at once. Where it doesn't, or where they are more than
    // the 128 it goes up to, the full picture it shows is scaled down here (Copy). False: there is no picture.
    private static bool Make(UnityEngine.UIElements.Image img, SI.UI.Image fm, Face f, out string how)
    {
        float k = _scale > 0f ? _scale : 1.5f;
        int row = FaceSize.Px(FaceSize.Row, k);
        foreach (float size in FaceSize.All) f.Want.Add(FaceSize.Px(size, k));
        how = "full " + Copied(img);
        var made = new List<(int Px, Texture2D Tex)>();
        try
        {
            foreach (int px in f.Want)
            {
                if (px <= 0 || f.Has(px)) continue;
                if (fm != null && !_noAsk)
                    try { fm.m_contentPixelSize = new Vector2(px, px); fm.RebuildForLayout(); }
                    catch (Exception e) { _noAsk = true; Error("FM's own copy", e); }
                bool none = img.sprite == null && img.image == null;
                var tex = none ? null : Copy(img, px);
                if (tex == null) { Destroy(made.Select(m => m.Tex)); how += ", then none"; return false; }
                made.Add((px, tex));
                how += $", {Copied(img)} kept at {tex.width}x{tex.height}";
                if (px == row && Math.Max(tex.width, tex.height) < px) _small++;
            }
        }
        catch { Destroy(made.Select(m => m.Tex)); throw; }
        foreach (var (px, tex) in made) f.Tex[px] = tex;
        return true;
    }

    private static string Copied(UnityEngine.UIElements.Image img)
    {
        var sp = img.sprite;
        if (sp != null) return $"sprite {sp.rect.width:0}x{sp.rect.height:0}";
        return img.image != null ? $"{img.image.width}x{img.image.height}" : "none";
    }

    // A copy of the image as shown, at most px points a side, on the graphics card (FM's own can't be read, and goes with its
    // element). A large one is halved until it is at most twice the size wanted, so nothing of it is skipped.
    private static Texture2D Copy(UnityEngine.UIElements.Image img, int px)
    {
        Texture src;
        var part = new Rect(0f, 0f, 1f, 1f);
        var sp = img.sprite;
        if (sp != null)
        {
            src = sp.texture;
            var r = sp.textureRect;
            part = new Rect(r.x / src.width, r.y / src.height, r.width / src.width, r.height / src.height);
        }
        else
        {
            src = img.image;
            var uv = img.uv;
            if (uv.width > 0.01f && uv.height > 0.01f) part = uv;
        }
        float w = src.width * part.width, h = src.height * part.height;
        if (w < 1f || h < 1f) return null;
        var (tw, th) = FaceSize.Fit(w, h, px);
        var steps = FaceSize.Steps(w, h, tw, th);
        var before = RenderTexture.active;
        RenderTexture last = null;
        try
        {
            foreach (var (sw, sh) in steps)
            {
                var rt = RenderTexture.GetTemporary(sw, sh, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                rt.filterMode = FilterMode.Bilinear;
                if (last == null) Graphics.Blit(src, rt, new Vector2(part.width, part.height), new Vector2(part.x, part.y));
                else { Graphics.Blit(last, rt); RenderTexture.ReleaseTemporary(last); }
                last = rt;
            }
            var tex = new Texture2D(tw, th, TextureFormat.RGBA32, false, false)
            {
                name = "olr-face", hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear,
            };
            Graphics.CopyTexture(last, tex);
            return tex;
        }
        finally
        {
            RenderTexture.active = before;
            if (last != null) RenderTexture.ReleaseTemporary(last);
        }
    }

    private static bool Load()
    {
        _vta = PlayerIcon.LoadTemplate(Guid, Keep);
        if (_vta != null) { Out.Line("faces: FM's player picture template loaded"); return true; }
        _failed = true;
        Out.Line("faces: FM's player picture template did not load; rows keep the plain circle");
        return false;
    }

    private static void Summary()
    {
        int n = _done + _none;
        if (n > 0 && _sums++ < 12) Out.Line($"faces: {_done} pictures fetched ({_early} before their rows), {_none} not found, there after {_came / Math.Max(1, _done) * 1000f:0} ms (at most {_cameMax * 1000f:0}), {_startMs / Math.Max(1, n):0.00} ms each to start (at most {_startMax:0.0}), {_copyMs / Math.Max(1, _done):0.00} ms to copy (at most {_copyMax:0.0}), {_small} too small for their circle; {Known.Count} known, {Waiting.Count} rows still waiting, {Ahead} to fetch ahead{(_slowest > 0f ? $"; the slowest frame while fetching ahead {_slowest * 1000f:0} ms" : "")}");
        _done = _none = _small = _early = 0;
        _startMs = _startMax = _copyMs = _copyMax = 0;
        _came = _cameMax = _slowest = 0f;
        _batchAt = -1f;
    }
}
