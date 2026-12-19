using System.Diagnostics;
using System.Runtime.InteropServices;

namespace WindowsPtt.Interop;

public sealed class GlobalKeyboardHook : IDisposable
{
    private readonly NativeMethods.LowLevelKeyboardProc _proc;
    private nint _hookHandle;

    public GlobalKeyboardHook()
    {
        _proc = HookCallback;
        using var process = Process.GetCurrentProcess();
        using var module = process.MainModule;
        var moduleHandle = NativeMethods.GetModuleHandle(module?.ModuleName);
        _hookHandle = NativeMethods.SetWindowsHookEx(NativeMethods.WH_KEYBOARD_LL, _proc, moduleHandle, 0);

        if (_hookHandle == 0)
        {
            throw new InvalidOperationException($"Failed to install keyboard hook. Win32 error: {Marshal.GetLastWin32Error()}");
        }
    }

    public event EventHandler<GlobalKeyEventArgs>? KeyDown;

    public event EventHandler<GlobalKeyEventArgs>? KeyUp;

    private nint HookCallback(int nCode, nuint wParam, nint lParam)
    {
        if (nCode == NativeMethods.HC_ACTION)
        {
            var keyboardData = Marshal.PtrToStructure<NativeMethods.KbdLlHookStruct>(lParam);
            var args = new GlobalKeyEventArgs((int)keyboardData.vkCode, (keyboardData.flags & NativeMethods.LLKHF_INJECTED) != 0);

            try
            {
                switch ((int)wParam)
                {
                    case NativeMethods.WM_KEYDOWN:
                    case NativeMethods.WM_SYSKEYDOWN:
                        KeyDown?.Invoke(this, args);
                        break;
                    case NativeMethods.WM_KEYUP:
                    case NativeMethods.WM_SYSKEYUP:
                        KeyUp?.Invoke(this, args);
                        break;
                }
            }
            catch (Exception ex)
            {
                // An exception escaping a low-level hook callback terminates the process.
                Debug.WriteLine($"Keyboard hook handler failed: {ex}");
            }

            if (args.Handled)
            {
                // Swallow the key so the focused application never sees it.
                return 1;
            }
        }

        return NativeMethods.CallNextHookEx(_hookHandle, nCode, wParam, lParam);
    }

    public void Dispose()
    {
        if (_hookHandle != 0)
        {
            NativeMethods.UnhookWindowsHookEx(_hookHandle);
            _hookHandle = 0;
        }
        GC.SuppressFinalize(this);
    }
}

public sealed class GlobalKeyEventArgs : EventArgs
{
    public GlobalKeyEventArgs(int virtualKeyCode, bool injected = false)
    {
        VirtualKeyCode = virtualKeyCode;
        Injected = injected;
    }

    public int VirtualKeyCode { get; }

    /// <summary>True for synthesized input, such as MurmurKey's own paste keystrokes.</summary>
    public bool Injected { get; }

    /// <summary>Set by a handler to keep the key from reaching other applications.</summary>
    public bool Handled { get; set; }
}
