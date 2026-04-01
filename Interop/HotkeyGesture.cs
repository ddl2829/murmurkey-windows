using System.Windows.Forms;

namespace WindowsPtt.Interop;

public sealed class HotkeyGesture
{
    private HotkeyGesture(Keys key, bool control, bool shift, bool alt)
    {
        Key = key;
        Control = control;
        Shift = shift;
        Alt = alt;
    }

    public Keys Key { get; }

    public bool Control { get; }

    public bool Shift { get; }

    public bool Alt { get; }

    public static HotkeyGesture Parse(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new InvalidOperationException("Hotkey cannot be empty.");
        }

        var segments = value.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var control = false;
        var shift = false;
        var alt = false;
        Keys? key = null;

        foreach (var segment in segments)
        {
            switch (segment.ToLowerInvariant())
            {
                case "ctrl":
                case "control":
                    control = true;
                    break;
                case "shift":
                    shift = true;
                    break;
                case "alt":
                    alt = true;
                    break;
                default:
                    key = (Keys)Enum.Parse(typeof(Keys), segment, ignoreCase: true);
                    break;
            }
        }

        if (key is null || key == Keys.ControlKey || key == Keys.ShiftKey || key == Keys.Menu)
        {
            throw new InvalidOperationException("Hotkey must include a non-modifier key.");
        }

        return new HotkeyGesture(key.Value, control, shift, alt);
    }

    public static HotkeyGesture FromKeyEvent(Keys keyData)
    {
        var keyCode = keyData & Keys.KeyCode;
        return new HotkeyGesture(
            keyCode,
            keyData.HasFlag(Keys.Control),
            keyData.HasFlag(Keys.Shift),
            keyData.HasFlag(Keys.Alt));
    }

    public bool MatchesCurrentState()
    {
        return (!Control || NativeMethods.IsKeyDown(NativeMethods.VK_CONTROL) || NativeMethods.IsKeyDown(NativeMethods.VK_LCONTROL) || NativeMethods.IsKeyDown(NativeMethods.VK_RCONTROL))
            && (!Shift || NativeMethods.IsKeyDown(NativeMethods.VK_SHIFT) || NativeMethods.IsKeyDown(NativeMethods.VK_LSHIFT) || NativeMethods.IsKeyDown(NativeMethods.VK_RSHIFT))
            && (!Alt || NativeMethods.IsKeyDown(NativeMethods.VK_MENU) || NativeMethods.IsKeyDown(NativeMethods.VK_LMENU) || NativeMethods.IsKeyDown(NativeMethods.VK_RMENU));
    }

    public bool ContainsVirtualKey(int vkCode)
    {
        if ((Keys)vkCode == Key)
        {
            return true;
        }

        return (Control && NativeMethods.IsControlKey(vkCode))
            || (Shift && NativeMethods.IsShiftKey(vkCode))
            || (Alt && NativeMethods.IsAltKey(vkCode));
    }

    public bool IsPrimaryKeyDown()
    {
        return NativeMethods.IsKeyDown((int)Key);
    }

    public override string ToString()
    {
        var parts = new List<string>();
        if (Control)
        {
            parts.Add("Control");
        }

        if (Shift)
        {
            parts.Add("Shift");
        }

        if (Alt)
        {
            parts.Add("Alt");
        }

        parts.Add(Enum.GetName(typeof(Keys), Key) ?? Key.ToString());
        return string.Join('+', parts);
    }
}
