using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace WindowsPtt.UI;

/// <summary>What MurmurKey is doing right now; drives the tray badge and dashboard status band.</summary>
public enum AppActivity
{
    Ready,
    Preparing,
    Listening,
    Transcribing,
    Attention
}

/// <summary>Shared palette for activity states so the tray badge and dashboard agree.</summary>
internal static class ActivityPalette
{
    public static Color Badge(AppActivity activity) => activity switch
    {
        AppActivity.Listening => Color.FromArgb(214, 54, 54),
        AppActivity.Transcribing => Color.FromArgb(38, 120, 196),
        AppActivity.Preparing => Color.FromArgb(38, 120, 196),
        AppActivity.Attention => Color.FromArgb(222, 128, 22),
        _ => Color.FromArgb(46, 140, 92)
    };

    public static (Color Back, Color Fore) Band(AppActivity activity) => activity switch
    {
        AppActivity.Listening => (Color.FromArgb(252, 230, 228), Color.FromArgb(140, 30, 30)),
        AppActivity.Transcribing or AppActivity.Preparing => (Color.FromArgb(225, 236, 248), Color.FromArgb(24, 70, 120)),
        AppActivity.Attention => (Color.FromArgb(255, 238, 216), Color.FromArgb(117, 63, 23)),
        _ => (Color.FromArgb(229, 239, 231), Color.FromArgb(34, 82, 62))
    };
}

/// <summary>
/// Tray icons with a small status badge in the corner, built once from the app icon.
/// The idle (Ready) state uses the plain icon so the tray stays quiet when nothing is happening.
/// </summary>
public sealed class TrayStatusIcons : IDisposable
{
    private readonly Dictionary<AppActivity, Icon> _icons = new();
    private readonly List<nint> _ownedHandles = new();

    public TrayStatusIcons()
    {
        var size = SystemInformation.SmallIconSize;
        using var source = AppIconLoader.LoadTrayIcon();
        using var sized = new Icon(source, size);
        _icons[AppActivity.Ready] = (Icon)sized.Clone();
        foreach (var activity in new[] { AppActivity.Preparing, AppActivity.Listening, AppActivity.Transcribing, AppActivity.Attention })
        {
            _icons[activity] = CreateBadged(sized, size, ActivityPalette.Badge(activity));
        }
    }

    public Icon this[AppActivity activity] => _icons[activity];

    private Icon CreateBadged(Icon baseIcon, Size size, Color badge)
    {
        using var bitmap = new Bitmap(size.Width, size.Height);
        using (var graphics = Graphics.FromImage(bitmap))
        {
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
            // Icon.ToBitmap returns the frame Windows chose, which may be larger than the tray size.
            using var baseImage = baseIcon.ToBitmap();
            using var scaled = new Bitmap(baseImage, size);
            graphics.DrawImageUnscaled(scaled, Point.Empty);
            var diameter = Math.Max(6, (int)Math.Round(size.Width * 0.45));
            var badgeBounds = new Rectangle(size.Width - diameter, size.Height - diameter, diameter - 1, diameter - 1);
            using var ring = new Pen(Color.White, Math.Max(1f, size.Width / 16f));
            using var fill = new SolidBrush(badge);
            graphics.FillEllipse(fill, badgeBounds);
            graphics.DrawEllipse(ring, badgeBounds);
        }

        // Icon.FromHandle does not own the HICON, so it is destroyed in Dispose.
        var handle = bitmap.GetHicon();
        _ownedHandles.Add(handle);
        return Icon.FromHandle(handle);
    }

    public void Dispose()
    {
        foreach (var icon in _icons.Values)
        {
            icon.Dispose();
        }

        _icons.Clear();
        foreach (var handle in _ownedHandles)
        {
            DestroyIcon(handle);
        }

        _ownedHandles.Clear();
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyIcon(nint hIcon);
}
