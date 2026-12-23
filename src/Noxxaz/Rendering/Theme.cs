using Microsoft.Xna.Framework;

namespace Noxxaz.Rendering;

/// <param name="Floor">Photo texture stem in Content/Textures, used for the ground when present.</param>
public sealed record Theme(Color Sky, Color Haze, Color FloorTint, Color WallTint, Color Trim, Vector3 Sun, string? Floor, string Wall)
{
    public static Theme For(string name) => name switch
    {
        "canyon" => new(new(38, 14, 10), new(150, 70, 36), new(132, 92, 76), new(160, 116, 96), new(255, 140, 50), new(1.0f, 0.82f, 0.62f), "canyon_floor", "rock"),
        "ice" => new(new(8, 20, 40), new(90, 140, 185), new(180, 208, 232), new(130, 170, 205), new(120, 240, 255), new(0.82f, 0.92f, 1.0f), "ice_floor", "metal_panels"),
        "space" => new(new(4, 4, 14), new(20, 14, 44), new(80, 80, 120), new(130, 110, 180), new(200, 90, 255), new(0.95f, 0.9f, 1.0f), null, "rock"),
        "core" => new(new(14, 3, 14), new(70, 12, 56), new(116, 76, 116), new(130, 90, 140), new(255, 50, 120), new(1.0f, 0.78f, 0.9f), "core_floor", "metal_worn"),
        _ => new(new(6, 10, 22), new(34, 52, 82), new(130, 144, 166), new(140, 150, 172), new(60, 200, 255), new(0.95f, 0.95f, 1.0f), "dock_floor", "metal_panels"),
    };
}
