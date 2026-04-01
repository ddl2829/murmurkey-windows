using System.Diagnostics;
using WindowsPtt.Config;

namespace WindowsPtt.Services;

public sealed class WhisperTranscriber
{
    private readonly AppLogger _logger;

    public WhisperTranscriber(AppLogger logger)
    {
        _logger = logger;
    }

    public async Task<string> TranscribeAsync(AppSettings settings, string inputPath, CancellationToken cancellationToken)
    {
        if (!File.Exists(settings.WhisperExecutablePath))
        {
            throw new FileNotFoundException("Whisper executable was not found.", settings.WhisperExecutablePath);
        }

        if (!File.Exists(settings.WhisperModelPath))
        {
            throw new FileNotFoundException("Whisper model was not found.", settings.WhisperModelPath);
        }

        var outputBase = Path.Combine(Path.GetTempPath(), $"windows-ptt-{Guid.NewGuid():N}");
        var arguments = settings.WhisperArgumentsTemplate
            .Replace("{model}", settings.WhisperModelPath, StringComparison.Ordinal)
            .Replace("{input}", inputPath, StringComparison.Ordinal)
            .Replace("{threads}", settings.ThreadCount.ToString(), StringComparison.Ordinal)
            .Replace("{output_base}", outputBase, StringComparison.Ordinal);

        var startInfo = new ProcessStartInfo
        {
            FileName = settings.WhisperExecutablePath,
            Arguments = arguments,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };

        using var process = new Process { StartInfo = startInfo };
        _logger.Info($"Starting whisper-cpp. exe='{settings.WhisperExecutablePath}', model='{settings.WhisperModelPath}', input='{inputPath}'");
        process.Start();

        var stdoutTask = process.StandardOutput.ReadToEndAsync(cancellationToken);
        var stderrTask = process.StandardError.ReadToEndAsync(cancellationToken);
        await process.WaitForExitAsync(cancellationToken);

        var stdout = await stdoutTask;
        var stderr = await stderrTask;
        var outputFile = outputBase + ".txt";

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
            File.Delete(outputFile);
            _logger.Info($"whisper-cpp completed successfully. transcript_length={text.Length}");
            _logger.Info($"whisper-cpp transcript='{EscapeForLog(text)}'");
            return text;
        }

        var trimmedStdout = stdout.Trim();
        _logger.Info($"whisper-cpp completed successfully using stdout fallback. transcript_length={trimmedStdout.Length}");
        _logger.Info($"whisper-cpp transcript='{EscapeForLog(trimmedStdout)}'");
        return trimmedStdout;
    }

    private static string EscapeForLog(string value)
    {
        return value
            .Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("\r", "\\r", StringComparison.Ordinal)
            .Replace("\n", "\\n", StringComparison.Ordinal);
    }
}
