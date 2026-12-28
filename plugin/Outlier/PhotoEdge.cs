using System;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;

namespace Outlier;

// The owner 24 Dec 22:31, on 0.25.0: "Can you fix the line above real player portraits."
//
// The line was the photo's own last row of dots, where the neck is cut off, showing faintly along its top. A picture FM reads
// from a file (LocalTextureResourceProvider.Provide: a player's photo from a graphics folder) is left as Unity makes it, going
// on from the other side at its edges, so when it is drawn smaller its first row is mixed with its last. The photos in FM's own
// bundles, and the faces FM draws for made-up players, are set to stop at their edges, and have no line.
//
// The setting is given as the picture is read: before any screen has it, and before FM or Outlier (Faces) makes a smaller copy.
internal static class PhotoEdge
{
    private const string FromFile = "Local Asset Texture";   // FM's name for every picture it reads from a file, given before the reading
    private static int _set, _errors;

    public static void Install(Harmony h)
    {
        h.Patch(AccessTools.Method(typeof(ImageConversion), nameof(ImageConversion.LoadImage), new[] { typeof(Texture2D), typeof(Il2CppStructArray<byte>) }),
            postfix: new HarmonyMethod(typeof(PhotoEdge), nameof(LoadPostfix)));
    }

    private static void LoadPostfix(Texture2D __0)
    {
        try
        {
            if (_errors > 5 || __0 == null || __0.name != FromFile) return;
            __0.wrapMode = TextureWrapMode.Clamp;
            if (_set++ == 0) Out.Line($"photoedge: pictures read from files stop at their edges (the first: {__0.width}x{__0.height})");
        }
        catch (Exception e) { if (_errors++ == 0) Out.Line("photoedge: " + Settings.FirstLine(e.Message)); }
    }
}
