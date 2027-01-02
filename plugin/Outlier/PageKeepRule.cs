using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// After 0.51.0 (owner 29 Dec 2026: "Could the structure/skeleton of each skin be held whilst the data displayed is refreshed each time it's loaded?"): which of FM's pages stay standing once
// they are left, when such a page may be shown again, and when it has to go (PageKeep). Free of Unity and FM types, so Outlier.Tests checks it.
//
// A page that is shown again has to be right in every figure, so there are two safeguards that don't rest on each other. It stays bound: FM writes into it as it does into its main
// screens under other pages. And it goes, before the game hears of it, as soon as the game is told anything at all that isn't known to change nothing (Harmless, Nothings) or to be a page's own
// as it opens (Ear), and with every step of the game.
internal static class PageKeepRule
{
    // more, everywhere here: [Views] MorePagesKept is on. Off, everything is as it was in 0.53.0, whose run showed Squad and Tactics kept, and nothing old on them. On, with what came after that
    // run and has not been seen in FM: two more pages, fewer things that let one go, and another moment for taking it apart (MayGo).

    // The row of the list that opens it, FM's name for it, FM's number and the layer it stands in. New: only with more. Of all that is left those two took FM longest (50 to 103 ms in one frame).
    // Ahead: made ready beforehand, with [Views] PagesAhead (PageAheadRule)
    internal sealed record Page(string Row, string Name, uint Uid, string Layer, bool New = false, bool Ahead = false);
    internal static readonly Page[] Pages =
    {
        new("SquadButton", "TeamSquadReport", 1381513472, "ReportBody", Ahead: true),
        new("ClubTacticsButton", "TacticalPlannerTool", 195478016, "MenuBody", Ahead: true),
        new("OlrNewsButton", "NewsHomeSite", 3720559105, "ReportBody", true),
        new("OlrPlayersButton", "PlayerSearchReport", 3173313024, "ReportBody", true),
    };
    internal static IEnumerable<Page> Kept(bool more) => Pages.Where(p => more || !p.New);
    internal static Page Of(uint uid, bool more) { foreach (var p in Pages) if (p.Uid == uid) return more || !p.New ? p : null; return null; }

    internal const float Press = 1f;              // a page FM is asked for so soon after its row was pressed is that row's
    internal const float Opens = 6f;              // and it is there by then, or it is another one

    // ---- what it is about -----------------------------------------------------------------------------------------------------------------------

    // One thing FM was given with the page. What: a value in words that are the same for the same one (MarkPages.Said), "" for nothing, null: can't be told.
    // Other: only another name for something, and What is the way to it
    internal readonly record struct Given(string Name, bool Other, string What);

    // The same words for the same page. Null: it can't be told what it will show
    internal static string Asked(uint uid, IReadOnlyCollection<Given> given)
    {
        if (uid == 0 || given == null || given.Any(g => string.IsNullOrEmpty(g.Name) || g.What == null)) return null;
        return uid + string.Concat(given.Select(g => $" {g.Name.ToLowerInvariant()}{(g.Other ? "~" : "=")}{g.What}").OrderBy(s => s, StringComparer.Ordinal));
    }

    // Is it still about that club? The arrows beside a name put another one on the same page. now: what the page has under that name, "" where it has none, null: can't be told.
    // Only for what has a number in FM's database: other values change as a page is used
    internal static bool Still(IEnumerable<Given> given, Func<string, string> now)
    {
        foreach (var g in given) if (!g.Other && g.What.Contains(':') && now(g.Name) is not "" and var at && at != g.What) return false;
        return true;
    }

    // ---- what the game is told -----------------------------------------------------------------------------------------------------------------

    // FM's own numbers (InteropEventIDs) for what changes nothing a page could show: read in the code that sends them (27.2.1)
    private static readonly HashSet<uint> Harmless = new()
    {
        0x6B3E1644,   // SetUndoContext: which part of Tactics is open, sent as Tactics opens and closes
        0x62644C73,   // RequestPropertyUpdate: a question
        0x4A374579, 0x616D6F73,               // AuditHeartbeat, AuditActionsMenuObjectSelected: FM's own counting
        0x34374A68,   // StoreLastOpenedMessage
        0x34756B4E, 0x57515839, 0x73577849,   // SetRichPresence, SetRichPresenceVariable, ClearRichPresence: what friends see
        0x0000004B, 0x0000008A, 0x00000063, 0x34496134,               // a message, or all, marked as read or not
        0x00000019,   // ReadMediaNews: a story of News was opened. Nothing on News tells one that was read from one that wasn't
    };
    // Remove...ForcedScreen, one for each page FM wants seen once: it was. Sent by the page itself as it opens (on 0.53.0: the first visit to Premier League let Squad go)
    private static readonly HashSet<uint> HarmlessToo = new()
    {
        0x4D366264, 0x526D4157, 0x526D4348, 0x526D434F, 0x526D4448, 0x526D4D56, 0x526D4E46, 0x526D5448, 0x526D5472, 0x526D5953, 0x55634969,
    };
    internal static bool Changes(uint id, bool more) => !Harmless.Contains(id) && !(more && HarmlessToo.Contains(id));

    // The other way is writing to a value of one of the game's own things. After 0.52.0 (its first run: both pages were let go within a second, 29 times out of 30): once a second FM writes
    // how long nobody has touched the mouse or the keyboard, and how long until a game with others goes on without them (IdleTimeoutModule, a clock of FM's own that never stops). And some of it
    // is part of a question: FM lays what it asks about beside it, which actions there are for these "records", may this "action" be taken for them (the top bar's question about the club,
    // player or competition on show, its tabs', the right-click menus'). Read in the code that writes them (27.2.1). And, with more, which position of a player is looked at in the coach's
    // report, written as a player's page opens, and which position the Squad Planner looks at, written as that opens: none of the pages here shows either. path: FM's whole name for the value
    private static readonly HashSet<string> Nothings = new(StringComparer.OrdinalIgnoreCase) { "IdleTime", "IdleTimeCountdown", "records", "action" }, NothingsToo = new(StringComparer.OrdinalIgnoreCase) { "ReportSelectedPosition", "SelectedPositionMask" };
    internal static bool Nothing(string path, bool more)
    {
        if (string.IsNullOrEmpty(path)) return false;
        string end = path[(path.LastIndexOf('.') + 1)..]; return Nothings.Contains(end) || more && NothingsToo.Contains(end);
    }

    // The end of FM's name for a value: whose it is, and what
    internal static string Short(string path) { if (string.IsNullOrEmpty(path)) return ""; int at = path.LastIndexOf('.'); at = at > 0 ? path.LastIndexOf('.', at - 1) : -1; return path[(at + 1)..]; }

    // What isn't known by name: is it the page's own that is just being opened, or somebody's who has changed something? A page tells the game a few things by itself as it opens (what is picked on it
    // to begin with), in the frames after FM was asked for it. What somebody changes, the game hears after a press that led to no page. So it is a page's own if nothing has been pressed since FM was
    // asked, and no more than that one press before; what was heard so is known for the session. What is sent as a message (told) only on the way by the list or by Back: a button may send
    // one and open a page too.
    internal sealed class Ear
    {
        internal const float Settles = 3f;                        // by then a page has opened
        private readonly HashSet<string> _own = new(StringComparer.Ordinal);
        private int _before, _after, _beat = int.MinValue; private float _at = -100f; private bool _way;

        internal float Since(float now) => now - _at;
        internal void Press() => _after++;
        // FM is asked for a page. It may be asked again for the same one, and for one nobody pressed for: what was pressed before still counts then
        internal void Asked(int beat, float now, bool way) { if (_after > 0) { _before = _after; _after = 0; } _beat = beat; _at = now; _way = way; }
        // Does this one count?
        internal bool Counts(string what, bool told, int beat, float now)
        {
            if (beat <= _beat || now - _at > Settles || _after > 0) return true;
            if (string.IsNullOrEmpty(what)) return _before > 1 || told;          // without a name nothing is learnt from it
            if (_before > 1 || told && !_way) return !_own.Contains(what);
            _own.Add(what);
            return false;
        }
        // A page is made that nobody asked for (PageAhead), and nothing has been pressed for a while: what it says is its own, from this beat on
        internal void Alone(int beat, float now) { _before = _after = 0; _beat = beat - 1; _at = now; _way = true; }
        internal bool Pressed => _after > 0;
        internal string Said => $"{_before} pressed before the page, {_after} since";
    }

    // Something about the game or the screen that no page may be kept over. Null: none
    internal readonly record struct State(bool Quits, bool Match, bool Career, bool Goes, bool Loads, bool Room);
    internal static string Ends(in State s) => s.Quits ? "FM closes" : s.Match ? "a match" : !s.Career ? "no career is open" : s.Goes ? "the game goes on" : s.Loads ? "a save is loaded" : !s.Room ? "the screen has another size or look" : null;

    // Must what is on its way out go at once, all of it? What it is bound to may be about to go. Not for the room alone: a press conference takes the list on the left off the screen, and on 0.54.0
    // three pages went in one frame of 73 ms for that, just as it opened. And not for a Continue: what they are bound to stays. Without more: as in 0.53.0
    internal static bool Hurries(bool more, in State s) => Ends(more ? s with { Room = true, Goes = false } : s) != null;
    // The game goes on: Outlier's panel is up and FM at work, so they go at once, but a step a frame
    internal static bool Steps(bool more, in State s) => more && s.Goes;
    // But not in the frame in which FM had the press, nor in the ones it still works in. On 0.58.2 to 0.59.1 the first of them always went in that very frame, and made it longer by 26 to 56 ms,
    // once by 112. The second came a few frames later and was none the worse for it, whichever page it was. beats: since FM had the press. last: how long the last frame was, in seconds.
    // Where no frame is that short (30 a second) they go after Patience beats
    internal const int Settled = 3, Patience = 30;
    internal const float Brief = 0.025f;
    internal static bool Eases(int beats, float last) => beats >= Settled && last <= Brief || beats >= Patience;

    // ---- may it stay as it is left ---------------------------------------------------------------------------------------------------------------

    // Whole: nothing of it was still to come. Same: about what it was opened for. Another: a page is open that takes its place. Twice: FM has made the same page anew.
    // Seen: it was on the screen, not hidden by FM. Layer: nothing goes with it as it closes, and what holds it lets the mouse through to what is under it
    internal readonly record struct Left(bool Whole, bool Same, bool Another, bool Twice, bool Seen, bool Layer);
    internal static string Not(in Left l) => !l.Another ? "nothing is open after it" : l.Twice ? "FM has made it anew" : !l.Whole ? "it wasn't whole" : !l.Same ? "it shows something else by now" : !l.Seen ? "FM has hidden it"
        : !l.Layer ? "its layer isn't as expected" : null;

    // ---- may it be shown again -------------------------------------------------------------------------------------------------------------------

    // Straight: by its own row, or by Back to this very visit. Plain: FM asks for nothing special with it. Same: for the same. Open: FM's history says it is what is open.
    // Over: something lies over all pages. Holds: a page of its layer that FM would hide and not close
    internal readonly record struct Asks(bool Straight, bool Plain, bool Same, bool Open, bool Over, bool Holds);
    internal static string Not(in Asks a) => !a.Straight ? "it is opened by something else, or was only just left" : !a.Plain ? "it is to show something of its own" : !a.Same ? "it is asked for with something else" : a.Open ? "FM's history has it open"
        : a.Over ? "a page lies over all of them" : a.Holds ? "the page before it stays open" : null;

    // ---- when it is taken apart ----------------------------------------------------------------------------------------------------------------

    // One frame of 30 to 50 ms, FM's own work, and nearly all of it in one call. Whoever moves the mouse sees that, whoever reads doesn't: so it waits for a moment in which nothing on the
    // screen moves (calm) and neither the mouse nor a key has been touched (still, in seconds). It stands beside the screen and costs nothing there. since: when it was to go
    // Without more as in 0.53.0: as soon as nothing moves, 4 s at most
    internal const float Rests = 0.35f, Lingers = 20f, Waits = 4f;
    internal static bool MayGo(bool more, bool calm, float still, float since) => more ? calm && still >= Rests || since >= Lingers : calm || since > Waits;

    // ---- is it there after all -------------------------------------------------------------------------------------------------------------------

    // A page shown again is looked at until everything about it is right. It is for one second and a half; then it is taken back, and opened FM's way
    internal const float Sure = 0.3f, Longest = 1.5f;
    internal enum Is { Waits, Right, Wrong }
    internal static Is Look(float since, bool there) => there && since >= Sure ? Is.Right : since >= Longest ? Is.Wrong : Is.Waits;
}
