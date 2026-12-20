using System.IO.Compression;
using System.Net.Http;
using WindowsPtt.Config;

namespace WindowsPtt.Services;

public sealed class WhisperRuntimeDownloader
{
    private static readonly HttpClient HttpClient = new();
    private readonly AppLogger _logger;
    private readonly HttpClient _httpClient;
    private readonly Func<string> _getInstallDirectory;
    private readonly Func<string> _getDownloadUrl;
    private readonly Func<string> _getSharedDirectory;

    public WhisperRuntimeDownloader(AppLogger logger)
        : this(logger, HttpClient, WhisperRuntimeCatalog.GetInstallDirectory, WhisperRuntimeCatalog.GetDownloadUrl)
    {
    }

    internal WhisperRuntimeDownloader(
        AppLogger logger,
        HttpClient httpClient,
        Func<string> getInstallDirectory,
        Func<string> getDownloadUrl,
        Func<string>? getSharedDirectory = null)
    {
        _logger = logger;
        _httpClient = httpClient;
        _getInstallDirectory = getInstallDirectory;
        _getDownloadUrl = getDownloadUrl;
        _getSharedDirectory = getSharedDirectory ?? SharedWhisperCache.ClaudeDiveRuntimeDirectory;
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

        var installDirectory = _getInstallDirectory();
        var shared = _getSharedDirectory();
        if (Path.GetFullPath(executablePath).StartsWith(Path.GetFullPath(installDirectory), StringComparison.OrdinalIgnoreCase)
            && SharedWhisperCache.TryShareDirectory(shared, installDirectory, _logger)
            && File.Exists(executablePath))
        {
            _logger.Info($"Reused ClaudeDive's whisper.cpp runtime from '{shared}'.");
            return new WhisperRuntimeResult(executablePath, Downloaded: false);
        }

        var downloadUrl = _getDownloadUrl();
        var zipPath = Path.Combine(Path.GetTempPath(), $"windows-ptt-whisper-{WhisperRuntimeCatalog.ReleaseVersion}-{Guid.NewGuid():N}.zip");
        var extractDirectory = installDirectory + ".extracting";

        _logger.Info($"Downloading whisper.cpp runtime from '{downloadUrl}' to '{installDirectory}'.");
        Directory.CreateDirectory(Path.GetDirectoryName(installDirectory)!);

        try
        {
            using (var response = await _httpClient.GetAsync(downloadUrl, HttpCompletionOption.ResponseHeadersRead, cancellationToken))
            {
                response.EnsureSuccessStatusCode();
                await using var source = await response.Content.ReadAsStreamAsync(cancellationToken);
                await using var target = File.Create(zipPath);
                await source.CopyToAsync(target, cancellationToken);
            }

            cancellationToken.ThrowIfCancellationRequested();
            if (Directory.Exists(extractDirectory))
            {
                Directory.Delete(extractDirectory, recursive: true);
            }

            await ExtractArchiveAsync(zipPath, extractDirectory, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();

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
        finally
        {
            if (File.Exists(zipPath))
            {
                File.Delete(zipPath);
            }

            if (Directory.Exists(extractDirectory))
            {
                Directory.Delete(extractDirectory, recursive: true);
            }
        }
    }

    private static async Task ExtractArchiveAsync(
        string archivePath,
        string destinationDirectory,
        CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(destinationDirectory);
        var destinationRoot = Path.GetFullPath(destinationDirectory) + Path.DirectorySeparatorChar;

        await using var archiveStream = File.OpenRead(archivePath);
        using var archive = new ZipArchive(archiveStream, ZipArchiveMode.Read);
        foreach (var entry in archive.Entries)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var destinationPath = Path.GetFullPath(Path.Combine(destinationDirectory, entry.FullName));
            if (!destinationPath.StartsWith(destinationRoot, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException($"Archive entry '{entry.FullName}' is outside the extraction directory.");
            }

            if (string.IsNullOrEmpty(entry.Name))
            {
                Directory.CreateDirectory(destinationPath);
                continue;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(destinationPath)!);
            await using var source = entry.Open();
            await using var target = File.Create(destinationPath);
            await source.CopyToAsync(target, cancellationToken);
        }
    }
}

public sealed record WhisperRuntimeResult(string ExecutablePath, bool Downloaded);
