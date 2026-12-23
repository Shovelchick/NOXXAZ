using System.Text.Json;
using Noxxaz.Rendering;

namespace Noxxaz;

public sealed class SaveData
{
    private static readonly string AppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    private static readonly string FilePath = Path.Combine(AppData, "NOXXAZ", "save.json");
    /// <summary>Where the game saved under its old name; read until there is a save at <see cref="FilePath"/>.</summary>
    private static readonly string OldFilePath = Path.Combine(AppData, "NOZZAZ", "save.json");

    public int HighScore { get; set; }
    public bool InvertClimb { get; set; }
    /// <summary>Written before there were display modes; read only when <see cref="Display"/> is missing.</summary>
    public bool FlatGraphics { get; set; }
    public DisplayMode? Display { get; set; }
    public bool AimLine { get; set; }
    public int Ship { get; set; }
    public int MusicVolume { get; set; } = 10;
    public int EffectsVolume { get; set; } = 10;
    public int VoiceVolume { get; set; } = 10;
    public bool Fullscreen { get; set; }
    public bool ScreenShake { get; set; } = true;
    public bool Captions { get; set; } = true;

    public static SaveData Load()
    {
        try
        {
            return JsonSerializer.Deserialize<SaveData>(File.ReadAllText(File.Exists(FilePath) ? FilePath : OldFilePath)) ?? new();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            return new();
        }
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"Could not save: {e.Message}");
        }
    }
}
