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

    public string WhisperArgumentsTemplate { get; set; } =
        "-m \"{model}\" -f \"{input}\" -otxt -of \"{output_base}\" -t {threads} -np";

    public int ThreadCount { get; set; } = Math.Clamp(Environment.ProcessorCount - 2, 2, 16);

    public string Hotkey { get; set; } = "RControlKey";

    public int SampleRate { get; set; } = 16000;

    public int Channels { get; set; } = 1;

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
            WhisperArgumentsTemplate = WhisperArgumentsTemplate,
            ThreadCount = ThreadCount,
            Hotkey = Hotkey,
            SampleRate = SampleRate,
            Channels = Channels
        };
    }
}
