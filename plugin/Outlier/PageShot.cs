using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// After 0.40 (Nathan 26 Dec 2026, on 0.40: "FM screens are all notably slower than outlier screens. They should all feel like outlier screens."): where the pictures of
// pages come from (PagePicture). In 0.40 there were none at all: "off: FM's screens are drawn into a picture already" stood in his log from the first page on.
//
// FM draws all its screens into one picture of its own (UIPostProcessing: every panel's targetTexture, sized to FM's own resolution) and puts that on the screen in one
// go, for its colour-blind modes. So the page needn't be drawn again, it only has to be copied out of there: what is in it in Update is the last frame, just as it was
// seen. The copy is made on the graphics card and stays there.
//  * FM's screens are drawn with the numbers a monitor expects (forceGammaRendering) into a picture that says nothing about that. The copy holds the same numbers, but
//    says what they are (sRGB): FM's screens turn every picture they show from light into such numbers, and then the same ones come out again. Hence CopyTexture, which
//    moves numbers, and not Blit, which works them out again.
//  * That is read in FM's and Unity's code, so it is checked in the game, once a session, on small squares spread over the page: the copy against FM's screen as it is
//    made, and FM's screen with the picture up against the screen it was made from. What doesn't agree is done the next way; after the last there are no pictures.
//  * FM's own picture is only ever read, and asked for again each time: FM makes another one when its resolution changes.
// Log: "pagepicture:".
internal static class PageShot
{
    private static bool _begun, _linear, _blit, _thin, _turned;
    private static int _empty;
    private static Material _ink;

    // Seen to be right in this session
    internal static bool Proven { get; private set; }
    // Why there can be none
    internal static string Off { get; private set; }

    // FM's picture of its screens, null: there is none now
    internal static RenderTexture Screen(VisualElement root)
    {
        var t = root?.panel?.TryCast<BaseRuntimePanel>()?.targetTexture;
        return t != null && t.IsCreated() && t.width > 320 && t.height > 200 ? t : null;
    }
    internal static float Dots(VisualElement root) { float k = root?.panel?.TryCast<BaseVisualElementPanel>()?.scaledPixelsPerPoint ?? 0f; return k > 0f ? k : 1f; }

    internal static RenderTexture Make(VisualElement root, RenderTexture screen, int w, int h)
    {
        if (!_begun)
        {
            _begun = true;
            bool seen = true; try { seen = root.panel?.TryCast<BaseRuntimePanel>()?.panelRenderer?.forceGammaRendering ?? true; } catch { }
            _linear = !seen; _blit = screen.format != RenderTextureFormat.ARGB32 || screen.antiAliasing > 1;
            PagePicture.Note($"FM draws its screens into a picture of {screen.width} x {screen.height}, {screen.graphicsFormat}{(seen ? "" : ", in other numbers than expected")}{(_blit ? ": drawn over, not copied" : "")}");
        }
        var of = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32, _linear ? RenderTextureReadWrite.Linear : RenderTextureReadWrite.sRGB)
        { name = "olr-page-picture", hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        of.Create();
        return of;
    }

    // The page's part of it as it is now. Until the pictures are proven: what FM had on the screen, for Shown; null: nothing to compare with
    internal static byte[] Take(RenderTexture screen, (int X, int Y, int W, int H) d, RenderTexture of)
    {
        Copy(screen, d, of);
        if (Proven) return null;
        var fm = Read(screen, d.X, screen.height - d.Y - d.H, d.W, d.H, true); var x = PagePictureRule.Compare(fm, Read(of, 0, 0, d.W, d.H, _linear));
        if (x.Light < 24) { if (++_empty == 6) Off = "nothing was found in FM's picture of its screens"; return null; }
        if (!PagePictureRule.Same(x) && !_blit)
        {
            PagePicture.Note($"the copy isn't what FM has ({Said(x)}): drawn over instead");
            _blit = true; Copy(screen, d, of); x = PagePictureRule.Compare(fm, Read(of, 0, 0, d.W, d.H, _linear));
        }
        if (!PagePictureRule.Same(x)) { Off = $"the copy isn't what FM has ({Said(x)})"; return null; }
        if (x.Thin < 250 && !_thin)
        {
            _thin = true; Copy(screen, d, of); var y = PagePictureRule.Compare(fm, Read(of, 0, 0, d.W, d.H, _linear));
            PagePicture.Note($"FM's picture lets through what is under it ({x.Thin} of 255): {(PagePictureRule.Same(y) && y.Thin >= 250 ? "filled" : $"it couldn't be filled ({Said(y)})")}");
            if (!PagePictureRule.Same(y) || y.Thin < x.Thin) { _thin = false; Copy(screen, d, of); }
        }
        PagePicture.Note($"the copy is what FM has: {Said(x)}");
        return fm;
    }

    // Another part of the screen, made as those are
    internal static void Also(RenderTexture screen, (int X, int Y, int W, int H) d, RenderTexture of) => Copy(screen, d, of);

    // With a picture up, whole and in front: does FM's screen look as it did? was: from Take. False: the pictures made so far are no good
    internal static bool Shown(RenderTexture screen, (int X, int Y, int W, int H) d, byte[] was)
    {
        var x = PagePictureRule.Compare(was, Read(screen, d.X, screen.height - d.Y - d.H, d.W, d.H, true));
        if (PagePictureRule.Same(x)) { Proven = true; PagePicture.Note($"on the screen it looks as the page did: {Said(x)}"); return true; }
        if (!_turned) { _turned = true; _linear = !_linear; PagePicture.Note($"on the screen it doesn't look as the page did ({Said(x)}): the pictures are made with the other kind of numbers from now on"); }
        else Off = $"on the screen it doesn't look as the page did ({Said(x)})";
        return false;
    }
    private static string Said((float Apart, float Off, int Light, int Thin) x) => $"{x.Apart:0.0} of 255 apart, {x.Off * 100:0} % of the dots clearly";

    private static void Copy(RenderTexture screen, (int X, int Y, int W, int H) d, RenderTexture of)
    {
        if (!_blit) Graphics.CopyTexture(screen, 0, 0, d.X, screen.height - d.Y - d.H, d.W, d.H, of, 0, 0, 0, 0);
        else
        {
            var before = RenderTexture.active; bool turns = GL.sRGBWrite;
            try { GL.sRGBWrite = false; var p = PagePictureRule.Part(d, screen.width, screen.height); Graphics.Blit(screen, of, new Vector2(p.ScaleX, p.ScaleY), new Vector2(p.X, p.Y)); }
            finally { GL.sRGBWrite = turns; RenderTexture.active = before; }
        }
        if (_thin) Fill(of);
    }

    // Where FM drew something half through onto nothing, it is what was seen all the same: nothing is added to the colours, and all of it covers what is under it
    private static void Fill(RenderTexture of)
    {
        if (_ink == null)
        {
            var s = Shader.Find("Hidden/Internal-Colored"); if (s == null) return;
            _ink = new Material(s) { hideFlags = HideFlags.HideAndDontSave };
            _ink.SetFloat("_SrcBlend", 1f); _ink.SetFloat("_DstBlend", 1f); _ink.SetFloat("_Cull", 0f); _ink.SetFloat("_ZWrite", 0f); _ink.SetFloat("_ZTest", 8f);
        }
        var before = RenderTexture.active;
        try
        {
            RenderTexture.active = of; GL.PushMatrix(); GL.LoadOrtho(); _ink.SetPass(0);
            GL.Begin(GL.QUADS); GL.Color(new Color(0f, 0f, 0f, 1f)); GL.Vertex3(0f, 0f, 0f); GL.Vertex3(0f, 1f, 0f); GL.Vertex3(1f, 1f, 0f); GL.Vertex3(1f, 0f, 0f); GL.End();
            GL.PopMatrix();
        }
        finally { RenderTexture.active = before; }
    }

    // The numbers of the small squares; y from the foot. It waits for the graphics card, so only until the pictures are proven
    private static byte[] Read(RenderTexture of, int x, int y, int w, int h, bool linear)
    {
        const int C = PagePictureRule.Cols, R = PagePictureRule.Rows, S = PagePictureRule.Side;
        var before = RenderTexture.active; Texture2D t = null;
        try
        {
            RenderTexture.active = of; t = new Texture2D(C * S, R * S, TextureFormat.RGBA32, false, linear) { hideFlags = HideFlags.HideAndDontSave };
            for (int c = 0; c < C; c++) for (int r = 0; r < R; r++) t.ReadPixels(new Rect(x + PagePictureRule.Spot(c, C, w), y + PagePictureRule.Spot(r, R, h), S, S), c * S, r * S, false);
            byte[] o = t.GetRawTextureData();
            return o;
        }
        finally { RenderTexture.active = before; if (t != null) UnityEngine.Object.Destroy(t); }
    }
}
