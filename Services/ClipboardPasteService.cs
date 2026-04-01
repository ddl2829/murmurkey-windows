using System.Windows.Forms;

namespace WindowsPtt.Services;

public sealed class ClipboardPasteService
{
    private readonly AppLogger _logger;

    public ClipboardPasteService(AppLogger logger)
    {
        _logger = logger;
    }

    public async Task PasteTextAsync(string text, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        _logger.Info($"Preparing clipboard paste. text='{EscapeForLog(text)}'");

        await RunStaAsync(() =>
        {
            Clipboard.SetText(text);
        }, cancellationToken);

        await RunStaAsync(() =>
        {
            SendKeys.SendWait("^v");
            SendKeys.SendWait(" ");
        }, cancellationToken);

        _logger.Info("Clipboard paste flow completed.");
    }

    private static async Task RunStaAsync(Action action, CancellationToken cancellationToken)
    {
        var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

        var thread = new Thread(() =>
        {
            try
            {
                action();
                tcs.SetResult(true);
            }
            catch (Exception ex)
            {
                tcs.SetException(ex);
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.IsBackground = true;
        thread.Start();

        using var registration = cancellationToken.Register(() => tcs.TrySetCanceled(cancellationToken));
        await tcs.Task;
    }

    private static string EscapeForLog(string value)
    {
        return value
            .Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("\r", "\\r", StringComparison.Ordinal)
            .Replace("\n", "\\n", StringComparison.Ordinal);
    }
}
