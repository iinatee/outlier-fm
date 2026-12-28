using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// A player's hidden attributes (the owner 28 Dec 2026: "add an option to toggle between pros/cons and the player's hidden attributes. This
// shouldn't require use/ownership of the in game editor but should be listed with a disclaimer."): which there are, what is written
// and in which colour. Without the game; HiddenView.cs puts them on the page, PlayerMemory.cs reads them where FM gives no answer.
internal static class HiddenRule
{
    internal sealed record Item(string Name, string Ask, string Means, bool Low = false);

    // as FM's own editor has them: how the player is as a person, then how they are as a player. Low: a low number is the good one
    internal static readonly Item[] Items =
    {
        new("Adaptability", "AttributeAdaptability", "How well they settle in a new country."),
        new("Ambition", "AttributeAmbition", "How much they want to reach the top of the game."),
        new("Controversy", "AttributeControversy", "How likely they are to speak out and cause trouble in the media. Lower is better.", true),
        new("Loyalty", "AttributeLoyalty", "How strongly they hold to their club."),
        new("Pressure", "AttributePressure", "How well they cope with pressure."),
        new("Professionalism", "AttributeProfessionalism", "How seriously they take their work, training above all."),
        new("Sportsmanship", "AttributeSportsmanship", "How fairly they play."),
        new("Temperament", "AttributeTemperament", "How well they keep their temper."),
        new("Consistency", "Consistency", "How often they play as well as they can."),
        new("Dirtiness", "Dirtiness", "How readily they foul. Lower is better.", true),
        new("Important matches", "ImportantMatches", "How they do in the big matches."),
        new("Injury proneness", "InjuryProneness", "How easily they get injured. Lower is better.", true),
        new("Versatility", "Versatility", "How well they take to a position that isn't theirs."),
    };
    internal const int Person = 8;             // the first eight stand at the left
    internal const string Note = "FM normally keeps these hidden. Seeing them takes away some of the scouting.";
    internal const float RowH = 20f;

    internal static int Value(double? v) => v is >= 1 and <= 20 ? (int)Math.Round(v.Value) : 0;       // 0: none
    internal static int Shade(Item of, int v) => of.Low ? 21 - v : v;

    // FM's own answer wins; what it leaves out comes from what was read
    internal static int[] Both(int[] fm, int[] read) => fm.Select((v, i) => v > 0 ? v : read?[i] ?? 0).ToArray();
    internal static bool Whole(int[] v) => v != null && v.Length == Items.Length && v.All(x => x is >= 1 and <= 20);

    // ---- which part shows. Start: what the page has without a switch (the pros and cons, at 16:9 the profile chart)
    internal enum Part { Start, Pros, Hidden }
    internal static Part Read(string word) => word?.Trim().ToLowerInvariant() switch { "hidden" => Part.Hidden, "pros" => Part.Pros, _ => Part.Start };
    internal static string Word(Part p) => p switch { Part.Hidden => "hidden", Part.Pros => "pros", _ => "start" };
    internal static (string Name, Part Of)[] Parts(bool wide) => wide
        ? new[] { ("Pros and cons", Part.Start), ("Hidden attributes", Part.Hidden) }
        : new[] { ("Profile", Part.Start), ("Pros and cons", Part.Pros), ("Hidden", Part.Hidden) };
    internal static Part On(Part chosen, bool wide) => wide && chosen == Part.Pros ? Part.Start : chosen;

    // ---- is what was read the player on the page? Their attributes in sight, as FM says them and as read. FM gives a range for a
    // player who isn't known well: only an exact one proves anything. Five the same are no accident; that one or two of the nine differ
    // says nothing about the hidden ones (seen in 0.49.0: the thirteen all right, one of the nine not), and the record itself is checked before.
    internal enum Proof { None, Right, Wrong }
    internal static Proof Prove(IEnumerable<(int Least, int Most, int Read)> seen)
    {
        var exact = seen.Where(s => s.Least is >= 1 and <= 20 && s.Least == s.Most).ToList();
        int same = exact.Count(s => s.Read == s.Least);
        return exact.Count < 5 ? Proof.None : same >= 5 && same * 3 >= exact.Count * 2 ? Proof.Right : Proof.Wrong;
    }
}
