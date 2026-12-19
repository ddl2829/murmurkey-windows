using NAudio.Wave;

namespace WindowsPtt.Services;

/// <summary>
/// Microphones Windows offers for recording. Settings keep the device name rather than its
/// number, because numbers shift whenever a device is plugged in or removed.
/// </summary>
public static class MicrophoneCatalog
{
    /// <summary>NAudio's device number for the Windows default recording device.</summary>
    public const int DefaultDevice = -1;

    public static IReadOnlyList<string> GetNames()
    {
        var names = new List<string>();
        for (var device = 0; device < WaveIn.DeviceCount; device++)
        {
            names.Add(WaveIn.GetCapabilities(device).ProductName);
        }

        return names;
    }

    /// <summary>
    /// Finds the device number for a saved microphone name. Empty means the Windows default;
    /// a name that is not connected also falls back to the default, with <paramref name="found"/> false.
    /// </summary>
    public static int Resolve(IReadOnlyList<string> connectedNames, string? selectedName, out bool found)
    {
        found = true;
        if (string.IsNullOrWhiteSpace(selectedName))
        {
            return DefaultDevice;
        }

        for (var device = 0; device < connectedNames.Count; device++)
        {
            if (string.Equals(connectedNames[device], selectedName, StringComparison.OrdinalIgnoreCase))
            {
                return device;
            }
        }

        found = false;
        return DefaultDevice;
    }
}
