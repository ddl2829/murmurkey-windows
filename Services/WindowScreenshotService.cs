using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using WindowsPtt.Interop;

namespace WindowsPtt.Services;

/// <summary>Captures the window the user is working in to a PNG under MurmurKey's Screenshots folder.</summary>
public sealed class WindowScreenshotService
{
    public WindowScreenshotService(string directoryPath)
    {
        DirectoryPath = directoryPath;
    }

    public string DirectoryPath { get; }

    public string CreatePath()
    {
        Directory.CreateDirectory(DirectoryPath);
        return Path.Combine(DirectoryPath, $"screenshot-{DateTime.Now:yyyyMMdd-HHmmss-fff}.png");
    }

    /// <summary>
    /// Copies the foreground window's on-screen pixels. Call on the UI thread right after the key
    /// press; the returned bitmap can be encoded with <see cref="Save"/> on any thread.
    /// </summary>
    public static Bitmap CaptureForegroundWindow()
    {
        var window = NativeMethods.GetForegroundWindow();
        if (window == 0)
        {
            throw new InvalidOperationException("No window is focused.");
        }

        // Physical pixels on every monitor, whatever this process's own DPI awareness is.
        var previousContext = NativeMethods.SetThreadDpiAwarenessContext(NativeMethods.DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2);
        try
        {
            // Extended frame bounds exclude the invisible resize border that GetWindowRect includes.
            if (NativeMethods.DwmGetWindowAttribute(window, NativeMethods.DWMWA_EXTENDED_FRAME_BOUNDS, out var bounds, Marshal.SizeOf<NativeMethods.Rect>()) != 0
                && !NativeMethods.GetWindowRect(window, out bounds))
            {
                throw new InvalidOperationException("Could not read the focused window's position.");
            }

            var width = bounds.Right - bounds.Left;
            var height = bounds.Bottom - bounds.Top;
            if (width <= 0 || height <= 0)
            {
                throw new InvalidOperationException("The focused window has no visible area.");
            }

            var bitmap = new Bitmap(width, height, PixelFormat.Format32bppArgb);
            try
            {
                using var graphics = Graphics.FromImage(bitmap);
                graphics.CopyFromScreen(bounds.Left, bounds.Top, 0, 0, new Size(width, height), CopyPixelOperation.SourceCopy);
                return bitmap;
            }
            catch
            {
                bitmap.Dispose();
                throw;
            }
        }
        finally
        {
            if (previousContext != 0)
            {
                NativeMethods.SetThreadDpiAwarenessContext(previousContext);
            }
        }
    }

    public static void Save(Bitmap bitmap, string path)
    {
        var tempPath = path + ".tmp";
        bitmap.Save(tempPath, ImageFormat.Png);
        File.Move(tempPath, path, overwrite: true);
    }
}
