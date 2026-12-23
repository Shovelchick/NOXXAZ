using System.Numerics;

namespace Noxxaz.Core;

/// <summary>
/// The fixed isometric view, shared by the renderer and by the rules that depend on what is visible.
/// </summary>
public static class View
{
    public const float Width = 31;
    public const float Height = Width * 9 / 16;

    public static readonly Vector3 CameraDirection = Vector3.Normalize(new(-1, 0.85f, -1));
    private static readonly Vector3 Right = Vector3.Normalize(Vector3.Cross(-CameraDirection, Vector3.UnitY));
    private static readonly Vector3 Up = Vector3.Cross(Right, -CameraDirection);

    public static Vector3 Focus(Vector3 player) => new(player.X * 0.25f, 2, player.Z + 8);

    public static bool Contains(Vector3 point, Vector3 player)
    {
        var d = point - Focus(player);
        return MathF.Abs(Vector3.Dot(d, Right)) <= Width / 2 && MathF.Abs(Vector3.Dot(d, Up)) <= Height / 2;
    }
}
