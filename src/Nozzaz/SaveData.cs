using System.Text.Json;

namespace Nozzaz;

public sealed class SaveData
{
    private static readonly string FilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NOZZAZ", "save.json");

    public int HighScore { get; set; }
    public bool InvertClimb { get; set; }
    public bool FlatGraphics { get; set; }
    public bool AimLine { get; set; }
    public int Ship { get; set; }

    public static SaveData Load()
    {
        try
        {
            return JsonSerializer.Deserialize<SaveData>(File.ReadAllText(FilePath)) ?? new();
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
