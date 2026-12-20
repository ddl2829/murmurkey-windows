using System.Diagnostics;
using WindowsPtt.Config;
using WindowsPtt.Services;

namespace WindowsPtt.Tests;

public sealed class WhisperTranscriberCancellationTests
{
    [Fact]
    public async Task CancellationKillsProcessTreeAndDeletesPartialTranscript()
    {
        using var directory = new TestDirectory();
        var logger = new AppLogger(directory.GetPath("logs"));
        var outputBase = directory.GetPath("transcript");
        var childPath = outputBase + ".child";
        var modelPath = directory.GetPath("model.bin");
        var inputPath = directory.GetPath("input.wav");
        await File.WriteAllTextAsync(modelPath, "model");
        await File.WriteAllTextAsync(inputPath, "audio");

        var settings = new AppSettings
        {
            WhisperExecutablePath = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.System),
                "WindowsPowerShell",
                "v1.0",
                "powershell.exe"),
            WhisperModelPath = modelPath,
            WhisperArgumentsTemplate =
                // -NoNewWindow keeps the grandchild in the hidden console; otherwise it opens a
                // visible terminal window that is left behind when the test kills it.
                "-NoProfile -Command \"$child = Start-Process powershell.exe -ArgumentList '-NoProfile','-Command','Start-Sleep -Seconds 30' -NoNewWindow -PassThru; " +
                "Set-Content -LiteralPath '{output_base}.txt' -Value 'partial'; " +
                "Set-Content -LiteralPath '{output_base}.child' -Value $child.Id; Wait-Process -Id $child.Id\""
        };
        var transcriber = new WhisperTranscriber(logger, () => outputBase);
        using var cancellation = new CancellationTokenSource();

        var transcription = transcriber.TranscribeAsync(settings, inputPath, cancellation.Token);
        var childProcessId = await ReadProcessIdAsync(childPath);

        try
        {
            cancellation.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => transcription);
            Assert.False(File.Exists(outputBase + ".txt"));
            await WaitForProcessExitAsync(childProcessId);
        }
        finally
        {
            cancellation.Cancel();
            try
            {
                await transcription.WaitAsync(TimeSpan.FromSeconds(10));
            }
            catch
            {
            }
        }
    }

    private static async Task<int> ReadProcessIdAsync(string path)
    {
        var timeout = Stopwatch.StartNew();
        while (timeout.Elapsed < TimeSpan.FromSeconds(10))
        {
            try
            {
                // The .txt partial is written first, so once a PID is readable the test is
                // guaranteed to cancel with a partial transcript on disk.
                if (File.Exists(path) && int.TryParse((await File.ReadAllTextAsync(path)).Trim(), out var processId))
                {
                    return processId;
                }
            }
            catch (IOException)
            {
            }

            await Task.Delay(25);
        }

        throw new TimeoutException($"Timed out reading '{path}'.");
    }

    private static async Task WaitForProcessExitAsync(int processId)
    {
        var timeout = Stopwatch.StartNew();
        while (IsRunning(processId))
        {
            Assert.True(timeout.Elapsed < TimeSpan.FromSeconds(10), $"Child process {processId} was not terminated.");
            await Task.Delay(25);
        }
    }

    private static bool IsRunning(int processId)
    {
        try
        {
            using var process = Process.GetProcessById(processId);
            return !process.HasExited;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }
}
