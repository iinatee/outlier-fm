using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx;

namespace Outlier;

// The player's choice of columns for Outlier's lists (ColumnBook), kept in BepInEx's config folder: outlier-columns.txt, a line a list. Read once, written after each change.
// Deleting the file, or a line of it, gives the list its own columns again. A file that can't be read or written costs nothing but the choice. Log: "columns:".
internal static class ColumnStore
{
    private static string FilePath => Path.Combine(Paths.ConfigPath, "outlier-columns.txt");
    // every list there is: a line of another stays in the file as it is
    private static readonly string[] Lists = new[] { TrainingPeople.OfIndividual.Id, TrainingPeople.OfDevelopment.Id, TrainingPeople.OfIntensity.Id, DataCols.OfData.Id, OwnCols.OfContracts.Id, OwnCols.OfWages.Id, OwnCols.DealsIn.Id, OwnCols.DealsSold.Id, OwnCols.DealsLoan.Id, CompTablePlan.OfTable.Id, PlannerPlan.OfPlan.Id, PlannerPlan.OfForm.Id }.Concat(CompStatsRule.AllLists.Concat(FindPlan.Lists).Select(l => l.Id)).ToArray();
    // In a file written since Individual Training comes with the OOP role in the place of Intensity (after 0.54.0): what it says of the two was chosen knowing that
    private const string Since = "# 2";
    private static ColumnBook _book; private static int _notes; private static void Note(string s) { if (_notes++ < 12) Out.Line("columns: " + s); }

    internal static ColumnBook Book
    {
        get
        {
            if (_book != null) return _book; string s = "";
            try { if (File.Exists(FilePath)) s = File.ReadAllText(FilePath); } catch (Exception e) { Note("the choice could not be read: " + Hover.FirstLine(e.Message)); }
            _book = ColumnBook.Read(s, Lists); if (s != "" && !s.Contains(Since)) _book.Swap(TrainingPeople.OfIndividual, "intensity", "oop"); if (s != "") Note("kept from before: " + string.Join("; ", _book.Write().Split('\n').Where(l => l != "").Select(l => l.Split('|') is var p ? $"{p[0]} {p[1].Split(',').Length} columns" : ""))); return _book;
        }
    }
    internal static void Save(ColList l)
    {
        try { File.WriteAllText(FilePath + ".new", Since + "\n" + Book.Write()); File.Move(FilePath + ".new", FilePath, true); Note($"{l.Id}: {string.Join(", ", Book.Shown(l).Select(c => c.Key))}{(Book.Alone(l) ? ", the panel put away" : "")}"); }
        catch (Exception e) { Note("the choice could not be kept: " + Hover.FirstLine(e.Message)); }
    }
}
