namespace WindowsPtt.Config;

public static class WhisperModelCatalog
{
    public const string DefaultModel = "small";

    private static readonly string[] ModelNames =
    [
        "tiny.en",
        "tiny",
        "base.en",
        "base",
        "small.en",
        "small",
        "medium.en",
        "medium",
        "large-v3",
        "large-v3-turbo"
    ];

    public static IReadOnlyList<string> All => ModelNames;

    public static bool IsSupported(string? modelName)
    {
        return !string.IsNullOrWhiteSpace(modelName)
            && ModelNames.Contains(modelName, StringComparer.OrdinalIgnoreCase);
    }

    public static string Normalize(string? modelName)
    {
        if (IsSupported(modelName))
        {
            return ModelNames.First(model => string.Equals(model, modelName, StringComparison.OrdinalIgnoreCase));
        }

        return DefaultModel;
    }

    public static string GetDefaultPath(string modelName)
    {
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var modelsDirectory = Path.Combine(appData, "WindowsPtt", "Models");
        return Path.Combine(modelsDirectory, $"ggml-{Normalize(modelName)}.bin");
    }

    public static string GetDownloadUrl(string modelName)
    {
        return $"https://huggingface.co/ggerganov/whisper.cpp/resolve/main/ggml-{Normalize(modelName)}.bin";
    }
}
