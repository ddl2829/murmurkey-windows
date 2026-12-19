using System.Text.Json;
using System.Text.RegularExpressions;

namespace WindowsPtt.Services;

public sealed record DictationResult(DateTimeOffset CreatedAt, string Text, double ElapsedSeconds, bool Pasted)
{
    public int Words => Regex.Matches(Text, @"\S+").Count;

    /// <summary>Typing speed the time-saved estimate compares dictation against.</summary>
    public const double TypingWordsPerMinute = 80;

    public double SavedSeconds => Math.Max(0, Words * 60d / TypingWordsPerMinute - ElapsedSeconds);
}

public sealed class DictationHistory
{
    private readonly string _path;
    private readonly List<DictationResult> _items;
    public Exception? LoadError { get; private set; }
    public IReadOnlyList<DictationResult> Items => _items.AsReadOnly();

    public DictationHistory(string path)
    {
        _path = path;
        try
        {
            _items = File.Exists(path)
                ? JsonSerializer.Deserialize<List<DictationResult>>(File.ReadAllText(path)) ?? []
                : [];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            LoadError = ex;
            _items = [];
        }
    }

    public void Add(DictationResult result) => Save(_items.Prepend(result).Take(500).ToList());
    public void Clear() => Save([], replaceUnreadableHistory: true);

    private void Save(List<DictationResult> items, bool replaceUnreadableHistory = false)
    {
        if (LoadError is not null && !replaceUnreadableHistory)
            throw new IOException("History could not be loaded. The original file is preserved; repair it or clear history to start again.", LoadError);
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        var temporary = _path + ".tmp";
        File.WriteAllText(temporary, JsonSerializer.Serialize(items));
        File.Move(temporary, _path, overwrite: true);
        LoadError = null;
        _items.Clear();
        _items.AddRange(items);
    }
}
