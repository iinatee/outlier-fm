using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using SI.Core;
using UnityEngine;

namespace Outlier;

// What the start screen shows of the last career, kept in files while the career is played (outlier-probe\start), so that it is there after a restart of the game:
//  * a picture of the last match: FM's own match camera a second into the first highlight, then again as your side scores (MatchGround.cs says when that camera may be
//    asked). It waits on the graphics card till the highlight is over: each strip read back holds the game up for a
//    moment, so they are read, one a frame, only while the match page has the screen or once the match is over. It is written away from the game's thread.
//  * a note of where the club stands and its last and next match, as Home has read them (HomeSite), with the two badges as Outlier has them already (Faces).
// StartScreen.cs shows them.
internal static class StartKeep
{
    private const string Part = "startkeep"; internal const string Setting = "StartScreen";
    private const int High = 1440, Strip = 90, Wait = 30, Most = 4; private const float BadgeSize = 110, BadgeBy = 40;
    internal static string Dir => Path.Combine(Out.Dir, "start");
    private static bool _off; private static int _faults;
    private static void Note(string s) => Out.Line($"{Part}: {s}");
    private static void Fault(string what, Exception e) { if (++_faults >= 4) { _off = true; Drop(); } Note($"{(_off ? "off for this session, " : "")}{what}: {Hover.FirstLine(e.Message)} {ClubPage.Where(e)}"); }
    internal static bool On => !_off && Settings.On(Setting);

    // ---- the picture
    private static RenderTexture _pic; private static Texture2D _strip; private static byte[] _dots; private static int _row, _calm, _shots; private static float _matchAt = -1; private static string _file; private static Task _writing;

    // How large FM's camera is to draw, where one is wanted: the screen's shape and at most 1,440 rows
    internal static (int W, int H) Size(float w, float h) { int high = Math.Clamp(Screen.height, 720, High); return (Mathf.Clamp(Mathf.RoundToInt(high * w / Math.Max(1, h)), 960, 3440) & ~3, high); }
    internal static bool Free => On && _pic == null && (_writing == null || _writing.IsCompleted);
    // One more of this match: in place of one that still waits, never of one that is being read
    internal static bool Again { get { if (_matchAt < MatchMode.EndedAt) _shots = 0; return On && _row == 0 && (_writing == null || _writing.IsCompleted) && _shots is > 0 and < Most; } }

    // MatchGround has drawn one: it is ours from here on
    internal static void Take(RenderTexture pic, string club)
    {
        if (_matchAt < MatchMode.EndedAt) _shots = 0; _matchAt = Time.realtimeSinceStartup; _shots++;
        Drop(); string name = club != "" ? club : _club; _pic = pic; _calm = 0; _file = StartNotes.Slug(name) is { Length: > 0 } s ? $"picture-{s}.png" : null;
        if (_file == null) { Note("no club's name for the picture"); Drop(); }
    }
    private static void Drop() { try { if (_pic != null) { _pic.Release(); UnityEngine.Object.Destroy(_pic); } if (_strip != null) UnityEngine.Object.Destroy(_strip); } catch { } _pic = null; _strip = null; _dots = null; _row = 0; }

    private static void Read()
    {
        // never in a highlight, not even the rest of one begun
        if (MatchMode.Live && !MatchGround.Page) { _calm = 0; return; }
        if (_calm++ < Wait) return;
        int w = _pic.width, h = _pic.height; _dots ??= new byte[w * h * 4]; int rows = Math.Min(Strip, h - _row);
        if (_strip == null || _strip.height != rows) { if (_strip != null) UnityEngine.Object.Destroy(_strip); _strip = new Texture2D(w, rows, TextureFormat.RGBA32, false, false) { hideFlags = HideFlags.HideAndDontSave }; }
        // the strip is drawn by itself first: where a part of a picture begins differs between graphics systems, a whole one is read the same in all
        BlackBox.Made(Part); var before = RenderTexture.active; var part = RenderTexture.GetTemporary(w, rows, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        try { Graphics.Blit(_pic, part, new Vector2(1, (float)rows / h), new Vector2(0, (float)_row / h)); RenderTexture.active = part; _strip.ReadPixels(new Rect(0, 0, w, rows), 0, 0, false); } finally { RenderTexture.active = before; RenderTexture.ReleaseTemporary(part); }
        Copy(_strip, _dots, _row * w * 4); _row += rows; if (_row < h) return;
        var dots = _dots; string file = _file; int shot = _shots; Drop(); _writing = Task.Run(() => Save(file, dots, w, h, false)); Note($"picture {shot} of this match, {w} x {h}, is on its way to {file}");
    }
    private static unsafe void Copy(Texture2D from, byte[] to, int at) { var raw = from.GetRawTextureData(); if (at < 0 || at + raw.Length > to.Length) throw new InvalidOperationException($"{raw.Length} dots at {at} of {to.Length}"); System.Runtime.InteropServices.Marshal.Copy(raw.Pointer + 4 * IntPtr.Size, to, at, raw.Length); }

    // Away from the game's thread. A file is whole or not there: it gets its name once it is written
    private static void Save(string file, byte[] dots, int w, int h, bool clear)
    {
        try
        {
            Directory.CreateDirectory(Dir); string to = Path.Combine(Dir, file), part = to + ".part"; using (var f = File.Create(part)) PngOut.Write(f, dots, w, h, clear); File.Move(part, to, true);
            if (file.StartsWith("picture-", StringComparison.Ordinal)) Tidy("picture-*.png", StartNotes.Pictures);
        }
        catch (Exception e) { Note($"{file} not written: {Hover.FirstLine(e.Message)}"); }
    }
    private static void Tidy(string kind, int most) { foreach (string f in StartNotes.TooMany(new DirectoryInfo(Dir).GetFiles(kind).Select(f => (f.FullName, f.LastWriteTimeUtc)), most)) File.Delete(f); }

    // ---- the note
    private sealed class Badge { public Named Of; public string File; public float At; }
    private static readonly List<Badge> _badges = new(); private static readonly HashSet<string> _done = new(); private static string _club = "", _id = "", _said; private static object _askedOf;

    // Home has everything FM will say today
    internal static void Keep(HomeFacts f)
    {
        if (!On || !f.Us.Team.Is || f.Today.Y == 0) return;
        try
        {
            StartMatch M(Game g) => g == null ? null : new StartMatch { Opp = g.Opp.Name, Home = g.Home, Neutral = g.Neutral, Score = g.Score, Time = g.Time, Comp = g.Comp.Name, Date = TransferPlan.DateOf(g.Day), Badge = Want(g.Opp) };
            _club = f.Us.Team.Name;
            var n = new StartNote { Club = _club, Id = _id, Date = f.Today, Place = f.Us.Place, League = f.League.Name, Colour = f.Colour, Last = M(f.Last), Next = M(f.Next) }; n.Form.AddRange(f.Us.Form.Where(x => x is >= -1 and <= 1).TakeLast(5));
            string text = StartNotes.Write(n); if (text == _said) return; _said = text;
            string file = $"note-{StartNotes.Slug(_club)}-{n.Date.Y}-{n.Date.M:00}-{n.Date.D:00}.txt";
            Task.Run(() => { try { Directory.CreateDirectory(Dir); string to = Path.Combine(Dir, file); File.WriteAllText(to + ".part", text); File.Move(to + ".part", to, true); Tidy("note-*.txt", StartNotes.Notes); Tidy("badge-*.png", 3 * StartNotes.Notes); } catch (Exception e) { Note($"{file} not written: {Hover.FirstLine(e.Message)}"); } });
            Note($"{file}: {(n.Place == "" ? "no position" : n.Place)}, form of {n.Form.Count}, last {(n.Last == null ? "none" : n.Last.Score)}, next {(n.Next == null ? "none" : n.Next.Date.ToString())}, team's number {(_id == "" ? "not known" : "known")}");
        }
        catch (Exception e) { Fault("the note", e); }
    }

    private static string Want(Named team)
    {
        if (!team.Is) return ""; string file = $"badge-{StartNotes.Slug(team.Name)}.png"; if (!_done.Add(file)) return file;
        _badges.Add(new Badge { Of = team, File = file, At = Time.realtimeSinceStartup }); if (team.Ref is Il2CppSystem.Object o) Faces.Fetch(team.Raw, team.Name, () => o, true, BadgeSize, (Faces.Of)team.Kind); return file;
    }
    private static void Badges(float now)
    {
        var b = _badges[0]; bool late = now - b.At > BadgeBy; var tex = Faces.Kept(b.Of.Raw, b.Of.Name, (Faces.Of)b.Of.Kind);
        if ((tex == null || tex.width < 120) && !late) { if (_badges.Count > 1) { _badges.RemoveAt(0); _badges.Add(b); } return; }
        _badges.RemoveAt(0); if (tex == null) { _done.Remove(b.File); return; }
        int w = tex.width, h = tex.height; var to = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); var before = RenderTexture.active; Texture2D t = null; var dots = new byte[w * h * 4];
        try { BlackBox.Made(Part); Graphics.Blit(tex, to); RenderTexture.active = to; t = new Texture2D(w, h, TextureFormat.RGBA32, false, false) { hideFlags = HideFlags.HideAndDontSave }; t.ReadPixels(new Rect(0, 0, w, h), 0, 0, false); Copy(t, dots, 0); }
        finally { RenderTexture.active = before; RenderTexture.ReleaseTemporary(to); if (t != null) UnityEngine.Object.Destroy(t); }
        string file = b.File; Task.Run(() => Save(file, dots, w, h, true));
    }

    internal static void NewSave() { _club = _id = ""; _said = null; _askedOf = null; _badges.Clear(); _done.Clear(); }

    internal static void Tick(float now)
    {
        if (_off) return;
        try
        {
            if (_pic != null) { Read(); return; }
            if (_id == "" && ClubOurs.Team is { } t && !ReferenceEquals(t, _askedOf)) { _askedOf = t; Fm.Request(t, "UniqueId", v => _id = Number(v)); }
            if (_badges.Count > 0 && !MatchMode.Live && Time.frameCount % 5 == 0) Badges(now);
        }
        catch (Exception e) { Drop(); Fault("fault", e); }
    }
    // FM's number of a team as text, whichever way it gives it
    internal static string Number(TypedValue v) { double d = ClubAsk.Number(v); return double.IsNaN(d) ? ClubAsk.Str(v) : d.ToString("0", Sheet.Inv); }
}
