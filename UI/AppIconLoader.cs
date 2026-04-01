using System.Drawing;
using System.Reflection;

namespace WindowsPtt.UI;

internal static class AppIconLoader
{
    private const string ResourceName = "MurmurKey.Assets.tray-icon.ico";

    public static Icon LoadTrayIcon()
    {
        var assembly = Assembly.GetExecutingAssembly();
        using var stream = assembly.GetManifestResourceStream(ResourceName);
        if (stream is null)
        {
            return SystemIcons.Information;
        }

        return new Icon(stream);
    }
}
