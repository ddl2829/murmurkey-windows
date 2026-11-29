namespace WindowsPtt.Services;

public sealed class AppLogger
{
    private readonly object _sync = new();

    public AppLogger()
        : this(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "MurmurKey",
            "Logs"))
    {
    }

    internal AppLogger(string directoryPath)
    {
        DirectoryPath = directoryPath;
        Directory.CreateDirectory(DirectoryPath);
    }

    public string DirectoryPath { get; }

    public string CurrentLogPath => Path.Combine(DirectoryPath, $"windows-ptt-{DateTime.Now:yyyyMMdd}.log");

    public void Info(string message)
    {
        Write("INFO", message);
    }

    public void Error(string message, Exception? exception = null)
    {
        var fullMessage = exception is null
            ? message
            : $"{message}{Environment.NewLine}{exception}";
        Write("ERROR", fullMessage);
    }

    private void Write(string level, string message)
    {
        var line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} [{level}] {message}{Environment.NewLine}";
        lock (_sync)
        {
            try
            {
                File.AppendAllText(CurrentLogPath, line);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Logging is best-effort; a locked or unwritable log must not crash the
                // keyboard hook or hide the error being reported.
            }
        }
    }
}
