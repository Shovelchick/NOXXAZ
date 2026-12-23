using System.Numerics;

namespace Noxxaz.Core;

public readonly record struct ShotFired(Vector3 At, bool Hostile);
public readonly record struct Explosion(Vector3 At, float Size);
public readonly record struct MissileLaunched(Vector3 At);
public readonly record struct BombDropped(Vector3 At);
public readonly record struct BombDetonated(Vector3 At);
public readonly record struct PlayerHit(Vector3 At);
public readonly record struct PlayerDied(Vector3 At);
public readonly record struct FuelCollected(float Fuel);
public readonly record struct FuelLow(float Fuel);
public readonly record struct RocketLaunched(Vector3 At);
public readonly record struct BarrierAhead(bool Climb);
public readonly record struct BossArrived(string Name);
public readonly record struct BossWounded(string Name);
public readonly record struct BossDestroyed(string Name);
public readonly record struct StageCleared(int Stage);

/// <summary>Everything the simulation reports to presentation code during one step.</summary>
public union GameEvent(
    ShotFired, Explosion, PlayerHit, PlayerDied, FuelCollected, FuelLow,
    RocketLaunched, BarrierAhead, BossArrived, BossDestroyed, StageCleared,
    MissileLaunched, BombDropped, BombDetonated, BossWounded);
