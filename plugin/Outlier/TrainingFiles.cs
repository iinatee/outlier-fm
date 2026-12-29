using System;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace Outlier;

// The folder downloaded training schedules go in (.fmf, straight in it): Documents\Sports Interactive\Football Manager 27\schedules, as every guide for FM26 and FM27 has it. Nothing
// makes it before a schedule is exported from FM, and without it FM's list of files is empty. The files are only counted here, for the line in the week's menu: FM reads them
internal static class TrainingFiles
{
    private static string Folder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Sports Interactive", "Football Manager 27", "schedules");

    // -1: can't be said
    internal static int Count() { try { return Count(Folder); } catch { return -1; } }
    internal static int Count(string folder) => Directory.Exists(folder) ? Directory.EnumerateFiles(folder, "*.fmf").Count() : 0;

    // Opened for the files to be put in, and made if it isn't there. Documents without FM's own folder in it are somebody else's: nothing is made in them
    internal static string Open()
    {
        string at = Folder; if (!Directory.Exists(Path.GetDirectoryName(at))) return "FM's folder in Documents wasn't found"; bool made = !Directory.Exists(at); Directory.CreateDirectory(at);
        Process.Start(new ProcessStartInfo { FileName = at, UseShellExecute = true })?.Dispose(); return "the schedules folder " + (made ? "made and opened" : "opened");
    }
}
