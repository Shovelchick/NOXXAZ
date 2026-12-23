using System.Numerics;

namespace Noxxaz.Core;

public sealed class Enemy
{
    public required EnemyKind Kind { get; init; }
    public Vector3 Position;
    public Vector3 Velocity;
    public int Health;
    public float Timer;
    public float Age;
    public bool Launched;
    public bool Dead;

    public Enemy Copy() => (Enemy)MemberwiseClone();

    public Vector3 HalfSize => Kind switch
    {
        EnemyKind.Turret => new(0.8f, 0.6f, 0.8f),
        EnemyKind.Rocket => new(0.4f, 0.9f, 0.4f),
        EnemyKind.Drone => new(0.7f, 0.45f, 0.7f),
        EnemyKind.Fighter => new(0.9f, 0.45f, 0.9f),
        EnemyKind.FuelTank => new(0.9f, 0.7f, 0.9f),
        EnemyKind.Mine => new(0.5f, 0.5f, 0.5f),
        _ => new(0.8f, 1.0f, 0.8f),
    };

    public int Score => Kind switch
    {
        EnemyKind.Turret => 200,
        EnemyKind.Rocket => 150,
        EnemyKind.Drone => 100,
        EnemyKind.Fighter => 250,
        EnemyKind.FuelTank => 300,
        EnemyKind.Mine => 100,
        _ => 500,
    };
}

public sealed class Shot
{
    public Vector3 Position;
    public Vector3 Velocity;
    public float Life;
    public bool Hostile;
    public bool Dead;
}

public sealed class Missile
{
    public Vector3 Position;
    public Vector3 Velocity;
    public float Age;
    public Enemy? Locked;
    public bool LockedBoss;
    public bool Dead;
}

public sealed class Bomb
{
    public Vector3 Position;
    public Vector3 Velocity;
    public float Age;
}

/// <summary>Something a missile can home on. <paramref name="Enemy"/> is null for the boss.</summary>
public readonly record struct Target(Enemy? Enemy, Vector3 Position, Vector3 HalfSize);

public sealed class Boss
{
    public required BossData Data { get; init; }
    public Vector3 Position;
    public int Health;
    public float Age;
    public float FireTimer;
    public float HitFlash;
    public static readonly Vector3 HalfSize = new(2.2f, 1.1f, 1.4f);
}
