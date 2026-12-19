using System.Runtime.InteropServices;
using Photino.NET;

namespace SilkyShaders.App;

internal static class LinuxDesktopIntegration
{
    private const int GdkColorspaceRgb = 0;
    private const int GdkInterpBilinear = 2;

    [DllImport("libglib-2.0.so.0", CharSet = CharSet.Ansi)]
    private static extern void g_set_prgname(string prgname);

    [DllImport("libgobject-2.0.so.0")]
    private static extern void g_object_unref(nint obj);

    [DllImport("libgdk_pixbuf-2.0.so.0", CharSet = CharSet.Ansi)]
    private static extern nint gdk_pixbuf_new_from_file(string filename, out nint error);

    [DllImport("libgdk_pixbuf-2.0.so.0")]
    private static extern int gdk_pixbuf_get_width(nint pixbuf);

    [DllImport("libgdk_pixbuf-2.0.so.0")]
    private static extern int gdk_pixbuf_get_height(nint pixbuf);

    [DllImport("libgdk_pixbuf-2.0.so.0")]
    private static extern int gdk_pixbuf_get_rowstride(nint pixbuf);

    [DllImport("libgdk_pixbuf-2.0.so.0")]
    private static extern int gdk_pixbuf_get_n_channels(nint pixbuf);

    [DllImport("libgdk_pixbuf-2.0.so.0")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool gdk_pixbuf_get_has_alpha(nint pixbuf);

    [DllImport("libgdk_pixbuf-2.0.so.0")]
    private static extern nint gdk_pixbuf_get_pixels(nint pixbuf);

    [DllImport("libgdk_pixbuf-2.0.so.0")]
    private static extern nint gdk_pixbuf_new_subpixbuf(nint srcPixbuf, int srcX, int srcY, int width, int height);

    [DllImport("libgdk_pixbuf-2.0.so.0")]
    private static extern nint gdk_pixbuf_new(int colorspace, [MarshalAs(UnmanagedType.Bool)] bool hasAlpha, int bitsPerSample, int width, int height);

    [DllImport("libgdk_pixbuf-2.0.so.0")]
    private static extern void gdk_pixbuf_fill(nint pixbuf, uint pixel);

    [DllImport("libgdk_pixbuf-2.0.so.0")]
    private static extern nint gdk_pixbuf_scale_simple(nint src, int destWidth, int destHeight, int interpType);

    [DllImport("libgdk_pixbuf-2.0.so.0")]
    private static extern void gdk_pixbuf_composite(
        nint src, nint dest, int destX, int destY, int destWidth, int destHeight,
        double offsetX, double offsetY, double scaleX, double scaleY, int interpType, int overallAlpha);

    [DllImport("libgdk_pixbuf-2.0.so.0", CharSet = CharSet.Ansi)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool gdk_pixbuf_save(nint pixbuf, string filename, string type, out nint error, nint firstPropertyName);

    public static void InitProgramIdentity()
    {
        if (!OperatingSystem.IsLinux()) return;
        try { g_set_prgname("SilkyShaders"); }
        catch (Exception ex) { Console.Error.WriteLine($"[icon] g_set_prgname failed: {ex.Message}"); }
    }

    public static void ConfigureWindowIcon(PhotinoWindow window)
    {
        // The app icon is SilkyShaders.png. ribbon.png is the brand ribbon used
        // in the header CSS ({{BOWTIE_IMAGE}}), not the taskbar icon, so it is
        // deliberately not a fallback here: a wrong-but-present icon in the
        // taskbar is worse than an honest warning + no _NET_WM_ICON.
        string rawIconPath = Path.Combine(AppContext.BaseDirectory, "SilkyShaders.png");
        if (!File.Exists(rawIconPath))
        {
            Console.Error.WriteLine($"[icon] no app icon found in {AppContext.BaseDirectory} (expected SilkyShaders.png); taskbar icon will be unset.");
            return;
        }

        // The window/taskbar icon uses the true-aspect payload (e.g. 512x170 for a
        // 3:1 ribbon): the compositor letterboxes a non-square _NET_WM_ICON into its
        // 1:1 slot, so the ribbon fills the slot's width with no square padding baked
        // into the file. Fall back to the square-padded icon if generation fails.
        string activeIconPath = OperatingSystem.IsLinux()
            ? (EnsureAspectIcon(rawIconPath, 512)
               ?? EnsureSquarePaddedIcon(rawIconPath, 512)
               ?? rawIconPath)
            : rawIconPath;

        Console.Error.WriteLine($"[icon] source={rawIconPath} -> active={activeIconPath} ({new FileInfo(activeIconPath).Length} bytes)");
        window.SetIconFile(activeIconPath);
        window.RegisterWindowCreatedHandler((_, _) =>
        {
            try { window.SetIconFile(activeIconPath); }
            catch (Exception ex) { Console.Error.WriteLine($"[icon] WindowCreated SetIconFile failed: {ex.Message}"); }
        });

        if (OperatingSystem.IsLinux()) EnsureDesktopEntry(activeIconPath);
    }

    private static bool HasVisiblePixels(nint pixbuf, int w, int h, double minVisibleFraction)
    {
        try
        {
            if (!gdk_pixbuf_get_has_alpha(pixbuf) || gdk_pixbuf_get_n_channels(pixbuf) != 4) return true;
            int rs = gdk_pixbuf_get_rowstride(pixbuf);
            nint px = gdk_pixbuf_get_pixels(pixbuf);
            byte[] row = new byte[w * 4];
            long visible = 0, total = 0;
            for (int y = 0; y != h; y++)
            {
                Marshal.Copy(px + (y * rs), row, 0, row.Length);
                for (int x = 0; x != w; x++)
                {
                    total++;
                    if (row[(x * 4) + 3] > 32) visible++;
                }
            }
            return total > 0 && (double)visible / total >= minVisibleFraction;
        }
        catch { return true; }
    }

    private static nint TrimTransparentBorders(nint srcPixbuf)
    {
        int w = gdk_pixbuf_get_width(srcPixbuf);
        int h = gdk_pixbuf_get_height(srcPixbuf);
        int channels = gdk_pixbuf_get_n_channels(srcPixbuf);
        bool hasAlpha = gdk_pixbuf_get_has_alpha(srcPixbuf);
        int rowstride = gdk_pixbuf_get_rowstride(srcPixbuf);
        nint pixels = gdk_pixbuf_get_pixels(srcPixbuf);

        if (!hasAlpha || channels != 4 || pixels == 0) return 0;

        int minX = w, minY = h, maxX = -1, maxY = -1;
        byte[] row = new byte[w * 4];
        for (int y = 0; y != h; y++)
        {
            Marshal.Copy(pixels + (y * rowstride), row, 0, row.Length);
            for (int x = 0; x != w; x++)
            {
                if (row[(x * 4) + 3] > 32)
                {
                    if (x < minX) minX = x;
                    if (x > maxX) maxX = x;
                    if (y < minY) minY = y;
                    if (y > maxY) maxY = y;
                }
            }
        }

        if (maxX < minX || maxY < minY) return 0;
        int tw = (maxX - minX) + 1, th = (maxY - minY) + 1;
        if (tw < 8 || th < 8) return 0;  // degenerate visible area; treat as blank
        return gdk_pixbuf_new_subpixbuf(srcPixbuf, minX, minY, tw, th);
    }

    // Generates a non-square icon sized to the trimmed art's aspect ratio at a
    // fixed width. The _NET_WM_ICON payload keeps the true shape (e.g. 512x341
    // for a 3:2 source); the compositor letterboxes it into a 1:1 slot with
    // transparent top/bottom bands. This is the only configuration that keeps
    // the GPU wider-than-tall AND fills the slot's full width. A 1:1 canvas
    // either crops the 3:2 art (square-looking) or letterboxes it inside the
    // image (smaller than full-bleed); a non-square payload avoids both.
    private static string? EnsureAspectIcon(string sourcePngPath, int targetWidth)
    {
        nint srcPixbuf = 0, trimmedPixbuf = 0, canvasPixbuf = 0, scaledPixbuf = 0;
        try
        {
            string cacheDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".cache", "silkyshaders");
            Directory.CreateDirectory(cacheDir);
            string cachedPngPath = Path.Combine(cacheDir, $"SilkyShaders-{targetWidth}w-v8.png");

            if (File.Exists(cachedPngPath) && File.GetLastWriteTimeUtc(cachedPngPath) >= File.GetLastWriteTimeUtc(sourcePngPath))
                return cachedPngPath;

            srcPixbuf = gdk_pixbuf_new_from_file(sourcePngPath, out _);
            if (srcPixbuf == 0) return null;

            trimmedPixbuf = TrimTransparentBorders(srcPixbuf);
            if (trimmedPixbuf != 0
                && gdk_pixbuf_get_width(trimmedPixbuf) == gdk_pixbuf_get_width(srcPixbuf)
                && gdk_pixbuf_get_height(trimmedPixbuf) == gdk_pixbuf_get_height(srcPixbuf))
            {
                g_object_unref(trimmedPixbuf);
                trimmedPixbuf = 0;
            }
            nint activePixbuf = trimmedPixbuf != 0 ? trimmedPixbuf : srcPixbuf;

            int srcW = gdk_pixbuf_get_width(activePixbuf);
            int srcH = gdk_pixbuf_get_height(activePixbuf);
            if (!(srcW > 0 && srcH > 0)) return null;

            int targetHeight = Math.Max(1, (int)Math.Round((double)targetWidth * srcH / srcW));

            scaledPixbuf = gdk_pixbuf_scale_simple(activePixbuf, targetWidth, targetHeight, GdkInterpBilinear);
            if (scaledPixbuf == 0) return null;

            canvasPixbuf = gdk_pixbuf_new(GdkColorspaceRgb, true, 8, targetWidth, targetHeight);
            if (canvasPixbuf == 0) return null;
            gdk_pixbuf_fill(canvasPixbuf, 0x00000000u);
            gdk_pixbuf_composite(scaledPixbuf, canvasPixbuf, 0, 0, targetWidth, targetHeight,
                                 0.0, 0.0, 1.0, 1.0, GdkInterpBilinear, 255);

            if (!HasVisiblePixels(canvasPixbuf, targetWidth, targetHeight, minVisibleFraction: 0.01))
            {
                Console.Error.WriteLine("[icon] aspect canvas is blank; skipping save.");
                return null;
            }

            return gdk_pixbuf_save(canvasPixbuf, cachedPngPath, "png", out _, 0) ? cachedPngPath : null;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[icon] Aspect icon generation failed: {ex.Message}");
            return null;
        }
        finally
        {
            if (canvasPixbuf != 0) g_object_unref(canvasPixbuf);
            if (scaledPixbuf != 0) g_object_unref(scaledPixbuf);
            if (trimmedPixbuf != 0) g_object_unref(trimmedPixbuf);
            if (srcPixbuf != 0) g_object_unref(srcPixbuf);
        }
    }

    private static string? EnsureSquarePaddedIcon(string sourcePngPath, int targetSize)
    {
        nint srcPixbuf = 0, trimmedPixbuf = 0, canvasPixbuf = 0, scaledPixbuf = 0;
        try
        {
            string cacheDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".cache", "silkyshaders");
            Directory.CreateDirectory(cacheDir);
            string cachedPngPath = Path.Combine(cacheDir, $"SilkyShaders-{targetSize}-v14.png");
            if (File.Exists(cachedPngPath) && File.GetLastWriteTimeUtc(cachedPngPath) >= File.GetLastWriteTimeUtc(sourcePngPath))
                return cachedPngPath;

            srcPixbuf = gdk_pixbuf_new_from_file(sourcePngPath, out _);
            if (srcPixbuf == 0) return null;

            // Use the original image without trimming.
            // Preserve every pixel, including the complete ribbon and soft alpha edges.
            nint activePixbuf = srcPixbuf;

            int srcW = gdk_pixbuf_get_width(activePixbuf);
            int srcH = gdk_pixbuf_get_height(activePixbuf);
            if (!(srcW > 0 && srcH > 0)) return null;

            // Fit-inside: preserve the complete artwork and its original aspect ratio.
            // The longer dimension fills the available space; the shorter dimension
            // is centred on the transparent square canvas without cropping.
            const double iconMarginFraction = 0.10;
            int usableSize = Math.Max(1, (int)Math.Round(targetSize * (1.0 - 2.0 * iconMarginFraction)));
            double scale = Math.Min((double)usableSize / srcW, (double)usableSize / srcH);
            int scaledW = Math.Max(1, (int)Math.Round(srcW * scale));
            int scaledH = Math.Max(1, (int)Math.Round(srcH * scale));
            int offsetX = (targetSize - scaledW) / 2;
            int offsetY = (targetSize - scaledH) / 2;

            canvasPixbuf = gdk_pixbuf_new(GdkColorspaceRgb, true, 8, targetSize, targetSize);
            if (canvasPixbuf == 0) return null;

            gdk_pixbuf_fill(canvasPixbuf, 0x00000000u);

            // Scale the artwork to scaledW x scaledH with gdk_pixbuf_scale_simple,
            // then blit it 1:1 onto the canvas at the centered offset. The previous
            // approach passed scale/offset args to gdk_pixbuf_composite, where a
            // mismatch between dest_w/h and src_w*scale produced a blank canvas.
            // scale_simple has no such parameter coupling.
            scaledPixbuf = gdk_pixbuf_scale_simple(activePixbuf, scaledW, scaledH, GdkInterpBilinear);
            if (scaledPixbuf == 0) return null;

            // Blit the complete scaled artwork into the centre of the transparent
            // canvas. Fit-inside guarantees non-negative offsets and no cropping.
            gdk_pixbuf_composite(scaledPixbuf, canvasPixbuf, offsetX, offsetY, scaledW, scaledH,
                                 0.0, 0.0, 1.0, 1.0, GdkInterpBilinear, 255);

            // Validate before saving: a fully-transparent or near-blank canvas
            // means the source or the trim is wrong, not the fit rule. Refuse
            // to write a blank icon; ConfigureWindowIcon will fall back to the
            // raw source and EnsureDesktopEntry will refuse to install it.
            if (!HasVisiblePixels(canvasPixbuf, targetSize, targetSize, minVisibleFraction: 0.01))
            {
                Console.Error.WriteLine("[icon] generated canvas is blank (<1% visible pixels); source icon may be fully transparent or the trim collapsed. Skipping save.");
                return null;
            }

            return gdk_pixbuf_save(canvasPixbuf, cachedPngPath, "png", out _, 0) ? cachedPngPath : null;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[icon] Square-padded icon generation failed: {ex.Message}");
            return null;
        }
        finally
        {
            if (scaledPixbuf != 0) g_object_unref(scaledPixbuf);
            if (canvasPixbuf != 0) g_object_unref(canvasPixbuf);
            if (trimmedPixbuf != 0) g_object_unref(trimmedPixbuf);
            if (srcPixbuf != 0) g_object_unref(srcPixbuf);
        }
    }

    private static void EnsureDesktopEntry(string squareIconPath)
    {
        try
        {
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string hicolorIconDir = Path.Combine(home, ".local", "share", "icons", "hicolor", "512x512", "apps");
            string appsDir = Path.Combine(home, ".local", "share", "applications");
            Directory.CreateDirectory(hicolorIconDir);
            Directory.CreateDirectory(appsDir);

            File.Copy(squareIconPath, Path.Combine(hicolorIconDir, "SilkyShaders.png"), overwrite: true);

            string? processPath = Environment.ProcessPath;
            string execLine = !string.IsNullOrWhiteSpace(processPath) &&
                              !Path.GetFileName(processPath).Equals("dotnet", StringComparison.OrdinalIgnoreCase)
                ? $"\"{processPath}\""
                : $"dotnet \"{Path.Combine(AppContext.BaseDirectory, "SilkyShaders.App.dll")}\"";

            string desktopFile = Path.Combine(appsDir, "SilkyShaders.desktop");
            string content = $"[Desktop Entry]\nType=Application\nName=SilkyShaders\nComment=Shader stutter killer for Linux\nExec={execLine}\nIcon=SilkyShaders\nTerminal=false\nCategories=Game;Utility;\nStartupWMClass=SilkyShaders\n";
            if (!File.Exists(desktopFile) || File.ReadAllText(desktopFile) != content)
                File.WriteAllText(desktopFile, content);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[icon] Desktop entry registration failed: {ex.Message}");
        }
    }
}
