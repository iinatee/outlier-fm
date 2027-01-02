using System;
using SI.Bindable;
using SI.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Outlier;

// 0.19.1: the unread messages beside Messages in the page list (owner 23 Dec 22:34, on 0.19: "Message notifications need to appear/disappear
// instantly."). His session's log: FM answered within a few ms of being asked, but not once in 17 minutes did it send a figure anew by itself
// while the ask stayed open, and it was only asked again with another page or once the Continue card had gone (Menus.cs).
//  * So this one figure is asked for by itself, again and again: 20 times a second for a second and a half after a press, a key, another page and
//    the end of a Continue, 10 times with the messages open, twice otherwise, once a second while the Continue card is up, never in a match
//    (MenuFacts.MailPace). It is one ask with one callback (Fm.Repeated), and written in the frame it is answered.
//  * Where a page of FM's own has it open too (the messages, Home), FM gives what that page has, and keeps both up to date by itself: then
//    it comes without being asked for, and the log says so.
//  * Nobody else in Outlier asks for it: FM works a figure out anew only once every ask for it has been let go.
// Read only. Log: "mail:".
internal static class Mail
{
    private const uint Messages = 3199626752;            // PortalMessagesTool
    private const string Path = "NumberUnreadMessages";  // of you, with your team beside it: FM's own Messages tile asks the same
    private const float Patience = 2f;                   // an ask FM is still at is left alone for as long
    private const int Unsaid = 4;                        // so many in a row without an answer: the figure goes

    private static readonly MenuFacts.MailPace Pace = new();
    private static Fm.Repeated _ask;
    private static ClubAsk.Place _from;                  // held for as long as the ask made from it
    private static bool _open, _turned, _card, _waiting, _off;
    private static int _letAt = -1, _unsaid, _asks, _faults, _notes, _changes;
    private static float _askedAt, _stirredAt = -1f;
    private static string _stirred = "";

    private static void Note(string s) { if (_notes++ < 24) Out.Line("mail: " + s); }

    internal static void NewSave() { Let(); _turned = _open = _card = false; }
    internal static void Turned() => _turned = true;     // another page begins

    internal static void Tick(float now)
    {
        if (_off) return;
        try { Step(now); }
        catch (Exception e)
        {
            Note($"{e.GetType().Name}: {Settings.FirstLine(e.Message)}");
            if (++_faults < 3) return;
            _off = true;
            Out.Line("mail: the unread messages are no longer counted in this session");
            try { Let(); if (Menus.Ours is { } c) c.Unread = -1; Rail.Mailed(); } catch { }
        }
    }

    private static void Step(float now)
    {
        if (League.BeforeCareer || MatchMode.Live) { if (_ask?.Open == true || _letAt >= 0) Let(); return; }
        bool card = ProcTime.Up;
        if (_card && !card) Stir(now, "the Continue card went");
        _card = card;
        if (_turned) { _turned = false; _open = Rail.OpenPage() == Messages; Stir(now, "another page"); }
        if (Pressed()) Stir(now, "a press");
        var club = Menus.Ours; var (you, at) = Menus.Asker;
        if (club == null || you == null || at == null) return;
        if (_letAt >= 0) { if (Beat.Count > _letAt) { _letAt = -1; Ask(you, at, now); } return; }
        if (_waiting && now - _askedAt < Patience || !Pace.Due(now, _open, card)) return;
        if (_unsaid >= Unsaid && club.Unread >= 0) { club.Unread = -1; Rail.Mailed(); Note("FM no longer says how many are unread"); }
        if (_ask?.Open == true) { _ask.Let(); _letAt = Beat.Count; } else Ask(you, at, now);
    }

    private static void Ask(TypedValue you, ClubAsk.Place at, float now)
    {
        _ask ??= new Fm.Repeated(Said);
        _from = at; _waiting = true; _unsaid++; _asks++; _askedAt = now;
        Pace.Asked(now);
        _ask.Ask(you, Path, at.Key);
    }

    private static void Let() { _ask?.Let(); _from = null; _letAt = -1; _waiting = false; _unsaid = 0; }

    private static void Said(TypedValue v)
    {
        if (v == null || Fm.Num(v) is not { } n || n is not (>= 0 and < 10000)) return;
        bool self = !_waiting;
        _waiting = false; _unsaid = 0;
        if (Menus.Ours is not { } c || c.Unread == (int)n) return;
        int was = c.Unread; c.Unread = (int)n;
        Rail.Mailed(); RailRead.Mailed(); ContinueCard.Mailed(); if (was >= 0 && c.Unread > was) { HomeMail.Came(); MessageKeep.Came(); }
        float now = Time.realtimeSinceStartup;
        if (_changes++ < 16) Note($"{(was < 0 ? "not known" : was)} -> {c.Unread} unread, {(self ? "sent by FM itself" : $"{(now - _askedAt) * 1000:0} ms after it was asked for")}{(_stirredAt < 0f ? "" : $", {(now - _stirredAt) * 1000:0} ms after {_stirred}")}{(_card ? ", the Continue card up" : "")}{(_open ? ", the messages open" : "")}; {_asks} asks so far");
    }

    private static void Stir(float now, string why) { Pace.Stir(now); _stirredAt = now; _stirred = why; }

    private static bool Pressed() =>
        Mouse.current is { } m && (m.leftButton.isPressed || m.rightButton.isPressed) || Keyboard.current?.anyKey.isPressed == true || Gamepad.current is { } g && (g.buttonSouth.isPressed || g.buttonNorth.isPressed);
}
