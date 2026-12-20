using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text.Json;
using WindowsPtt.Config;
using WindowsPtt.Interop;

namespace WindowsPtt.Services;

/// <summary>
/// Keeps whisper.cpp's <c>whisper-server</c> running on a loopback port with the model loaded,
/// so each clip costs only inference instead of a process start and a model load.
/// </summary>
public sealed class WhisperServer : IDisposable
{
    public const string ExecutableName = "whisper-server.exe";

    /// <summary>
    /// Encoder frames per request, fixed for the server's lifetime: 768 of Whisper's 1500 frames
    /// for 30 s (about 15 s of audio), which halves the work for typical clips. It must not change
    /// between requests: in whisper.cpp 1.8.4, a request with a different audio_ctx than the one
    /// before corrupts later results (changed words, a repeated sentence, a stray "[Music]").
    /// </summary>
    public const int AudioContext = 768;

    /// <summary>The longest clip one request covers, leaving 2 s of the window as margin.</summary>
    public static readonly TimeSpan MaxClipDuration = TimeSpan.FromSeconds(AudioContext / 50.0 - 2.0);
    private static readonly TimeSpan StartupTimeout = TimeSpan.FromSeconds(90);

    private readonly AppLogger _logger;
    private readonly HttpClient _http = new() { Timeout = Timeout.InfiniteTimeSpan };
    private readonly SemaphoreSlim _startLock = new(1, 1);
    private readonly Queue<string> _outputTail = new();
    private ChildProcessJob? _job;
    private Process? _process;
    private Uri? _baseUri;
    private string? _runningKey;
    private string? _failedKey;
    private bool _disposed;

    public WhisperServer(AppLogger logger)
    {
        _logger = logger;
    }

    public static string GetExecutablePath(AppSettings settings) =>
        Path.Combine(Path.GetDirectoryName(settings.WhisperExecutablePath) ?? string.Empty, ExecutableName);


    /// <summary>
    /// Starts the server for these settings, or reuses the running one. Returns false when the
    /// server is unavailable for these settings, in which case the caller uses whisper-cli.
    /// </summary>
    public async Task<bool> EnsureStartedAsync(AppSettings settings, CancellationToken cancellationToken)
    {
        var executablePath = GetExecutablePath(settings);
        var key = string.Join('|', executablePath, settings.WhisperModelPath, settings.ThreadCount);
        await _startLock.WaitAsync(cancellationToken);
        try
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_process is { HasExited: false } && _runningKey == key)
            {
                return true;
            }

            if (_failedKey == key)
            {
                return false;
            }

            StopProcess();
            if (!File.Exists(executablePath))
            {
                _logger.Info($"whisper-server not found; transcribing with whisper-cli per clip. path='{executablePath}'");
                _failedKey = key;
                return false;
            }

            try
            {
                await StartAsync(executablePath, settings, cancellationToken);
                _runningKey = key;
                _failedKey = null;
                return true;
            }
            catch (OperationCanceledException)
            {
                StopProcess();
                throw;
            }
            catch (Exception ex)
            {
                _logger.Error("Could not start whisper-server; transcribing with whisper-cli per clip until settings change.", ex);
                StopProcess();
                _failedKey = key;
                return false;
            }
        }
        finally
        {
            _startLock.Release();
        }
    }

    /// <summary>Stops the server and frees the model's memory.</summary>
    public async Task StopAsync()
    {
        await _startLock.WaitAsync();
        try
        {
            if (!_disposed)
            {
                StopProcess();
                _failedKey = null;
            }
        }
        finally
        {
            _startLock.Release();
        }
    }

    /// <param name="prompt">Names and terms for Whisper to expect; empty for none.</param>
    /// <param name="wavPath">A clip no longer than <see cref="MaxClipDuration"/>; the rest would not be heard.</param>
    public async Task<string> TranscribeAsync(string wavPath, string prompt, CancellationToken cancellationToken)
    {
        var baseUri = _baseUri ?? throw new InvalidOperationException("whisper-server is not running.");
        using var content = new MultipartFormDataContent();
        await using var file = File.OpenRead(wavPath);
        content.Add(new StreamContent(file), "file", Path.GetFileName(wavPath));
        content.Add(new StringContent("json"), "response_format");
        content.Add(new StringContent("0.0"), "temperature");
        if (prompt.Length > 0)
        {
            content.Add(new StringContent(prompt), "prompt");
        }

        content.Add(new StringContent(AudioContext.ToString(CultureInfo.InvariantCulture)), "audio_ctx");

        using var response = await _http.PostAsync(new Uri(baseUri, "inference"), content, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException($"whisper-server returned HTTP {(int)response.StatusCode}: {body.Trim()}");
        }

        using var document = JsonDocument.Parse(body);
        if (document.RootElement.TryGetProperty("error", out var error))
        {
            throw new InvalidOperationException($"whisper-server error: {error.GetString()}");
        }

        return document.RootElement.GetProperty("text").GetString() ?? string.Empty;
    }

    private async Task StartAsync(string executablePath, AppSettings settings, CancellationToken cancellationToken)
    {
        var port = GetFreeLoopbackPort();
        var startInfo = new ProcessStartInfo
        {
            FileName = executablePath,
            Arguments = $"-m \"{settings.WhisperModelPath}\" -t {settings.ThreadCount} --host 127.0.0.1 --port {port}",
            WorkingDirectory = Path.GetDirectoryName(executablePath),
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };

        lock (_outputTail)
        {
            _outputTail.Clear();
        }

        var started = Stopwatch.StartNew();
        var process = new Process { StartInfo = startInfo };
        process.OutputDataReceived += (_, e) => RememberOutput(e.Data);
        process.ErrorDataReceived += (_, e) => RememberOutput(e.Data);
        process.Start();
        _process = process;
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        _job ??= new ChildProcessJob();
        _job.Add(process);
        _baseUri = new Uri($"http://127.0.0.1:{port}/");
        _logger.Info($"Starting whisper-server. pid={process.Id}, port={port}, model='{settings.WhisperModelPath}', threads={settings.ThreadCount}");

        while (true)
        {
            if (process.HasExited)
            {
                throw new InvalidOperationException($"whisper-server exited with code {process.ExitCode}. {GetOutputTail()}");
            }

            if (started.Elapsed > StartupTimeout)
            {
                throw new TimeoutException($"whisper-server did not become ready within {StartupTimeout.TotalSeconds:N0} s. {GetOutputTail()}");
            }

            try
            {
                using var probe = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                probe.CancelAfter(TimeSpan.FromSeconds(2));
                using var response = await _http.GetAsync(_baseUri, probe.Token);
                if (response.IsSuccessStatusCode)
                {
                    _logger.Info($"whisper-server ready with the model loaded. startup_ms={started.ElapsedMilliseconds}");
                    return;
                }
            }
            catch (HttpRequestException)
            {
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
            }

            await Task.Delay(100, cancellationToken);
        }
    }

    private static int GetFreeLoopbackPort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    private void RememberOutput(string? line)
    {
        if (string.IsNullOrWhiteSpace(line))
        {
            return;
        }

        lock (_outputTail)
        {
            _outputTail.Enqueue(line);
            while (_outputTail.Count > 8)
            {
                _outputTail.Dequeue();
            }
        }
    }

    private string GetOutputTail()
    {
        lock (_outputTail)
        {
            return _outputTail.Count == 0 ? string.Empty : "Output: " + string.Join(" | ", _outputTail);
        }
    }

    private void StopProcess()
    {
        var process = _process;
        _process = null;
        _baseUri = null;
        _runningKey = null;
        if (process is null)
        {
            return;
        }

        try
        {
            if (!process.HasExited)
            {
                _logger.Info($"Stopping whisper-server. pid={process.Id}");
                process.Kill(entireProcessTree: true);
                process.WaitForExit(5000);
            }
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            _logger.Error("Could not stop whisper-server.", ex);
        }
        finally
        {
            process.Dispose();
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        StopProcess();
        _job?.Dispose();
        _http.Dispose();
    }
}
