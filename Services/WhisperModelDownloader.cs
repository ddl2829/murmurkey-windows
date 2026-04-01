using System.Net.Http;
using WindowsPtt.Config;

namespace WindowsPtt.Services;

public sealed class WhisperModelDownloader
{
    private static readonly HttpClient HttpClient = new();
    private readonly AppLogger _logger;

    public WhisperModelDownloader(AppLogger logger)
    {
        _logger = logger;
    }

    public async Task<ModelAvailabilityResult> EnsureModelExistsAsync(AppSettings settings, CancellationToken cancellationToken)
    {
        var selectedModel = WhisperModelCatalog.Normalize(settings.SelectedModel);
        var modelPath = string.IsNullOrWhiteSpace(settings.WhisperModelPath)
            ? WhisperModelCatalog.GetDefaultPath(selectedModel)
            : settings.WhisperModelPath;

        settings.SelectedModel = selectedModel;
        settings.WhisperModelPath = modelPath;

        if (File.Exists(modelPath))
        {
            _logger.Info($"Model already present at '{modelPath}'.");
            return new ModelAvailabilityResult(selectedModel, modelPath, Downloaded: false);
        }

        if (!settings.AutoDownloadModel)
        {
            throw new FileNotFoundException("Whisper model was not found and auto-download is disabled.", modelPath);
        }

        Directory.CreateDirectory(Path.GetDirectoryName(modelPath)!);
        var tempPath = modelPath + ".download";
        var url = WhisperModelCatalog.GetDownloadUrl(selectedModel);
        _logger.Info($"Downloading Whisper model '{selectedModel}' from '{url}' to '{modelPath}'.");

        using var response = await HttpClient.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        response.EnsureSuccessStatusCode();

        await using (var source = await response.Content.ReadAsStreamAsync(cancellationToken))
        await using (var target = File.Create(tempPath))
        {
            await source.CopyToAsync(target, cancellationToken);
        }

        if (File.Exists(modelPath))
        {
            File.Delete(modelPath);
        }

        File.Move(tempPath, modelPath);
        _logger.Info($"Whisper model '{selectedModel}' downloaded successfully.");
        return new ModelAvailabilityResult(selectedModel, modelPath, Downloaded: true);
    }
}

public sealed record ModelAvailabilityResult(string ModelName, string ModelPath, bool Downloaded);
