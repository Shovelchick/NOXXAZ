using System.Numerics;

namespace Noxxaz.Core;

/// <summary>Flies openings and attacks targets; drives the attract mode and the level tests.</summary>
public static class Autopilot
{
    public static PlayerInput Drive(World world)
    {
        var player = world.Player;
        var target = new Vector2(0, 3);

        var enemy = world.Enemies
            .Where(e => e.Position.Z > player.Z + 3 && e.Position.Z < player.Z + 22 && e.Position.Y < 6)
            .OrderByDescending(e => e.Kind == EnemyKind.FuelTank && world.Fuel < 80)
            .ThenBy(e => e.Position.Z)
            .FirstOrDefault();
        if (world.Boss is { } boss) target = new(boss.Position.X, boss.Position.Y);
        if (enemy is not null) target = new(enemy.Position.X, enemy.Position.Y);

        // A wall close ahead overrides any target.
        var wall = world.Stage.Barriers.FirstOrDefault(b => b.Z + 1.3f > player.Z);
        if (wall is not null && wall.Z - player.Z < 15)
        {
            target = new(wall.GapX, (wall.GapBottom + wall.GapTop) / 2);
        }

        var strafe = Math.Clamp((player.X - target.X) * 3, -1, 1);
        var climb = Math.Clamp((target.Y - player.Y) * 3, -1, 1);
        return new PlayerInput(strafe, climb, true);
    }
}
