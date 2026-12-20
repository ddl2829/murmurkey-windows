using System.Windows.Forms;
using WindowsPtt.Interop;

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

        await WaitForModifierReleaseAsync(cancellationToken);

        // Set the clipboard right before pasting so nothing can replace it in between.
        await RunStaAsync(() =>
        {
            Clipboard.SetDataObject(CreatePrivateTextData(text), copy: true, retryTimes: 10, retryDelay: 100);
            SendKeys.SendWait("^v");
            SendKeys.SendWait(" ");
        }, cancellationToken);

        _logger.Info("Clipboard paste flow completed.");
    }

    // Windows clipboard history and cloud clipboard honor these registered formats
    // (DWORD 0 = do not include / do not upload).
    private static DataObject CreatePrivateTextData(string text)
    {
        var data = new DataObject();
        data.SetText(text, TextDataFormat.UnicodeText);
        data.SetData("CanIncludeInClipboardHistory", new MemoryStream(BitConverter.GetBytes(0)));
        data.SetData("CanUploadToCloudClipboard", new MemoryStream(BitConverter.GetBytes(0)));
        return data;
    }

    // A hotkey such as Ctrl+Shift+X stops recording when X is released, so Shift may still be
    // held; injecting Ctrl+V then would send Ctrl+Shift+V. Wait briefly for modifiers to clear.
    private async Task WaitForModifierReleaseAsync(CancellationToken cancellationToken)
    {
        var deadline = DateTime.UtcNow.AddSeconds(2);
        while (AnyModifierDown())
        {
            if (DateTime.UtcNow >= deadline)
            {
                _logger.Info("Modifier keys still held before paste; pasting anyway.");
                return;
            }

            await Task.Delay(25, cancellationToken);
        }
    }

    private static bool AnyModifierDown()
    {
        return NativeMethods.IsKeyDown(NativeMethods.VK_CONTROL)
            || NativeMethods.IsKeyDown(NativeMethods.VK_SHIFT)
            || NativeMethods.IsKeyDown(NativeMethods.VK_MENU)
            || NativeMethods.IsKeyDown(NativeMethods.VK_LWIN)
            || NativeMethods.IsKeyDown(NativeMethods.VK_RWIN);
    }

    private static async Task RunStaAsync(Action action, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

        var thread = new Thread(() =>
        {
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                action();
                cancellationToken.ThrowIfCancellationRequested();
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
