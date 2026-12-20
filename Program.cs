using WindowsPtt.UI;

namespace WindowsPtt;

internal static class Program
{
    // Windows Forms needs a single-threaded apartment for the clipboard and file dialogs.
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.Run(new TrayAppContext());
    }
}
