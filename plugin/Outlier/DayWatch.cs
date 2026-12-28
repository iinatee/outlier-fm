using System;
using System.Collections.Generic;
using SI.Bindable;

namespace Outlier;

// The game's date, listened to outside of a match, and asked for afresh every few seconds and as FM's Continue card goes (DateRule says what follows)
internal static class DayWatch
{
    private const float Every = 5f;
    private static readonly DateRule Rule = new();
    private static readonly List<(Bindings.Key, Bindings.ValueChangedCallback)> Handles = new();
    private static ClubAsk.Place _place;
    private static float _next;
    private static int _gen, _notes, _faults;
    private static bool _card;

    internal static void NewSave() { _gen++; Fm.Release(Handles); _place = null; Rule.Forget(); _next = 0f; }
    internal static void Went() => Rule.Went(UnityEngine.Time.realtimeSinceStartup);

    // Was this read on another date than the one the game stands on now?
    internal static bool Old(string read, float now) => Rule.Old(read, now, ProcTime.Up);
    internal static string Date => Rule.Date;

    internal static void Tick(float now)
    {
        if (_faults > 2 || League.BeforeCareer || MatchMode.Live || SaveLoad.Loading) return;
        try
        {
            bool card = ProcTime.Up;
            if (card) Rule.Card(now); else if (_card) { Rule.Card(now); _next = 0f; }
            _card = card;
            if (now >= _next) { _next = now + Every; Ask(); }
            if (!Rule.Behind(now, card)) return;
            if (_notes++ < 12) Out.Line("daywatch: days went by without FM's Continue card: everything is read again");
            ProcTime.DayWent();
        }
        catch (Exception e) { if (_faults++ < 3) Out.Line("daywatch: " + Hover.FirstLine(e.Message)); }
    }

    private static void Ask()
    {
        int gen = _gen;
        Fm.Release(Handles);
        _place ??= ClubAsk.PlaceOf(null, null, null);
        Handles.Add(Fm.Within(_place.Key, "game.CurrentGameDate", v =>
        {
            if (gen != _gen) return;
            string s = v?.AsString() ?? ""; var d = ContractPlan.GameDate(s);
            if (d.Year > 0) Rule.Heard(UnityEngine.Time.realtimeSinceStartup, s, $"{d.Year}-{d.Month}-{d.Day}", ProcTime.Up);
        }));
    }
}
