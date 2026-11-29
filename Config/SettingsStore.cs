using System.Text.Json;

namespace WindowsPtt.Config;

public sealed class SettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    public SettingsStore()
        : this(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MurmurKey"))
    {
    }

    internal SettingsStore(string directoryPath)
    {
        DirectoryPath = directoryPath;
        FilePath = Path.Combine(DirectoryPath, "settings.json");
    }

    public string DirectoryPath { get; }

    public string FilePath { get; }

    /// <summary>Set when the last <see cref="Load"/> found an unreadable file and fell back to defaults.</summary>
    public Exception? LoadError { get; private set; }

    /// <summary>Where the unreadable settings file was preserved, if <see cref="LoadError"/> is set.</summary>
    public string? PreservedCorruptFilePath { get; private set; }

    public AppSettings Load()
    {
        Directory.CreateDirectory(DirectoryPath);

        if (!File.Exists(FilePath))
        {
            var defaults = new AppSettings();
            Save(defaults);
            return defaults;
        }

        LoadError = null;
        PreservedCorruptFilePath = null;
        try
        {
            var json = File.ReadAllText(FilePath);
            return JsonSerializer.Deserialize<AppSettings>(json, JsonOptions)
                ?? throw new JsonException("Settings file is empty or null.");
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            LoadError = ex;
            PreservedCorruptFilePath = PreserveUnreadableFile();
            return new AppSettings();
        }
    }

    public void Save(AppSettings settings)
    {
        Directory.CreateDirectory(DirectoryPath);
        var json = JsonSerializer.Serialize(settings, JsonOptions);
        var tempPath = FilePath + ".tmp";
        File.WriteAllText(tempPath, json);
        File.Move(tempPath, FilePath, overwrite: true);
    }

    private string? PreserveUnreadableFile()
    {
        try
        {
            var backupPath = $"{FilePath}.corrupt-{DateTime.Now:yyyyMMdd-HHmmss}";
            File.Copy(FilePath, backupPath, overwrite: true);
            return backupPath;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
