using System.IO.Compression;
using WindowsPtt.Config;
using WindowsPtt.Services;

namespace WindowsPtt.Tests;

public sealed class DownloaderCancellationTests
{
    [Fact]
    public async Task ModelCancellationDeletesPartialDownloadAndCanRetry()
    {
        using var directory = new TestDirectory();
        using var firstHandler = new BlockingHttpMessageHandler();
        using var firstClient = new HttpClient(firstHandler);
        var logger = new AppLogger(directory.GetPath("logs"));
        var modelPath = directory.GetPath("ggml-small.bin");
        var settings = new AppSettings { WhisperModelPath = modelPath };
        var downloader = new WhisperModelDownloader(logger, firstClient, _ => directory.GetPath("no-shared.bin"));
        using var cancellation = new CancellationTokenSource();

        var download = downloader.EnsureModelExistsAsync(settings, cancellation.Token);
        await firstHandler.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => download);
        Assert.False(File.Exists(modelPath));
        Assert.False(File.Exists(modelPath + ".download"));

        using var retryClient = new HttpClient(new StaticHttpMessageHandler("model"));
        var retry = new WhisperModelDownloader(logger, retryClient, _ => directory.GetPath("no-shared.bin"));
        var result = await retry.EnsureModelExistsAsync(settings, CancellationToken.None);

        Assert.True(result.Downloaded);
        Assert.Equal("model", await File.ReadAllTextAsync(modelPath));
    }

    [Fact]
    public async Task RuntimeCancellationDeletesArchiveAndExtractionDirectoryAndCanRetry()
    {
        using var directory = new TestDirectory();
        using var firstHandler = new BlockingHttpMessageHandler();
        using var firstClient = new HttpClient(firstHandler);
        var logger = new AppLogger(directory.GetPath("logs"));
        var installDirectory = directory.GetPath("runtime");
        var executablePath = Path.Combine(installDirectory, "Release", "whisper-cli.exe");
        var settings = new AppSettings { WhisperExecutablePath = executablePath };
        var downloader = new WhisperRuntimeDownloader(logger, firstClient, () => installDirectory, () => "https://example.test/runtime.zip",
            () => directory.GetPath("no-shared"));
        using var cancellation = new CancellationTokenSource();

        var download = downloader.EnsureRuntimeExistsAsync(settings, cancellation.Token);
        await firstHandler.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => download);
        Assert.False(Directory.Exists(installDirectory + ".extracting"));

        var archive = CreateRuntimeArchive(directory.GetPath("runtime.zip"));
        using var retryClient = new HttpClient(new StaticHttpMessageHandler(await File.ReadAllBytesAsync(archive)));
        var retry = new WhisperRuntimeDownloader(logger, retryClient, () => installDirectory, () => "https://example.test/runtime.zip",
            () => directory.GetPath("no-shared"));
        var result = await retry.EnsureRuntimeExistsAsync(settings, CancellationToken.None);

        Assert.True(result.Downloaded);
        Assert.True(File.Exists(executablePath));
    }

    [Fact]
    public async Task ModelIsReusedFromClaudeDiveWithoutDownloading()
    {
        using var directory = new TestDirectory();
        var shared = directory.GetPath("claudedive-ggml-small.bin");
        await File.WriteAllTextAsync(shared, "shared model");
        var modelPath = directory.GetPath("ggml-small.bin");
        using var client = new HttpClient(new FailingHttpMessageHandler());
        var downloader = new WhisperModelDownloader(new AppLogger(directory.GetPath("logs")), client, _ => shared);

        var result = await downloader.EnsureModelExistsAsync(new AppSettings { WhisperModelPath = modelPath }, CancellationToken.None);

        Assert.False(result.Downloaded);
        Assert.Equal("shared model", await File.ReadAllTextAsync(modelPath));
        File.Delete(shared);  // a hard link: MurmurKey's copy survives ClaudeDive removing its own
        Assert.Equal("shared model", await File.ReadAllTextAsync(modelPath));
    }

    [Fact]
    public async Task RuntimeIsReusedFromClaudeDiveWithoutDownloading()
    {
        using var directory = new TestDirectory();
        var shared = directory.GetPath("claudedive-runtime");
        Directory.CreateDirectory(Path.Combine(shared, "Release"));
        await File.WriteAllTextAsync(Path.Combine(shared, "Release", "whisper-cli.exe"), "runtime");
        var installDirectory = directory.GetPath("runtime");
        var executablePath = Path.Combine(installDirectory, "Release", "whisper-cli.exe");
        using var client = new HttpClient(new FailingHttpMessageHandler());
        var downloader = new WhisperRuntimeDownloader(new AppLogger(directory.GetPath("logs")), client,
            () => installDirectory, () => "https://example.test/runtime.zip", () => shared);

        var result = await downloader.EnsureRuntimeExistsAsync(new AppSettings { WhisperExecutablePath = executablePath },
            CancellationToken.None);

        Assert.False(result.Downloaded);
        Assert.Equal("runtime", await File.ReadAllTextAsync(executablePath));
    }

    private static string CreateRuntimeArchive(string path)
    {
        using var archive = ZipFile.Open(path, ZipArchiveMode.Create);
        var entry = archive.CreateEntry("Release/whisper-cli.exe");
        using var writer = new StreamWriter(entry.Open());
        writer.Write("runtime");
        return path;
    }

    private sealed class FailingHttpMessageHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) =>
            throw new InvalidOperationException("No download should happen when a shared copy exists.");
    }

    private sealed class StaticHttpMessageHandler : HttpMessageHandler
    {
        private readonly byte[] _content;

        public StaticHttpMessageHandler(string content)
            : this(System.Text.Encoding.UTF8.GetBytes(content))
        {
        }

        public StaticHttpMessageHandler(byte[] content)
        {
            _content = content;
        }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(_content)
            });
        }
    }
}
