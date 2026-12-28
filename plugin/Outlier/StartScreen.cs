using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Il2CppInterop.Runtime;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// FM's start screen (owner 25 Dec 2026 00:04: "Go with 1" = a picture from your last match behind it; "If it can't hold an image through restarts of the game, use
// this idea" = the dressing room's dimmed shirts at the edge). The skin's template has the club, its date, Continue and FM's own choices (startmenus.py) and works
// without any of this. Here come the picture, where the club stands, its form, the last and the next match, from the files StartKeep.cs has made. Without a picture
// FM's own dressing room shows at the right edge, and the next match stands large beside the club, on the club's field: its colour, darkened, with its badge large and
// faint in it, running softly into the room (the "Club field" of Home and the match page; the owner 25 Dec 2026 12:07, on 0.28: "Clunky and blocky. Make it better").
internal static class StartScreen
{
    private const string Part = "startscreen", Pictured = "olr-start-pictured"; private const float Come = 0.7f, Drift = 40, Grow = 0.045f;
    private static (byte[], int, int)? _dots;               // the field, worked out away from the game's thread
    private static readonly string[] Asks = { "GameSummaryTeamName", "GameSummaryDate", "GameSummaryTeamUniqueID", "TitlebarBackgroundColour" };
    private sealed class Found { public StartNote Note; public (byte[] Rgba, int W, int H)? Picture, Last, Next; public string Said = ""; }
    private static VisualElement _root, _pic, _facts, _games, _field, _mark; private static Texture2D _soft; private static double _fieldAt, _picAt = -1; private static bool _seen; private static Texture2D _tex, _lastTex, _nextTex; private static string _club, _date, _id, _for; private static uint? _colour; private static float _from, _asked; private static int _tries, _round, _faults; private static Task<Found> _looking; private static bool _off;
    private static void Say(string s) => Out.Line($"{Part}: {s}");

    // Every screen FM opens
    internal static void Opened(VisualElement e)
    {
        if (_off || e == null || !StartKeep.On || !(e.name ?? "").Contains("MainMenu") && e.name != "intro-panel") return;
        var root = e.ClassListContains("olr-start") ? e : First(e, "olr-start"); if (root == null || _root != null && _root.Pointer == root.Pointer && _root.panel != null) return;
        Leave(); _root = root; _from = _asked = Time.realtimeSinceStartup; _tries = 0; Ask();
    }
    private static void Leave()
    {
        _round++; Bare(); _swells.Clear(); _keep.Clear(); _sought = 0; foreach (var e in new[] { _pic, _facts, _games, _field }) try { e?.RemoveFromHierarchy(); } catch { }
        foreach (var t in new[] { _tex, _lastTex, _nextTex, _soft }) if (t != null) UnityEngine.Object.Destroy(t);
        _root = _pic = _facts = _games = _field = _mark = null; _note = null; _tex = _lastTex = _nextTex = _soft = null; _seen = false; _club = _date = _id = _for = null; _colour = null; _looking = null; _picAt = -1;
    }

    private static void Ask()
    {
        int round = _round; _tries++;
        void One(int i, Action<TypedValue> to) => Fm.Once("app.LastSaveSummary." + Asks[i], v => { if (round == _round) to(v); });
        One(0, v => { _club = ClubAsk.Str(v); if (_club != "" && _root?.Q("club_name_data", (string)null) is { } l) l.style.fontSize = StartNotes.NameSize(_club, Wide); }); One(1, v => _date = ClubAsk.Str(v)); One(2, v => _id = StartKeep.Number(v)); One(3, v => { if (ClubAsk.Colour(v) is { } c) _colour = c; Ink(); });
    }

    internal static void Tick(float now)
    {
        if (_root == null) return;
        try
        {
            if (_root.panel == null) { if (now - _from > 3) Leave(); return; }
            // FM may still be reading its last save: asked for again, less and less often
            if (_tries < 5 && now - _asked > _tries * 1.5f) { _asked = now; Ask(); }
            if (_club is { Length: > 0 } && _date != null && _looking == null && $"{_club}|{_date}|{_id}" is var key && key != _for) { _for = key; bool soft = _soft == null; string c = _club, d = _date, i = _id ?? ""; _looking = Task.Run(() => { var got = Look(c, d, i); if (got.Picture == null && soft) _dots = StartNotes.FieldDots(); return got; }); }
            if (_looking is { IsCompleted: true } done) { _looking = null; if (done.IsFaulted) Say("the files: " + Hover.FirstLine(done.Exception?.InnerException?.Message ?? "")); else Show(done.Result, now); }
            if (_pic != null) Move(); else Ground(now);
            // FM makes the career's tile anew when the screen's size is changed (0.47.0, 28 Dec 2026): what stood in it went with the old one
            if (_facts != null && _facts.panel == null && _note != null && now >= _againAt) { _againAt = now + 0.5f; if (_root.Q("club_name_data", (string)null) is { } l && _club is { Length: > 0 }) l.style.fontSize = StartNotes.NameSize(_club, Wide); Facts(_note); }
            Swell(now);
        }
        catch (Exception e) { _off = ++_faults >= 3; Say($"{(_off ? "off for this session" : "fault")}: {Hover.FirstLine(e.Message)} {ClubPage.Where(e)}"); try { Leave(); } catch { _root = null; } }
    }
    internal static bool Moving => _root != null && (_pic != null || Growing() || _field != null && Beat.Clock - _fieldAt < Come);
    internal static void Between() { if (_root.panel == null) return; if (_pic != null) Move(); if (_field != null) Coming(); Swelled(); }
    internal static bool Up => _root != null && ClubStage.Showing(_root);
    private static void Bare() => _root?.RemoveFromClassList(Pictured);

    // Away from the game's thread: only files
    private static Found Look(string club, string date, string id)
    {
        var f = new Found(); string dir = StartKeep.Dir; if (!Directory.Exists(dir)) { f.Said = "nothing kept yet"; return f; }
        var notes = new List<StartNote>(); foreach (string p in Directory.GetFiles(dir, "note-*.txt")) try { notes.Add(StartNotes.Read(File.ReadAllText(p))); } catch { }
        f.Note = StartNotes.For(notes, id, club, StartNotes.DateOf(date));
        (byte[], int, int)? Read(string name) { try { return string.IsNullOrEmpty(name) || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || !File.Exists(Path.Combine(dir, name)) ? null : PngOut.Read(File.ReadAllBytes(Path.Combine(dir, name))); } catch (Exception e) { f.Said += $" {name}: {e.Message}"; return null; } }
        // the picture is kept under the name the match gave the club, which may be the short one
        string pic = Directory.GetFiles(dir, "picture-*.png").Where(p => StartNotes.Same("", Path.GetFileNameWithoutExtension(p).Substring(8), "", club)).OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault();
        f.Picture = Read(pic == null ? null : Path.GetFileName(pic)); f.Last = Read(f.Note?.Last?.Badge); f.Next = Read(f.Note?.Next?.Badge);
        f.Said = $"{notes.Count} notes, {(f.Note == null ? "none for this save" : $"one of {f.Note.Date}")}, {(f.Picture == null ? "no picture" : $"picture {f.Picture.Value.W} x {f.Picture.Value.H}")}{f.Said}"; return f;
    }

    private static Texture2D Make((byte[] Rgba, int W, int H)? of, string name)
    {
        if (of is not { } p) return null;
        var t = new Texture2D(p.W, p.H, TextureFormat.RGBA32, false, false) { name = name, hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        unsafe { fixed (byte* b = p.Rgba) t.LoadRawTextureData((IntPtr)b, p.Rgba.Length); } t.Apply(false, true); return t;
    }

    private static void Show(Found f, float now)
    {
        float t0 = Time.realtimeSinceStartup; BlackBox.Made(Part); foreach (var e in new[] { _pic, _facts, _games }) e?.RemoveFromHierarchy(); _pic = _facts = _games = null;
        foreach (var t in new[] { _tex, _lastTex, _nextTex }) if (t != null) UnityEngine.Object.Destroy(t);
        _tex = Make(f.Picture, "olr-start-picture"); _lastTex = Make(f.Last, "olr-start-last"); _nextTex = Make(f.Next, "olr-start-next");
        if (_tex != null)
        {
            _pic = Plain("olr-start-picture"); var s = _pic.style; s.position = Position.Absolute; s.left = s.top = s.right = s.bottom = 0; s.opacity = 0; s.backgroundImage = new StyleBackground(Background.FromTexture2D(_tex)); s.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover);
            _root.hierarchy.Insert(0, _pic); _picAt = Beat.Clock; _root.AddToClassList(Pictured);
        }
        else Bare();
        _seen = true; if (_pic != null && _field != null) { _field.RemoveFromHierarchy(); _field = _mark = null; }
        _note = f.Note; if (f.Note is { } n) { Facts(n); Games(n, _tex != null); }
        Say($"{f.Said}; shown {(now - _from) * 1000:0} ms after FM opened it, in {(Time.realtimeSinceStartup - t0) * 1000:0.0} ms");
    }
    // It comes on, and then grows by a little over the first forty seconds
    private static void Move()
    {
        float t = (float)(Beat.Clock - _picAt), on = Math.Clamp(t / Come, 0, 1); if (_pic.style.opacity.value != on) _pic.style.opacity = on;
        if (t > Drift + 1) return; float k = Math.Clamp(t / Drift, 0, 1), g = 1 + Grow * Mathf.Sin(k * Mathf.PI / 2); _pic.style.scale = new StyleScale(new UnityEngine.UIElements.Scale(new Vector3(g, g, 1)));
    }

    // ---- the buttons grow under the mouse (owner 25 Dec 2026 18:32, on 0.33: "Exaggerate the selection blow up"). The style sheet has the same sizes, at once; here
    // they come and go smoothly, on a value of the element itself, which goes before the sheet's
    private sealed class Swelling { public VisualElement On; public IntPtr Of; public float Big, P, Shown = -1; public bool Over; }
    private static readonly List<Swelling> _swells = new(); private static readonly List<object> _keep = new(); private static float _sought;
    private static void Swell(float now)
    {
        // FM fills its tiles some time after it opens the page
        if (now - _from < 20 && now - _sought > 0.25f)
        {
            _sought = now; if (First(_root, "olr-career-button") is { } go && First(go, "olr-primary") is { } button) Add(go, button, StartNotes.ContinueBig);
            var rows = UQueryExtensions.Query(_root).Class("layout-tile-base-container").ToList(); for (int i = 0; i < rows.Count; i++) Add(rows[i], rows[i], StartNotes.ChoiceBig);
        }
        Swelled();
    }
    private static bool Growing() { foreach (var s in _swells) if (s.Over ? s.P < 1 : s.P > 0) return true; return false; }
    private static void Swelled()
    {
        float by = Beat.Step;
        foreach (var s in _swells)
        {
            s.P = StartNotes.SwellStep(s.P, s.Over, by); float k = StartNotes.SwellSize(s.P, s.Big); if (k == s.Shown) continue;
            s.Shown = k; s.On.style.scale = new StyleScale(new UnityEngine.UIElements.Scale(new Vector3(k, k, 1)));
        }
    }
    private static void Add(VisualElement under, VisualElement grows, float big)
    {
        foreach (var o in _swells) if (o.Of == under.Pointer) return;
        var s = new Swelling { On = grows, Of = under.Pointer, Big = big }; _swells.Add(s);
        Action<PointerEnterEvent> a = _ => s.Over = true; Action<PointerLeaveEvent> z = _ => s.Over = false;
        var da = DelegateSupport.ConvertDelegate<EventCallback<PointerEnterEvent>>(a); var dz = DelegateSupport.ConvertDelegate<EventCallback<PointerLeaveEvent>>(z);
        _keep.Add(a); _keep.Add(z); _keep.Add(da); _keep.Add(dz); under.RegisterCallback(da); under.RegisterCallback(dz);
    }

    // ---- the club's field, while there is no picture
    private static void Ground(float now)
    {
        if (_field == null)
        {
            bool none = _club is not { Length: > 0 } && now - _from > 2; if (!none && (!_seen || _colour == null)) return;      // no career yet: a field without a club
            var shade = First(_root, "olr-start-shade"); if (shade?.hierarchy.parent is not { } home) return;
            _soft = Soft(); _field = Plain("olr-start-field"); Fill(_field); _field.style.opacity = 0; _fieldAt = Beat.Clock;
            uint ink = none ? Olr.EdgeStrong : _colour.Value; var c = Plain("olr-start-colour"); Fill(c); c.style.backgroundImage = new StyleBackground(Background.FromTexture2D(_soft)); c.style.backgroundSize = new BackgroundSize(Length.Percent(100), Length.Percent(100)); c.style.unityBackgroundImageTintColor = KeyFindings.Hex(HomePlan.FieldGround(ink)); _field.Add(c);
            home.hierarchy.Insert(home.hierarchy.IndexOf(shade) + 1, _field);
        }
        Coming(); if (_mark == null && Beat.Clock - _fieldAt < 20 && Beat.Count % 10 == 0) Mark();
    }
    private static void Coming()
    {
        float on = Math.Clamp((float)(Beat.Clock - _fieldAt) / Come, 0, 1); if (_field.style.opacity.value != on) _field.style.opacity = on;
    }
    private static void Fill(VisualElement e) { var s = e.style; s.position = Position.Absolute; s.left = s.top = s.right = s.bottom = 0; }
    // The badge FM shows over the club's name, once it has one, in a size of its own
    private static void Mark()
    {
        foreach (string name in new[] { "Club", "Nation" })
        {
            if (_root.Q(name, (string)null)?.TryCast<SI.Bindable.SIImage>() is not { } of || string.IsNullOrEmpty(of.m_imageAddressableID) || !of.areAncestorsAndSelfDisplayed) continue;
            const float size = 1040; var m = new SI.Bindable.SIImage { name = "olr-start-mark", pickingMode = PickingMode.Ignore, scaleMode = ScaleMode.ScaleToFit }; var s = m.style;
            s.position = Position.Absolute; s.width = s.height = size; s.left = StartNotes.MarkAt * Wide - size / 2; s.top = Length.Percent(50); s.marginTop = -size / 2; s.paddingLeft = s.paddingRight = s.paddingTop = s.paddingBottom = 0; s.opacity = 0.035f; s.flexShrink = 0;
            _mark = m; _field.style.overflow = Overflow.Hidden; _field.Add(m); m.SetImage(of.m_imageAddressableID, null); return;
        }
    }
    private static Texture2D Soft()
    {
        var d = _dots ?? StartNotes.FieldDots(); _dots = null; return Make(d, "olr-start-soft");
    }

    private static float Wide => _root?.layout.width is > 100 and var w ? w : 2257;
    private static VisualElement First(VisualElement e, string cls) => UQueryExtensions.Query(e).Class(cls).First();
    // Placed and sized here, not in a style sheet: every rule there is looked at on every page of the game
    private static VisualElement Plain(string name, bool row = false) { var e = new VisualElement { name = name, pickingMode = PickingMode.Ignore }; e.style.flexShrink = 0; if (row) { e.style.flexDirection = FlexDirection.Row; e.style.alignItems = Align.Center; } return e; }
    private static void Margin(VisualElement e, float left, float top, float right, float bottom) { var s = e.style; s.marginLeft = left; s.marginTop = top; s.marginRight = right; s.marginBottom = bottom; }
    private static Label Word(VisualElement into, string text, float size, bool narrow = false)
    {
        var l = KeyFindings.Lbl(into, text, size, KeyFindings.Text); l.enableRichText = false; l.style.whiteSpace = WhiteSpace.NoWrap; if (!narrow) return l;
        l.AddToClassList("thematic-sm"); l.style.unityFontStyleAndWeight = FontStyle.Normal; return l;
    }

    // Behind the date: where the club stands, and its last five results
    private static StartNote _note; private static float _againAt;
    private static void Facts(StartNote n)
    {
        var at = First(_root, "olr-career-facts"); if (at == null) return; string stands = StartNotes.Stands(n); if (stands == "" && n.Form.Count == 0) return;
        _facts = Plain("olr-start-facts", true); if (stands != "") Margin(Word(_facts, stands, 20), 0, 0, 25, 0);
        foreach (int r in n.Form)
        {
            var l = Word(_facts, r > 0 ? "W" : r < 0 ? "L" : "D", 15); var s = l.style; s.width = s.height = 29; Margin(l, 0, 0, 5, 0); s.color = KeyFindings.Hex(Olr.OnFill); s.unityFontStyleAndWeight = FontStyle.Bold; s.unityTextAlign = TextAnchor.MiddleCenter;
            s.backgroundColor = KeyFindings.Hex(Sheet.Went(r)); KeyFindings.Radius(l, 4);
        }
        at.Add(_facts);
    }

    // Over a picture both matches stand at the foot, side by side; beside the dressing room the next one is large, the last one under it
    private static void Games(StartNote n, bool pictured)
    {
        if (n.Last == null && n.Next == null) return; _games = Plain("olr-start-games", pictured); var at = _games.style; at.position = Position.Absolute; if (pictured) { at.right = 81; at.bottom = 40; } else { at.left = 0.48f * Wide; at.top = 189; }
        void One(Texture2D badge, string head, string line, string more, bool large)
        {
            var g = Plain("olr-start-game", !large); if (large) { g.style.alignItems = Align.FlexStart; Margin(g, 0, 0, 0, 72); } else if (pictured) Margin(g, 58, 0, 0, 0);
            if (badge != null)
            {
                var b = Plain("olr-start-badge"); b.style.width = b.style.height = large ? 145 : 62; if (large) Margin(b, -8, 0, 0, 20); else Margin(b, 0, 0, 17, 0);
                b.style.backgroundImage = new StyleBackground(Background.FromTexture2D(badge)); b.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain); g.Add(b);
            }
            var w = Plain("olr-start-words"); Word(w, head, large ? 20 : 16); Word(w, line, large ? StartNotes.LineSize(line, Wide) : 41, true); if (more != "") Word(w, more, 20); g.Add(w); _games.Add(g);
        }
        void Last() { if (n.Last != null) One(_lastTex, "Last match", StartNotes.LastLine(n), "", false); }
        if (pictured) Last();
        if (n.Next != null) One(_nextTex, pictured ? StartNotes.NextHead(n) : "Next match", StartNotes.NextLine(n), pictured ? "" : StartNotes.NextMore(n), !pictured);
        if (!pictured) Last();
        _root.hierarchy.Add(_games);
    }

    // The words on Continue, on the club's own colour
    private static void Ink()
    {
        if (_root == null || _colour is not { } c) return; var ink = KeyFindings.Hex(StartNotes.InkOn(c));
        foreach (var go in UQueryExtensions.Query(_root).Class("olr-primary").ToList()) { if (First(go, "olr-primary-text") is { } l) l.style.color = ink; if (First(go, "ui-concepts-chevron-right_small") is { } a) a.style.unityBackgroundImageTintColor = ink; }
    }
}
