using System.Text.Json;
using System.Text.Json.Serialization;

namespace Noxxaz.Core;

public enum EnemyKind { Turret, Rocket, Drone, Fighter, FuelTank, Mine, Dish }

public sealed record Spawn(float Z, EnemyKind Kind, float X, float Y = 0);

/// <summary>A wall across the corridor with one rectangular opening.</summary>
public sealed record Barrier(float Z, float GapX, float GapWidth, float GapBottom, float GapTop)
{
    public const float Height = 6.5f;
    public const float Thickness = 1f;

    public bool Blocks(float x, float y, float halfWidth, float halfHeight) =>
        y - halfHeight < Height
        && (x - halfWidth < GapX - GapWidth / 2 || x + halfWidth > GapX + GapWidth / 2
            || y - halfHeight < GapBottom || y + halfHeight > GapTop);
}

public sealed record BossData(string Name, string Model, int Health, float FireInterval, int Volley);

public sealed record Line(string Speaker, string Text);

public sealed record StageData(
    int Number,
    string Title,
    string Theme,
    float Length,
    float ScrollSpeed,
    bool Walled,
    BossData Boss,
    IReadOnlyList<Line> Intro,
    IReadOnlyList<Barrier> Barriers,
    IReadOnlyList<Spawn> Spawns)
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() },
    };

    public static StageData Load(string path) =>
        JsonSerializer.Deserialize<StageData>(File.ReadAllText(path), Options)
        ?? throw new InvalidDataException($"Stage file {path} is empty.");
}
