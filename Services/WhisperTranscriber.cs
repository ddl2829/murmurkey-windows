using System.Diagnostics;
using System.Net.Http;
using System.Text.Json;
using NAudio.Wave;
using WindowsPtt.Config;

namespace WindowsPtt.Services;

public sealed class WhisperTranscriber : IDisposable
{
    private readonly AppLogger _logger;
    private readonly Func<string> _createOutputBase;
    private readonly WhisperServer _server;

    public WhisperTranscriber(AppLogger logger)
        : this(logger, () => Path.Combine(Path.GetTempPath(), $"windows-ptt-{Guid.NewGuid():N}"))
    {
    }

    internal WhisperTranscriber(AppLogger logger, Func<string> createOutputBase)
    {
        _logger = logger;
        _createOutputBase = createOutputBase;
        _server = new WhisperServer(logger);
    }

    /// <summary>
    /// Loads the model into the background server ahead of the first clip, or stops the server
    /// when keeping the model loaded is turned off.
    /// </summary>
    public async Task WarmUpAsync(AppSettings settings, CancellationToken cancellationToken)
    {
        if (!settings.KeepModelLoaded)
        {
            await _server.StopAsync();
        }
        else if (File.Exists(settings.WhisperExecutablePath) && File.Exists(settings.WhisperModelPath))
        {
            await _server.EnsureStartedAsync(settings, cancellationToken);
        }
    }

    public void Dispose() => _server.Dispose();

    /// <param name="verbose">False for live-preview passes, which would otherwise log every partial transcript.</param>
    public async Task<string> TranscribeAsync(AppSettings settings, string inputPath, CancellationToken cancellationToken, bool verbose = true)
    {
        if (!File.Exists(settings.WhisperExecutablePath))
        {
            throw new FileNotFoundException("Whisper executable was not found.", settings.WhisperExecutablePath);
        }

        if (!File.Exists(settings.WhisperModelPath))
        {
            throw new FileNotFoundException("Whisper model was not found.", settings.WhisperModelPath);
        }

        if (settings.KeepModelLoaded && await _server.EnsureStartedAsync(settings, cancellationToken))
        {
            try
            {
                var started = Stopwatch.GetTimestamp();
                var audioContext = WhisperServer.GetAudioContext(GetDuration(inputPath));
                var text = (await _server.TranscribeAsync(inputPath, audioContext, VocabularyPrompt.Build(settings.Vocabulary, settings.Dictionary), cancellationToken)).Trim();
                if (verbose)
                {
                    _logger.Info($"whisper-server completed. transcript_length={text.Length}, audio_ctx={audioContext}, elapsed_ms={Stopwatch.GetElapsedTime(started).TotalMilliseconds:N0}");
                    _logger.Info($"whisper-server transcript='{EscapeForLog(text)}'");
                }

                return text;
            }
            catch (Exception ex) when (ex is HttpRequestException or InvalidOperationException or JsonException or IOException or KeyNotFoundException)
            {
                _logger.Error("whisper-server request failed; retrying this clip with whisper-cli.", ex);
            }
        }

        return await TranscribeWithCliAsync(settings, inputPath, cancellationToken, verbose);
    }

    private static TimeSpan GetDuration(string wavPath)
    {
        using var reader = new WaveFileReader(wavPath);
        return reader.TotalTime;
    }

    private async Task<string> TranscribeWithCliAsync(AppSettings settings, string inputPath, CancellationToken cancellationToken, bool verbose)
    {
        var outputBase = _createOutputBase();
        var arguments = settings.WhisperArgumentsTemplate
            .Replace("{model}", settings.WhisperModelPath, StringComparison.Ordinal)
            .Replace("{input}", inputPath, StringComparison.Ordinal)
            .Replace("{threads}", settings.ThreadCount.ToString(), StringComparison.Ordinal)
            .Replace("{output_base}", outputBase, StringComparison.Ordinal);
        var prompt = VocabularyPrompt.Build(settings.Vocabulary, settings.Dictionary);
        if (prompt.Length > 0 && !arguments.Contains("--prompt", StringComparison.Ordinal))
        {
            // The prompt never contains quotes, so it can be quoted as-is.
            arguments += $" --prompt \"{prompt}\"";
        }

        var startInfo = new ProcessStartInfo
        {
            FileName = settings.WhisperExecutablePath,
            Arguments = arguments,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };

        var outputFile = outputBase + ".txt";
        try
        {
            using var process = new Process { StartInfo = startInfo };
            if (verbose) _logger.Info($"Starting whisper-cpp. exe='{settings.WhisperExecutablePath}', model='{settings.WhisperModelPath}', input='{inputPath}'");
            process.Start();

            var stdoutTask = process.StandardOutput.ReadToEndAsync();
            var stderrTask = process.StandardError.ReadToEndAsync();
            try
            {
                await process.WaitForExitAsync(cancellationToken);
            }
            catch (OperationCanceledException)
            {
                if (!process.HasExited)
                {
                    if (verbose) _logger.Info($"Stopping cancelled whisper-cpp process. pid={process.Id}");
                    try
                    {
                        process.Kill(entireProcessTree: true);
                    }
                    catch (InvalidOperationException) when (process.HasExited)
                    {
                    }
                    catch (System.ComponentModel.Win32Exception ex)
                    {
                        _logger.Error($"Could not stop whisper-cpp process. pid={process.Id}", ex);
                    }
                }

                await process.WaitForExitAsync(CancellationToken.None);
                try
                {
                    await Task.WhenAll(stdoutTask, stderrTask);
                }
                catch
                {
                    // Process termination can close redirected streams abruptly.
                }

                throw;
            }

            var stdout = await stdoutTask;
            var stderr = await stderrTask;
            cancellationToken.ThrowIfCancellationRequested();

            if (process.ExitCode != 0)
            {
                _logger.Error($"whisper-cpp failed with exit code {process.ExitCode}. stderr='{stderr.Trim()}'");
                throw new InvalidOperationException(string.IsNullOrWhiteSpace(stderr)
                    ? $"whisper-cpp exited with code {process.ExitCode}."
                    : stderr.Trim());
            }

            if (File.Exists(outputFile))
            {
                var text = (await File.ReadAllTextAsync(outputFile, cancellationToken)).Trim();
                if (verbose)
                {
                    _logger.Info($"whisper-cpp completed successfully. transcript_length={text.Length}");
                    _logger.Info($"whisper-cpp transcript='{EscapeForLog(text)}'");
                }

                return text;
            }

            var trimmedStdout = stdout.Trim();
            if (verbose)
            {
                _logger.Info($"whisper-cpp completed successfully using stdout fallback. transcript_length={trimmedStdout.Length}");
                _logger.Info($"whisper-cpp transcript='{EscapeForLog(trimmedStdout)}'");
            }

            return trimmedStdout;
        }
        finally
        {
            try
            {
                if (File.Exists(outputFile))
                {
                    File.Delete(outputFile);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                _logger.Error($"Failed to delete transcript output '{outputFile}'.", ex);
            }
        }
    }

    private static string EscapeForLog(string value)
    {
        return value
            .Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("\r", "\\r", StringComparison.Ordinal)
            .Replace("\n", "\\n", StringComparison.Ordinal);
    }
}
