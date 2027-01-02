using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using BepInEx;
using FM.UI;
using HarmonyLib;
using SI.Interop;
using SI.Bindable;
using SI.Core;
using UnityEngine;

namespace Outlier;

// Keeps FM's messages (MessageBook): each as text by itself as it comes, and those archived by hand out of FM's list (owner 2 Jan 2027: "Can you look at implementing an ability to archive
// messages? Currently the game only seems to hold 150").
//  * FM's list (human.HumanPortalFilteredMessages) has a row with FM's number for each message. It is asked for once a career is known, when more mail comes, with a new day and as Messages opens; what
//    FM gives its own list is taken too, which costs no question. Of a number not seen in this session the title and the day are asked; what the book hasn't got is read in full. A few at a time, in
//    the quiet moments the other background reads use, and nothing is open as FM begins a Continue.
//  * The file is BepInEx/config/outlier-messages/<career>.txt. Lines are only added to its end, on another thread. FM's save is never touched, and FM is never told of anything here.
//  * Out of the inbox: the list FM gives its own list (MessagesStreamedObjectList.SetList) is replaced by one without those archived by hand. FM keeps them, they are only not shown. Only once the
//    title and day have been found the same as in the book: FM's number alone could be another message's in another save.
// [Views] MessageArchive. Log: "archive:", with counts alone.
internal static class MessageKeep
{
    internal const string Part = "archive"; private const string Path_ = "HumanPortalFilteredMessages"; private const int Batch = 12, Tries = 3; private const float AskBy = 5f;

    internal static MessageBook Book { get; private set; }      // null: not read yet
    internal static int Version { get; private set; }           // something in it, or of what FM still has, is another
    internal static bool On => _faults < 4 && Settings.On("MessageArchive") && !Settings.PartOff(Part);

    private sealed class Row { public TypedValue V; public int Uid, Day = -1, Tries; public string Raw, Title = "", Time = "", Body = "", From = "", FromRaw = ""; public List<int> Tags = new(); public bool Full; public string Key = ""; }
    private static readonly Dictionary<int, TypedValue> Rows_ = new();      // what FM has now, by its number, as far as it was given
    private static readonly Dictionary<int, string> Known = new();          // the numbers looked at in this session, and what the book calls each
    private static readonly List<Row> Queue_ = new(); private static List<Row> _now; private static ClubAsk _a, _list; private static bool _full;
    private static bool _mute; private static int _twins; private static float _from, _listAt, _againAt; private static string _career = "", _looked = "", _file = ""; private static bool _due = true, _told; private static int _notes, _faults, _gen, _new, _dumb; private static double _ms;
    private static Task<(MessageBook Book, string File, bool Cut, string Said)> _reading; private static bool _cut;
    private static readonly List<(string File, string Line)> Left = new(); private static List<(string File, string Line)> _writing; private static Task _write; private static int _failed;

    internal static void Note(string s) { if (_notes++ < 120) Out.Line($"{Part}: {s}"); }
    private static void Fault(string where, Exception e) { Out.Line($"{Part}: {where}: {Hover.FirstLine(e.Message)} {ClubPage.Where(e)}"); if (++_faults == 4) { Out.Line($"{Part}: off for this session"); _give = true; } }
    internal static string Folder => Path.Combine(Paths.ConfigPath, "outlier-messages");
    internal static string PicOf(string pic) => _file == "" || pic == "" ? null : Path.Combine(Folder, Path.GetFileNameWithoutExtension(_file), Path.GetFileName(pic));

    // ---- for the page ------------------------------------------------------------------------------------------------------------------------------------------------

    internal static KeptMessage Of(int uid) => Book != null && Known.TryGetValue(uid, out string k) ? Book.Of(k) : null;
    // Does FM still have it? Null: not all of its list has been looked at
    internal static int? UidOf(string key) { foreach (var (uid, k) in Known) if (k == key && Rows_.ContainsKey(uid)) return uid; return Rows_.Count == 0 || Queue_.Count > 0 || _now != null ? null : 0; }
    internal static bool Away(int uid) => Of(uid) is { Mine: true };
    internal static void Archive(string key, string pic, float wide) { Add(Book.Archive(key, pic, wide)); _give = true; }
    internal static void Back(string key) { Add(Book.Back(key)); _give = true; }
    internal static void Delete(string key)
    {
        if (Book.Of(key) is not { } m) return; string pic = m.Pic != "" ? PicOf(m.Pic) : null; Add(Book.Delete(key)); _give = true;
        if (pic != null) Task.Run(() => { try { File.Delete(pic); } catch { } });
    }
    private static void Add(string line) { Left.Add((_file, line)); Version++; Write(); }

    // The message as FM has it now, read whole once more: before it is archived
    private static Row _one; private static ClubAsk _oneAsk; private static Action<KeptMessage> _oneDone; private static float _oneAt;
    internal static void Read(TypedValue item, int uid, Action<KeptMessage> done)
    {
        _oneAsk?.End(); _one = new Row { V = item, Uid = uid }; _oneDone = done; _oneAt = Time.realtimeSinceStartup; _oneAsk = new ClubAsk(Part) { Stays = true, At = Place() }; Short(_oneAsk, _one); Long(_oneAsk, _one);
    }
    private static void One(float now)
    {
        if (_one == null) return; _oneAsk.Pump(Idle.ForPage(4)); if (!_oneAsk.AllIn && now - _oneAt < 1.5f) return;
        var r = _one; var done = _oneDone; _oneAsk.End(); _oneAsk = null; _one = null; _oneDone = null; KeptMessage m = null;
        if (Book != null && r.Raw != null && r.Title != "") { m = Made(r); if (Known.TryGetValue(r.Uid, out string k) && Book.Of(k) != null) m.Key = k; else if (Book.Of(m.Key) == null && Book.Twin(m, Known.Values) is { } twin) m.Key = twin.Key; if (m.Body == "" && Book.Of(m.Key) is { } was) m.Body = was.Body; Add(Book.Keep(m)); Known[r.Uid] = m.Key; m = Book.Of(m.Key); }
        done(m);
    }

    // ---- each beat ----------------------------------------------------------------------------------------------------------------------------------------------------

    internal static void NewSave()
    {
        Drop(); _oneAsk?.End(); _oneAsk = null; _one = null; _oneDone = null; _gen++; Rows_.Clear(); Known.Clear(); Queue_.Clear(); Lists.Clear(); _places.Clear(); All = false; Book = null; _reading = null; _career = _looked = _file = ""; _due = true; _told = false; _new = 0; _ms = 0; Version++;
    }
    internal static void Came() { _due = true; _listAt = Math.Max(_listAt, Time.realtimeSinceStartup + 0.5f); }      // more are unread than before (Mail), or Messages opens
    // Continue is pressed: nothing of ours is open as FM begins
    internal static void DayGoes() { Drop(); _due = true; }
    private static void Drop() { _list?.End(); _list = null; _a?.End(); _a = null; if (_now != null) { foreach (var r in _now) Again(r, false); _now = null; } }
    private static int _silent; private static bool _answers;
    private static void Again(Row r, bool tried) { if (tried && ++r.Tries >= Tries) { if (_silent++ < 3) Note("FM doesn't say what one of its messages is called or from which day it is: left out"); return; } r.Day = -1; r.Raw = null; r.Title = r.Body = r.From = r.FromRaw = r.Time = ""; r.Tags = new(); r.Full = false; Queue_.Add(r); }

    internal static void Tick(float now)
    {
        Written();
        if (League.BeforeCareer || MatchMode.Live || SaveLoad.Loading) return;
        try { if (_give) Give(); if (_places.Count > 0) Places(); if (On) { One(now); Step(now); } } catch (Exception e) { Fault("reading", e); Drop(); }
    }

    private static void Step(float now)
    {
        if (_reading != null) { if (_reading.IsCompleted) Found(); return; }
        if (MarkPages.Career == "") return;
        // the career is known in steps (its day first, then the manager's first club): the file is looked for again where that says more
        if (MarkPages.Career != _career)
        {
            bool first = _career == ""; _career = MarkPages.Career; if (!first && Book != null && CareerName.Same(Book.Career, _career)) return;
            Drop(); Book = null; Known.Clear(); string folder = Folder, career = _career; _reading = Task.Run(() => Files(folder, career)); return;
        }
        if (ContinueCard.Pressed) { DayGoes(); return; }
        if (ProcTime.Up || Calm.Card) { Drop(); return; }
        if (Book == null) return;
        string look = DayWatch.Date ?? ""; if (look != _looked) { _looked = look; _due = true; }
        if (_list == null && _now == null && Queue_.Count == 0 && !_due) return;
        if (!ClubOurs.Who(now) || ClubOurs.Human == null) return;
        bool page = ArchivePage.Up; long until = Idle.ForPage(2); if (!page && (!Calm.MayRead(Part) || !Idle.Take(now, out until))) { _from += Beat.Delta; _againAt += Beat.Delta; return; }
        long t = Stopwatch.GetTimestamp();
        if (_list != null)
        {
            _list.Pump(until); if (!_list.AllIn && now - _againAt < AskBy) return; if (!_list.AllIn && !_mute) { _mute = true; Note("FM gives no list of messages by itself: they are taken from its own list as it is filled"); } _list.End(); _list = null;
        }
        else if (_now != null) { _a.Pump(until); if (_a.AllIn || now - _from > AskBy) Next(now); }
        else if (Queue_.Count > 0) { _now = Queue_.Take(Batch).ToList(); Queue_.RemoveRange(0, _now.Count); _a = new ClubAsk(Part) { Stays = true, At = Place() }; _full = false; _from = now; foreach (var r in _now) Short(_a, r); _a.Pump(until); }
        else if (_due && now >= _listAt)
        {
            _due = false; _listAt = now + 2f; _againAt = now; int gen = _gen; _list = new ClubAsk(Part) { Stays = true, At = Place() };
            _list.Ask(ClubOurs.Human, Path_, v => { if (gen == _gen && Fm.AsList(v) is { } l) { if (!_answers) { _answers = true; Note($"FM answers with {Fm.N(l)} messages by itself"); } Take(l, true); } });
        }
        _ms = Math.Max(_ms, (Stopwatch.GetTimestamp() - t) * 1000.0 / Stopwatch.Frequency);
    }
    // stringtype: what FM's search in the inbox looks for, which its list asks by; nothing typed
    private static ClubAsk.Place Place() => ClubAsk.PlaceOf(ClubOurs.Club, ClubOurs.Team, null, null, null, ("stringtype", TypedValue.Create("")));

    // ---- what FM has ----------------------------------------------------------------------------------------------------------------------------------------------------

    internal static int Uid(Il2CppSystem.Object o) { try { return MessageRule.Number(Called(o)); } catch { return 0; } }
    private static string Called(Il2CppSystem.Object o) => (o?.TryCast<InteropReference>() ?? o?.TryCast<TypedValue>()?.Get()?.TryCast<InteropReference>())?.GetPersistentIdentity();
    // What FM's first one is, its numbers left out
    internal static string Form(Il2CppSystem.Object o)
    {
        try { var v = o?.TryCast<TypedValue>()?.Get() ?? o; return (v?.GetIl2CppType()?.Name ?? "nothing") + " " + string.Join(",", (Called(o) ?? "").Split(',').Select(p => p.IndexOf(':') is > 0 and var at ? $"{p[..at]}:{p.Length - at - 1} digits" : p)); } catch (Exception e) { return Hover.FirstLine(e.Message); }
    }

    private static void Take(Il2CppSystem.Collections.IList l, bool whole)
    {
        int n = Math.Min(Fm.N(l), 1000), fresh = 0, none = 0; if (whole && n == 0) return; if (whole) Rows_.Clear();
        for (int i = 0; i < n; i++)
        {
            var o = l[i]; int uid = Uid(o); if (uid == 0) { none++; continue; } if (Rows_.ContainsKey(uid)) continue;
            if (Fm.AsTyped(o) is not { } v) continue; Rows_[uid] = v; if (Known.ContainsKey(uid) || Queue_.Exists(r => r.Uid == uid) || _now?.Exists(r => r.Uid == uid) == true) continue;
            Queue_.Add(new Row { V = v, Uid = uid }); fresh++;
        }
        Version++; if (!_told && n > 0) { _told = true; Note($"{(whole ? "FM says there are" : "FM's list is given")} {n} messages{(none > 0 ? $", {none} without a number" : "")}, {Rows_.Count} different; {fresh} to be looked at; the first is {Form(l[0])}"); }
    }

    private static void Short(ClubAsk a, Row r)
    {
        a.Ask(r.V, "NewsTitleString", v => { r.Raw = v.AsString() ?? ""; r.Title = MessageRule.Plain(r.Raw).Replace("\n", " ").Trim(); });
        a.Ask(r.V, "Date", v => { string s = v.AsString() ?? ""; var (y, m, d) = TransferPlan.DateOf(s); if (y == 0) { (y, m, d) = TransferPlan.DateOf(ClubAsk.Str(v)); if (y == 0 && _dumb++ < 3) Note($"a day that can't be read: '{new string(s.Take(40).Select(c => char.IsDigit(c) ? '9' : char.IsLetter(c) ? 'a' : c < ' ' ? '_' : c).ToArray())}'"); } r.Day = y * 10000 + m * 100 + d; });
    }
    private static void Long(ClubAsk a, Row r)
    {
        r.Full = true; a.Text(r.V, "NewsItemTimeSent", s => r.Time = s); a.Ask(r.V, "NewsBodyString", v => r.Body = v.AsString() ?? "");
        a.Ask(r.V, "NewsPersonSender.Name", v => { r.FromRaw = v.AsString() ?? ""; r.From = ClubRead.Said(Fm.Text(r.FromRaw)); });
        a.Ask(r.V, "TagsList", v => { var l = Fm.AsList(v); for (int i = 0, n = Math.Min(Fm.N(l), 8); i < n; i++) if (Fm.AsTyped(l[i]) is { } t && Fm.Num(t) is >= 0 and < 200 and var x) r.Tags.Add((int)x); }, false);
    }
    private static KeptMessage Made(Row r) { int day = Math.Max(0, r.Day); return new KeptMessage { Key = MessageRule.Key(r.Uid, day, r.Title), Uid = r.Uid, Day = day, Time = r.Time, From = r.From, FromRaw = r.FromRaw, Title = r.Title, Body = r.Body, Tags = r.Tags }; }

    private static void Next(float now)
    {
        if (!_full)
        {
            // the title and the day are in: those the book has are done, the others are read whole
            _full = true; _from = now; var more = new List<Row>(); _a.End(); _a = new ClubAsk(Part) { Stays = true, At = Place() };
            foreach (var r in _now)
            {
                if (r.Raw == null || r.Title == "" || r.Day < 0) { Again(r, true); continue; }
                r.Key = MessageRule.Key(r.Uid, r.Day, r.Title); if (Book.Of(r.Key) is { } have && have.Body != "" || Book.Gone(r.Key)) { Know(r); continue; }
                more.Add(r); Long(_a, r);
            }
            _now = more; if (_now.Count > 0) return;
        }
        else foreach (var r in _now) { if (r.Body == "" && r.Tries + 1 < Tries) { Again(r, true); continue; } if (Book.Of(r.Key) == null && Book.Twin(Made(r), Known.Values) is { } twin) { r.Key = twin.Key; _twins++; Know(r); continue; } if (Book.Of(r.Key) is not { } old || old.Body != r.Body) { Left.Add((_file, Book.Keep(Made(r)))); _new++; } Know(r); }
        _a.End(); _a = null; _now = null; Write();
        if (Queue_.Count == 0 && _list == null) { Note($"{_new} new of {Rows_.Count} in the inbox{(_twins > 0 ? $", {_twins} known under another number" : "")}; {Book.Count} kept, {Book.Mine} archived by hand; longest step {_ms:0.0} ms"); _new = _twins = 0; _ms = 0; }
    }
    private static void Know(Row r) { Known[r.Uid] = r.Key; Version++; if (Book.Of(r.Key) is { Mine: true }) _give = true; }

    // ---- the files ----------------------------------------------------------------------------------------------------------------------------------------------------------

    private static (MessageBook, string, bool, string) Files(string folder, string career)
    {
        var at = Stopwatch.StartNew(); var all = new List<(string File, string Career)>();
        if (Directory.Exists(folder)) foreach (string f in Directory.GetFiles(folder, "*.txt")) try { using var r = new StreamReader(f, Encoding.UTF8); if (MessageBook.CareerOf(r.ReadLine()) is { } c) all.Add((f, c)); } catch { }
        if (MessageRule.Whose(all, career) is not { } mine)
        {
            string own = Path.Combine(folder, MessageRule.FileOf(career) + ".txt"); for (int i = 2; File.Exists(own); i++) own = Path.Combine(folder, $"{MessageRule.FileOf(career)}-{i}.txt");
            return (MessageBook.Read(new[] { MessageBook.Begin(career) }), own, false, "nothing kept of this career yet");
        }
        string text; using (var s = new FileStream(mine, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)) using (var r = new StreamReader(s, Encoding.UTF8)) text = r.ReadToEnd();
        var b = MessageBook.Read(text.Split('\n')); return (b, mine, !text.EndsWith('\n'), $"{b.Count} messages kept, {b.Mine} archived by hand{(b.Odd > 0 ? $", {b.Odd} lines could not be read" : "")}; {text.Length / 1024} KB in {at.ElapsedMilliseconds} ms");
    }
    private static void Found()
    {
        var r = _reading; _reading = null; if (r.IsFaulted) { Out.Line($"{Part}: the messages kept could not be read, nothing is added to them: {Hover.FirstLine(r.Exception?.InnerException?.Message)}"); _faults = 4; return; }
        // lines of this career may still be on their way from before it was loaded again: read once more then
        if (_write != null || Left.Count > 0) { string folder = Folder, career = _career; _reading = Task.Run(async () => { await Task.Delay(300); return Files(folder, career); }); return; }
        (Book, _file, _cut, string said) = r.Result; Note(said); Queue_.Clear(); foreach (var (uid, v) in Rows_) Queue_.Add(new Row { V = v, Uid = uid }); Version++; _due = true;
    }

    private static void Write()
    {
        if (_write != null || Left.Count == 0) return; var l = _writing = new(Left); Left.Clear(); string career = Book?.Career ?? _career; bool cut = _cut; _cut = false;
        _write = Task.Run(() =>
        {
            Directory.CreateDirectory(Folder);
            foreach (var g in l.GroupBy(x => x.File))
            {
                var s = new StringBuilder(); if (!File.Exists(g.Key)) s.Append(MessageBook.Begin(career)).Append('\n'); else if (cut) s.Append('\n'); foreach (var x in g) s.Append(x.Line).Append('\n');
                var b = new UTF8Encoding(false).GetBytes(s.ToString()); using var f = new FileStream(g.Key, FileMode.Append, FileAccess.Write, FileShare.Read); f.Write(b, 0, b.Length); f.Flush(true);
            }
        });
    }
    private static void Written()
    {
        if (_write is not { IsCompleted: true } w) { if (_write == null && Left.Count > 0 && _failed < 5) Write(); return; }
        _write = null; if (!w.IsFaulted) { _failed = 0; _writing = null; return; }
        // what was written of it is written again: the book takes a line that comes twice as one
        Left.InsertRange(0, _writing); _writing = null; _cut = true; if (++_failed is 1 or 5) Note($"could not be written{(_failed == 5 ? ", kept until FM closes" : "")}: {Hover.FirstLine(w.Exception?.InnerException?.Message)}");
    }

    // ---- FM's own list ----------------------------------------------------------------------------------------------------------------------------------------------------

    private sealed class Given { public MessagesStreamedObjectList Of; public Il2CppSystem.Collections.IList Full; public List<int> Left; }
    private static readonly Dictionary<IntPtr, Given> Lists = new(); private static bool _give, _ours; private static int _hid = -1;
    internal static bool All { get; private set; }      // those archived by hand stand in FM's list too: while one of them was opened from the archive, whose page lies over the list
    internal static void Whole(bool all) { if (All != all) { All = all; _give = true; } }
    internal static void Anew() => _give = true;
    internal static bool Settled => !_give;

    public static void Install(Harmony h) => h.Patch(AccessTools.Method(typeof(MessagesStreamedObjectList), nameof(MessagesStreamedObjectList.SetList)), prefix: new HarmonyMethod(typeof(MessageKeep), nameof(Sent)));

    // FM gives its list the messages
    private static void Sent(MessagesStreamedObjectList __instance, ref Il2CppSystem.Collections.IList __0)
    {
        if (_ours) return;
        try
        {
            if (!On || __0 == null) { Lists.Remove(__instance.Pointer); return; }
            if (!Lists.TryGetValue(__instance.Pointer, out var g)) { if (Lists.Count > 8) Clear(); g = Lists[__instance.Pointer] = new Given { Of = __instance }; }
            g.Full = __0; Take(__0, false); g.Left = Rest(__0); if (g.Left != null) __0 = EditSearchOwn.Of(__0, g.Left);
        }
        catch (Exception e) { Fault("FM's list", e); }
    }
    private static List<int> Rest(Il2CppSystem.Collections.IList l)
    {
        if (!On || Book is not { Mine: > 0 }) return null; int n = Fm.N(l); var uids = new int[n]; for (int i = 0; i < n; i++) uids[i] = Uid(l[i]); var left = All ? null : InboxRule.Left(uids, Away);
        int hid = left == null ? 0 : n - left.Count; if (hid != _hid) { _hid = hid; Note($"FM's list shows {n - hid} of {n}: {hid} are in the archive"); } return left;
    }
    private static void Clear() { foreach (var k in Lists.Where(x => { try { return x.Value.Of.panel == null; } catch { return true; } }).Select(x => x.Key).ToList()) Lists.Remove(k); }

    // Something was archived or put back: the lists that are up are given what they had from FM once more, with FM's places in it put right
    private static void Give()
    {
        _give = false; Clear();
        foreach (var g in Lists.Values.ToList())
        {
            var was = g.Left; g.Left = Rest(g.Full); if (was == null && g.Left == null || was != null && g.Left != null && was.SequenceEqual(g.Left)) continue;
            int At(int i) => i < 0 ? i : InboxRule.Place(g.Left, was == null ? i : i < was.Count ? was[i] : i); var l = g.Of;
            l.m_latestReadIndex = At(l.m_latestReadIndex); l.m_currentSelected = At(l.m_currentSelected); l.m_lastIndexSelected = At(l.m_lastIndexSelected); l.m_unreadIndexToAnchor = At(l.m_unreadIndexToAnchor);
            int top = TopOf(l);
            // FM keeps how high each row is by its place in the list, and a list with other rows keeps them: the rows below the one that went stood where the old ones had been (0.60.2: an empty piece at the top).
            // Its own mark for "make them anew" (DirtyFlags.Rebuild, StreamedListView.StateChanged) has them measured again; FM's list does it once, as it takes the new rows
            _ours = true; l.BeginStateChange(StreamedListView.DirtyFlags.Rebuild); try { l.SetList(g.Left == null ? g.Full : EditSearchOwn.Of(g.Full, g.Left)); } finally { _ours = false; l.EndStateChange(); }
            if (!_places.Exists(x => x.Of.Pointer == l.Pointer && x.Home)) _places.Add((l, top, 3, false));
        }
    }

    // FM's number of the message that stands uppermost in its list; 0: none, or not to be told
    internal static int TopOf(MessagesStreamedObjectList l)
    {
        try { return l?.ListElement is { } rows && rows.VisibleView is var v && v.End > v.Start && l.SourceData is { } d && v.Start >= 0 && v.Start < Fm.N(d) ? Uid(d[v.Start]) : 0; } catch { return 0; }
    }
    // FM's list is to stand as it did before the archive went through it
    internal static void Home(MessagesStreamedObjectList l, int top) { if (l == null || top == 0) return; _places.RemoveAll(x => x.Of.Pointer == l.Pointer); _places.Add((l, top, 4, true)); }

    // A few beats after the list was made anew: the message that stood uppermost does so again. Where it is the one that went, FM has kept the place by itself
    private static readonly List<(MessagesStreamedObjectList Of, int Top, int Wait, bool Home)> _places = new(); private static int _put;
    private static void Places()
    {
        for (int i = _places.Count - 1; i >= 0; i--)
        {
            var (l, top, wait, home) = _places[i]; if (wait > 0 || _give) { _places[i] = (l, top, wait - 1, home); continue; } _places.RemoveAt(i);
            try
            {
                if (l.panel == null || l.ListElement is not { } rows || l.SourceData is not { } d) continue; int n = Fm.N(d), to = -1, now = rows.VisibleView.Start; for (int k = 0; k < n && to < 0; k++) if (Uid(d[k]) == top) to = k; if (home && to < 0 && n > 0) to = 0;
                bool put = to >= 0 && to != now && (home || !All); if (put) rows.ScrollTo(to); if (_put++ < 12) Note($"FM's list has {n} rows, number {now + 1} stands uppermost{(put ? $": put back to {to + 1}" : "")}");
            }
            catch (Exception e) { Note("the place in FM's list: " + Hover.FirstLine(e.Message)); }
        }
    }
}
