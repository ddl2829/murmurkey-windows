using System.IO.Compression;
using System.Net.Http;
using WindowsPtt.Config;

namespace WindowsPtt.Services;

public sealed class WhisperRuntimeDownloader
{
    private static readonly HttpClient HttpClient = new();
    private readonly AppLogger _logger;

    public WhisperRuntimeDownloader(AppLogger logger)
    {
        _logger = logger;
    }

    public async Task<WhisperRuntimeResult> EnsureRuntimeExistsAsync(AppSettings settings, CancellationToken cancellationToken)
    {
        var executablePath = string.IsNullOrWhiteSpace(settings.WhisperExecutablePath)
            ? WhisperRuntimeCatalog.GetDefaultExecutablePath()
            : settings.WhisperExecutablePath;

        settings.WhisperExecutablePath = executablePath;

        if (File.Exists(executablePath))
        {
            _logger.Info($"Whisper runtime already present at '{executablePath}'.");
            return new WhisperRuntimeResult(executablePath, Downloaded: false);
        }

        var installDirectory = WhisperRuntimeCatalog.GetInstallDirectory();
        var downloadUrl = WhisperRuntimeCatalog.GetDownloadUrl();
        var zipPath = Path.Combine(Path.GetTempPath(), $"windows-ptt-whisper-{WhisperRuntimeCatalog.ReleaseVersion}.zip");
        var extractDirectory = installDirectory + ".extracting";

        _logger.Info($"Downloading whisper.cpp runtime from '{downloadUrl}' to '{installDirectory}'.");
        Directory.CreateDirectory(Path.GetDirectoryName(installDirectory)!);

        using (var response = await HttpClient.GetAsync(downloadUrl, HttpCompletionOption.ResponseHeadersRead, cancellationToken))
        {
            response.EnsureSuccessStatusCode();
            await using var source = await response.Content.ReadAsStreamAsync(cancellationToken);
            await using var target = File.Create(zipPath);
            await source.CopyToAsync(target, cancellationToken);
        }

        if (Directory.Exists(extractDirectory))
        {
            Directory.Delete(extractDirectory, recursive: true);
        }

        ZipFile.ExtractToDirectory(zipPath, extractDirectory);
        File.Delete(zipPath);

        if (Directory.Exists(installDirectory))
        {
            Directory.Delete(installDirectory, recursive: true);
        }

        Directory.Move(extractDirectory, installDirectory);

        if (!File.Exists(executablePath))
        {
            throw new FileNotFoundException("Bundled whisper.cpp executable was not found after extraction.", executablePath);
        }

        _logger.Info($"whisper.cpp runtime downloaded successfully to '{installDirectory}'.");
        return new WhisperRuntimeResult(executablePath, Downloaded: true);
    }
}

public sealed record WhisperRuntimeResult(string ExecutablePath, bool Downloaded);
