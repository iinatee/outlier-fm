using System;
using System.Linq;

namespace Outlier;

// A player's hidden attributes as FM 27.2.1 keeps them in memory, for those without the in-game editor: FM answers with nothing then.
// Only looked at, never written, and neither the editor nor FM's check on it is touched. Worked out from FM's own file.
//
// The places hold for one build of FM alone (Settings.KnownFm). Every step is checked before the next: the list must be FM's list of
// people and the record one of its players, each known by the address at its head, which moves with every build. Anything else: none.
// HiddenView compares the attributes in sight with FM's own answers as well, before a number is shown.
// Without the game: Look is handed in (the tests have a memory of their own).
internal sealed class PlayerMemory
{
    internal delegate bool Look(long at, byte[] into);          // false: nothing can be read there

    // from the start of game_plugin.dll
    internal const long People = 0x58D9630, Playing = 0x58D9CD8, PeopleIs = 0x4E44118;
    internal const long PlayerIs = 0x4EE6638, PartsAre = 0x4EE661C, RecordIs = 0x4EE6B68, PersonIs = 0x4EE6B18;
    // in a player's record, from its start
    internal const int Record = 0x288, PersonAt = 0x2B0, Marks = 0x150, Hundred = 0x278, Self = 0x2F8, Size = 0x300;

    // where each of HiddenRule.Items is: the first eight from Self, the rest among the attributes
    internal static readonly int[] Selves = { 0, 1, 7, 2, 3, 4, 5, 6 }, Others = { 0x3B, 0x38, 0x3E, 0x3F, 0x40 };
    // attributes in sight, to compare with FM's own answers: for whoever doesn't have the editor they are the only proof. All but the last two are proven
    // by Rice's numbers in the run of 28 Dec 2026 (log and editor); the first list here had one right of nine, and only FM's answers for the hidden ones,
    // which it gives with the editor, kept the switch there
    internal static readonly (string Ask, int At)[] InSight =
    {
        ("AttributeHeading", 0x12), ("AttributeMovement", 0x15), ("AttributePassing", 0x16), ("AttributePenaltyTaking", 0x17), ("AttributeCorners", 0x2A),
        ("AttributeTeamwork", 0x2B), ("AttributeWorkRate", 0x2C), ("AttributeTechnique", 0x26), ("AttributePace", 0x35),
    };

    internal int[] Hidden, Seen;       // as Items and as InSight

    internal static PlayerMemory Of(Look look, long module, int index, out string why)
    {
        why = null;
        bool At(long at, int n, out byte[] b) { b = new byte[n]; return at > 0xFFFF && look(at, b); }
        long To(long at) => At(at, 8, out var b) ? BitConverter.ToInt64(b, 0) : 0;
        if (module == 0) { why = "FM's file isn't loaded"; return null; }
        if (index < 0) { why = "no person"; return null; }
        long people = To(module + People);
        if (people == 0 || To(people) != module + PeopleIs) { why = "the list of people isn't where it was"; return null; }
        if (!At(module + Playing, 1, out var playing)) { why = "no game"; return null; }
        long list = playing[0] != 0 ? To(people + 0x80) : people + 0x60, from = To(list), to = To(list + 8);
        if (from == 0 || index >= (to - from) / 8) { why = "not in the list of people"; return null; }
        long record = To(from + index * 8L);
        if (record == 0 || !At(record - Record, Size, out var p)) { why = "no record"; return null; }
        long Head(int at) => BitConverter.ToInt64(p, at) - module;
        if (Head(0) != PlayerIs || Head(8) != PartsAre || Head(Record) != RecordIs || Head(PersonAt) != PersonIs) { why = "not a player's record"; return null; }
        bool hundred = (p[Hundred] & 0x80) != 0;
        int Mark(int i) => hundred ? Of20((sbyte)p[Marks + i]) : p[Marks + i];
        var o = new PlayerMemory { Hidden = Selves.Select(i => (int)p[Self + i]).Concat(Others.Select(Mark)).ToArray(), Seen = InSight.Select(s => Mark(s.At)).ToArray() };
        if (HiddenRule.Whole(o.Hidden) && o.Seen.All(v => v is >= 1 and <= 20)) return o;
        why = "numbers that aren't attributes"; return null;
    }

    // attributes kept from 1 to 100, as FM rounds them
    internal static int Of20(int v) => Math.Clamp((v * 0x6667 + 0xCCCE) >> 17, 1, 20);
}
