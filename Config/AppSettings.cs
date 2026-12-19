using System.Text.Json.Serialization;
using WindowsPtt.Interop;

namespace WindowsPtt.Config;

public sealed class AppSettings
{
    public const string LegacyWhisperExecutablePath = @"C:\whisper.cpp\build\bin\Release\whisper-cli.exe";

    public string WhisperExecutablePath { get; set; } = WhisperRuntimeCatalog.GetDefaultExecutablePath();

    public string SelectedModel { get; set; } = WhisperModelCatalog.DefaultModel;

    public string WhisperModelPath { get; set; } = WhisperModelCatalog.GetDefaultPath(WhisperModelCatalog.DefaultModel);

    public bool AutoDownloadModel { get; set; } = true;

    /// <summary>Keep whisper-server running with the model in memory so clips skip the model load.</summary>
    public bool KeepModelLoaded { get; set; } = true;

    public string WhisperArgumentsTemplate { get; set; } =
        "-m \"{model}\" -f \"{input}\" -otxt -of \"{output_base}\" -t {threads} -np";

    public int ThreadCount { get; set; } = Math.Clamp(Environment.ProcessorCount - 2, 2, 16);

    public string Hotkey { get; set; } = "RControlKey";

    /// <summary>Recording device name as Windows reports it; empty uses the Windows default microphone.</summary>
    public string MicrophoneName { get; set; } = string.Empty;

    public int SampleRate { get; set; } = 16000;

    public int Channels { get; set; } = 1;

    /// <summary>Transcribe while recording to show a running preview in the on-screen overlay.</summary>
    public bool LivePreview { get; set; } = true;

    /// <summary>Corrections applied to every transcript before it is pasted.</summary>
    public List<DictionaryEntry> Dictionary { get; set; } = new();

    [JsonIgnore]
    public HotkeyGesture ParsedHotkey => HotkeyGesture.Parse(Hotkey);

    public AppSettings Clone()
    {
        return new AppSettings
        {
            WhisperExecutablePath = WhisperExecutablePath,
            SelectedModel = SelectedModel,
            WhisperModelPath = WhisperModelPath,
            AutoDownloadModel = AutoDownloadModel,
            KeepModelLoaded = KeepModelLoaded,
            WhisperArgumentsTemplate = WhisperArgumentsTemplate,
            ThreadCount = ThreadCount,
            Hotkey = Hotkey,
            MicrophoneName = MicrophoneName,
            SampleRate = SampleRate,
            Channels = Channels,
            LivePreview = LivePreview,
            Dictionary = Dictionary.Select(entry => new DictionaryEntry { Heard = entry.Heard, Replacement = entry.Replacement }).ToList()
        };
    }
}

public sealed class DictionaryEntry
{
    public string Heard { get; set; } = string.Empty;

    public string Replacement { get; set; } = string.Empty;
}
