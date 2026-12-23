using System.Numerics;

namespace Noxxaz.Core;

/// <param name="Missile">True only on the step the missile button goes down.</param>
/// <param name="Bomb">True only on the step the bomb button goes down.</param>
public readonly record struct PlayerInput(float Strafe, float Climb, bool Fire, bool Missile = false, bool Bomb = false);

/// <summary>
/// Deterministic simulation of one stage. World axes: +Z is the direction of travel,
/// +Y is altitude and +X is the pilot's left.
/// </summary>
public sealed class World
{
    public const float HalfWidth = 8f;
    public const float MinAltitude = 0.5f;
    public const float MaxAltitude = 6f;
    public const float StrafeSpeed = 9f;
    public const float ClimbSpeed = 5f;
    public const float ShotSpeed = 34f;
    public const float FuelDrain = 1.5f;
    public const float FuelPerTank = 16f;
    public const float MissileSpeed = 30f;
    public const int MissileBossDamage = 5;
    public const int BombBossDamage = 15;
    public static readonly Vector3 PlayerHalfSize = new(0.55f, 0.28f, 0.7f);

    private readonly Random _random;
    private readonly List<GameEvent> _events = [];
    private int _nextSpawn;
    private int _nextWarning;
    private float _fireCooldown;
    private float _fuelWarning;
    private float _clearTimer = -1;
    private float _respawnedAt;

    public World(StageData stage, int lives, int score, int seed = 1, ShipSpec? ship = null)
    {
        Ship = ship ?? ShipSpec.Kestrel;
        Shields = Ship.Shields;
        Fuel = Ship.MaxFuel;
        Stage = stage;
        Lives = lives;
        Score = score;
        _random = new Random(seed);
    }

    public StageData Stage { get; }
    public ShipSpec Ship { get; }
    public List<Missile> Missiles { get; } = [];
    public Bomb? Bomb { get; private set; }

    /// <summary>Seconds until the missile can be launched again.</summary>
    public float MissileCooldown { get; private set; }

    /// <summary>Seconds until the bomb can be dropped again.</summary>
    public float BombCooldown { get; private set; }
    public List<Enemy> Enemies { get; } = [];
    public List<Shot> Shots { get; } = [];
    public Boss? Boss { get; private set; }
    public Vector3 Player = new(0, 3, 0);
    public float Bank { get; private set; }
    public float Pitch { get; private set; }
    public float Fuel { get; private set; }
    public int Shields { get; private set; }
    public int Lives { get; private set; }
    public int Score { get; private set; }
    public float Time { get; private set; }
    public float Invulnerable { get; private set; } = 2;
    public float RespawnTimer { get; private set; }
    public bool IsOver => Lives <= 0 && RespawnTimer <= 0;
    public bool IsComplete => _clearTimer == 0;
    public bool Alive => RespawnTimer <= 0 && Lives > 0;
    public bool BossPhase => Player.Z >= Stage.Length;

    /// <summary>Advances the world and returns the events raised during this step.</summary>
    public IReadOnlyList<GameEvent> Step(float dt, PlayerInput input)
    {
        _events.Clear();
        Time += dt;
        Invulnerable = MathF.Max(0, Invulnerable - dt);
        MissileCooldown = MathF.Max(0, MissileCooldown - dt);
        BombCooldown = MathF.Max(0, BombCooldown - dt);

        if (RespawnTimer > 0)
        {
            RespawnTimer -= dt;
            if (RespawnTimer <= 0 && Lives > 0) Respawn();
        }
        else if (Lives > 0)
        {
            StepPlayer(dt, input);
        }

        SpawnAhead();
        WarnOfBarriers();
        StepEnemies(dt);
        StepBoss(dt);
        StepShots(dt);
        StepMissiles(dt);
        StepBomb(dt);

        Enemies.RemoveAll(e => e.Dead || e.Position.Z < Player.Z - 20);
        Shots.RemoveAll(s => s.Dead);
        Missiles.RemoveAll(m => m.Dead);

        if (_clearTimer > 0)
        {
            _clearTimer = MathF.Max(0, _clearTimer - dt);
        }

        return _events;
    }

    private void StepPlayer(float dt, PlayerInput input)
    {
        var strafe = Math.Clamp(input.Strafe, -1, 1);
        var climb = Math.Clamp(input.Climb, -1, 1);
        var previousZ = Player.Z;

        // Screen-right is world -X.
        Player.X = Math.Clamp(Player.X - strafe * StrafeSpeed * Ship.Handling * dt, -HalfWidth, HalfWidth);
        Player.Y = Math.Clamp(Player.Y + climb * ClimbSpeed * Ship.Handling * dt, MinAltitude, MaxAltitude);
        // The ship keeps flying during the boss fight; the boss keeps pace with it.
        Player.Z += Stage.ScrollSpeed * dt;

        Bank += (strafe - Bank) * MathF.Min(1, dt * Ship.Response);
        Pitch += (climb - Pitch) * MathF.Min(1, dt * Ship.Response);

        Fuel -= FuelDrain * dt;
        _fuelWarning -= dt;
        if (Fuel < 25 && _fuelWarning <= 0)
        {
            _fuelWarning = 9;
            _events.Add(new FuelLow(Fuel));
        }

        if (Fuel <= 0)
        {
            Kill();
            return;
        }

        _fireCooldown -= dt;
        if (input.Fire && _fireCooldown <= 0)
        {
            _fireCooldown = 0.16f;
            Shots.Add(new Shot
            {
                Position = Player + new Vector3(0, 0, 0.9f),
                Velocity = new(0, 0, ShotSpeed),
                Life = 0.9f,
            });
            _events.Add(new ShotFired(Player, false));
        }

        // Without a target the missile stays on the rail, so no cooldown is wasted.
        if (input.Missile && MissileCooldown <= 0 && NearestTarget(Player) is not null)
        {
            MissileCooldown = Ship.MissileCooldown;
            Missiles.Add(new Missile
            {
                Position = Player + new Vector3(0, -0.15f, Ship.Nose),
                Velocity = new(0, 6, Stage.ScrollSpeed + 10),
            });
            _events.Add(new MissileLaunched(Player));
        }

        if (input.Bomb && BombCooldown <= 0 && Bomb is null)
        {
            BombCooldown = Ship.BombCooldown;
            Bomb = new Bomb { Position = Player, Velocity = new(0, 0, Stage.ScrollSpeed + 6) };
            _events.Add(new BombDropped(Player));
        }

        foreach (var barrier in Stage.Barriers)
        {
            var near = barrier.Z - Barrier.Thickness / 2 - PlayerHalfSize.Z;
            var far = barrier.Z + Barrier.Thickness / 2 + PlayerHalfSize.Z;
            if (Player.Z >= near && previousZ <= far
                && barrier.Blocks(Player.X, Player.Y, PlayerHalfSize.X, PlayerHalfSize.Y))
            {
                Kill();
                return;
            }
        }
    }

    private void SpawnAhead()
    {
        while (_nextSpawn < Stage.Spawns.Count && Stage.Spawns[_nextSpawn].Z < Player.Z + 32)
        {
            var spawn = Stage.Spawns[_nextSpawn++];
            var y = spawn.Kind switch
            {
                EnemyKind.Turret => 0.6f,
                EnemyKind.Rocket => 0.9f,
                EnemyKind.FuelTank => 0.7f,
                EnemyKind.Dish => 1.0f,
                _ => spawn.Y,
            };
            Enemies.Add(new Enemy
            {
                Kind = spawn.Kind,
                Position = new(spawn.X, y, spawn.Z),
                Health = spawn.Kind is EnemyKind.Fighter or EnemyKind.Dish ? 2 : 1,
                Timer = 0.6f + (float)_random.NextDouble(),
            });
        }

        if (BossPhase && Boss is null && _clearTimer < 0)
        {
            Boss = new Boss
            {
                Data = Stage.Boss,
                Health = Stage.Boss.Health,
                Position = new(0, 3, Player.Z + 30),
                FireTimer = 2.5f,
            };
            _events.Add(new BossArrived(Stage.Boss.Name));
        }
    }

    private void WarnOfBarriers()
    {
        if (_nextWarning < Stage.Barriers.Count && Stage.Barriers[_nextWarning].Z < Player.Z + 22)
        {
            var barrier = Stage.Barriers[_nextWarning++];
            var centre = (barrier.GapBottom + barrier.GapTop) / 2;
            _events.Add(new BarrierAhead(centre > Player.Y));
        }
    }

    private void StepEnemies(float dt)
    {
        foreach (var enemy in Enemies)
        {
            var ahead = enemy.Position.Z - Player.Z;
            enemy.Timer -= enemy.Kind is EnemyKind.Turret or EnemyKind.Fighter ? dt : 0;
            if (enemy.Kind == EnemyKind.Turret && enemy.Timer <= 0 && ahead is > 7 and < 24 && Alive)
            {
                enemy.Timer = 2.6f - 0.2f * Stage.Number;
                FireAtPlayer(enemy.Position + new Vector3(0, 0.5f, 0), 12 + Stage.Number);
            }
            else if (enemy.Kind == EnemyKind.Fighter && enemy.Timer <= 0 && ahead is > 9 and < 22 && Alive)
            {
                enemy.Timer = 2.2f;
                FireAtPlayer(enemy.Position, 16);
            }

            var at = enemy.Position;
            if (Move(enemy, Player, dt)) _events.Add(new RocketLaunched(at));

            if (!enemy.Dead && Alive && Overlaps(enemy.Position, enemy.HalfSize, Player, PlayerHalfSize))
            {
                enemy.Dead = true;
                _events.Add(new Explosion(enemy.Position, 1.2f));
                Damage();
            }
        }
    }

    /// <summary>Moves one enemy by one step. True when a rocket lifts off during it.</summary>
    private bool Move(Enemy enemy, Vector3 player, float dt)
    {
        var lifted = false;
        enemy.Age += dt;
        var ahead = enemy.Position.Z - player.Z;
        switch (enemy.Kind)
        {
            case EnemyKind.Rocket:
                if (!enemy.Launched && ahead < 11 + 2 * Stage.Number % 5) enemy.Launched = lifted = true;
                if (enemy.Launched)
                {
                    enemy.Velocity.Y += 5 * dt;
                    if (enemy.Position.Y > 9) enemy.Dead = true;
                }
                break;
            case EnemyKind.Drone:
                enemy.Velocity = new(MathF.Sin(enemy.Age * 2.2f) * 2.5f, 0, -2);
                break;
            case EnemyKind.Fighter:
                var steer = new Vector2(player.X - enemy.Position.X, player.Y - enemy.Position.Y);
                var track = ahead > 8 ? 1.6f : 0;
                enemy.Velocity = new(Math.Clamp(steer.X, -1, 1) * track, Math.Clamp(steer.Y, -1, 1) * track, -5);
                break;
        }

        enemy.Position += enemy.Velocity * dt;
        return lifted;
    }

    /// <summary>
    /// True when holding the present course would fly the ship into a wall or an enemy
    /// (fuel tanks included) before it has travelled <paramref name="distance"/> units.
    /// </summary>
    public bool CollisionAhead(float distance)
    {
        if (!Alive) return false;

        var end = Player.Z + distance;
        foreach (var barrier in Stage.Barriers)
        {
            var reach = Barrier.Thickness / 2 + PlayerHalfSize.Z;
            if (barrier.Z + reach >= Player.Z && barrier.Z - reach <= end
                && barrier.Blocks(Player.X, Player.Y, PlayerHalfSize.X, PlayerHalfSize.Y))
            {
                return true;
            }
        }

        const float dt = 1f / 60;
        foreach (var enemy in Enemies)
        {
            if (enemy.Dead) continue;
            var ghost = enemy.Copy();
            for (var ship = Player; ship.Z <= end && !ghost.Dead;)
            {
                ship.Z += Stage.ScrollSpeed * dt;
                Move(ghost, ship, dt);
                if (Overlaps(ghost.Position, ghost.HalfSize, ship, PlayerHalfSize)) return true;
                if (ghost.Position.Z < ship.Z - 3) break;
            }
        }
        return false;
    }

    private void StepBoss(float dt)
    {
        if (Boss is not { } boss) return;

        boss.Age += dt;
        boss.HitFlash = MathF.Max(0, boss.HitFlash - dt);
        var hold = MathF.Max(13, 30 - boss.Age * 9);
        boss.Position = new(
            MathF.Sin(boss.Age * 0.7f) * 5f,
            3f + MathF.Sin(boss.Age * 1.1f) * 2f,
            Player.Z + hold);

        boss.FireTimer -= dt;
        if (boss.FireTimer <= 0 && Alive)
        {
            boss.FireTimer = boss.Data.FireInterval;
            for (var i = 0; i < boss.Data.Volley; i++)
            {
                var spread = (i - (boss.Data.Volley - 1) / 2f) * 2.2f;
                FireAtPlayer(boss.Position + new Vector3(spread * 0.6f, -0.3f, -1.5f), 13, spread);
            }
        }

        // Fuel drifts in during a long fight so that the boss cannot be lost to the gauge alone.
        if (Fuel < 40 && !Enemies.Any(e => e.Kind == EnemyKind.FuelTank && e.Position.Z > Player.Z))
        {
            var x = (float)(_random.NextDouble() * 10 - 5);
            Enemies.Add(new Enemy { Kind = EnemyKind.FuelTank, Position = new(x, 0.7f, Player.Z + 22), Health = 1 });
        }
    }

    private void FireAtPlayer(Vector3 from, float speed, float spreadX = 0)
    {
        // Lead the target: the player closes in at scroll speed while the shot travels.
        var distance = Vector3.Distance(from, Player);
        var lead = distance / (speed + Stage.ScrollSpeed);
        var target = Player + new Vector3(spreadX, 0, Stage.ScrollSpeed * lead);
        Shots.Add(new Shot
        {
            Position = from,
            Velocity = Vector3.Normalize(target - from) * speed,
            Life = 3,
            Hostile = true,
        });
        _events.Add(new ShotFired(from, true));
    }

    private void StepShots(float dt)
    {
        foreach (var shot in Shots)
        {
            var from = shot.Position;
            shot.Position += shot.Velocity * dt;
            shot.Life -= dt;
            if (shot.Life <= 0 || shot.Position.Y < 0)
            {
                shot.Dead = true;
                continue;
            }

            if (HitsBarrier(from, shot.Position))
            {
                shot.Dead = true;
                _events.Add(new Explosion(shot.Position, 0.25f));
                continue;
            }

            if (shot.Hostile)
            {
                if (Alive && Overlaps(shot.Position, new(0.15f), Player, PlayerHalfSize))
                {
                    shot.Dead = true;
                    Damage();
                }
                continue;
            }

            // Sweep the fast shot along its path so it cannot tunnel through a target.
            var half = new Vector3(0.2f, 0.25f, MathF.Abs(shot.Position.Z - from.Z) / 2 + 0.2f);
            var mid = (from + shot.Position) / 2;
            foreach (var enemy in Enemies)
            {
                if (enemy.Dead || !Overlaps(mid, half, enemy.Position, enemy.HalfSize)) continue;
                shot.Dead = true;
                if (--enemy.Health <= 0) Destroy(enemy);
                break;
            }

            if (!shot.Dead && Boss is { } boss && Overlaps(mid, half, boss.Position, Boss.HalfSize))
            {
                shot.Dead = true;
                HitBoss(boss);
            }
        }
    }

    private bool HitsBarrier(Vector3 from, Vector3 to)
    {
        foreach (var barrier in Stage.Barriers)
        {
            if (MathF.Min(from.Z, to.Z) <= barrier.Z && MathF.Max(from.Z, to.Z) >= barrier.Z
                && barrier.Blocks(to.X, to.Y, 0.1f, 0.1f))
            {
                return true;
            }
        }
        return false;
    }

    private void Destroy(Enemy enemy)
    {
        enemy.Dead = true;
        Score += enemy.Score;
        _events.Add(new Explosion(enemy.Position, enemy.Kind == EnemyKind.FuelTank ? 1.8f : 1.2f));
        if (enemy.Kind == EnemyKind.FuelTank)
        {
            Fuel = MathF.Min(Ship.MaxFuel, Fuel + FuelPerTank);
            _events.Add(new FuelCollected(Fuel));
        }
    }

    /// <summary>The closest enemy on screen that is not behind the ship, the boss included.</summary>
    private Target? NearestTarget(Vector3 from)
    {
        Target? best = null;
        var bestDistance = float.MaxValue;
        foreach (var enemy in Enemies)
        {
            if (!IsHostile(enemy) || enemy.Position.Z < Player.Z - 1) continue;
            Consider(new(enemy, enemy.Position, enemy.HalfSize));
        }
        if (Boss is { } boss) Consider(new(null, boss.Position, Boss.HalfSize));
        return best;

        void Consider(Target target)
        {
            var distance = Vector3.DistanceSquared(from, target.Position);
            if (distance >= bestDistance || !View.Contains(target.Position, Player)) return;
            best = target;
            bestDistance = distance;
        }
    }

    // Fuel tanks are pickups, not enemies: weapons that choose their own targets leave them alone.
    private static bool IsHostile(Enemy enemy) => !enemy.Dead && enemy.Kind != EnemyKind.FuelTank;

    private void StepMissiles(float dt)
    {
        foreach (var missile in Missiles)
        {
            missile.Age += dt;
            var target = NearestTarget(missile.Position);

            // Stay locked on the first choice for as long as it lives.
            if (missile.Locked is { } locked && IsHostile(locked)) target = new(locked, locked.Position, locked.HalfSize);
            else if (missile.LockedBoss && Boss is { } b) target = new(null, b.Position, Boss.HalfSize);
            else if (target is { } fresh)
            {
                missile.Locked = fresh.Enemy;
                missile.LockedBoss = fresh.Enemy is null;
            }

            if (target is { } aim)
            {
                var desired = Vector3.Normalize(aim.Position - missile.Position) * MissileSpeed;
                missile.Velocity = Vector3.Lerp(missile.Velocity, desired, MathF.Min(1, dt * (3 + missile.Age * 30)));
            }

            var from = missile.Position;
            missile.Position += missile.Velocity * dt;

            if (target is { } hit)
            {
                var half = Vector3.Abs(missile.Position - from) / 2 + new Vector3(0.3f);
                if (Overlaps((from + missile.Position) / 2, half, hit.Position, hit.HalfSize))
                {
                    missile.Dead = true;
                    _events.Add(new Explosion(missile.Position, 0.8f));
                    if (hit.Enemy is { } enemy) Destroy(enemy);
                    else if (Boss is { } boss) HitBoss(boss, MissileBossDamage);
                    continue;
                }
            }

            if (missile.Age > 3 || missile.Position.Y < 0) missile.Dead = true;
        }
    }

    private void StepBomb(float dt)
    {
        if (Bomb is not { } bomb) return;

        bomb.Age += dt;
        bomb.Velocity.Y -= 25 * dt;
        bomb.Position += bomb.Velocity * dt;
        if (bomb.Position.Y > 0.2f && bomb.Age < 0.7f) return;

        Bomb = null;
        _events.Add(new BombDetonated(bomb.Position));
        foreach (var enemy in Enemies)
        {
            if (IsHostile(enemy) && View.Contains(enemy.Position, Player)) Destroy(enemy);
        }
        foreach (var shot in Shots) shot.Dead |= shot.Hostile;
        if (Boss is { } boss && View.Contains(boss.Position, Player)) HitBoss(boss, BombBossDamage);
    }

    private void HitBoss(Boss boss, int damage = 1)
    {
        boss.HitFlash = 0.08f;
        damage = Math.Min(damage, boss.Health);
        Score += 50 * damage;
        var half = boss.Data.Health / 2;
        var wasAbove = boss.Health > half;
        boss.Health -= damage;
        if (boss.Health > 0)
        {
            if (wasAbove && boss.Health <= half) _events.Add(new BossWounded(boss.Data.Name));
            return;
        }

        Score += 5000;
        _events.Add(new Explosion(boss.Position, 4));
        _events.Add(new BossDestroyed(boss.Data.Name));
        _events.Add(new StageCleared(Stage.Number));
        foreach (var s in Shots) s.Dead |= s.Hostile;
        Boss = null;
        _clearTimer = 4;
        Invulnerable = 10;
    }

    private void Damage()
    {
        if (Invulnerable > 0) return;
        _events.Add(new PlayerHit(Player));
        Invulnerable = 1.2f;
        if (--Shields <= 0) Kill();
    }

    private void Kill()
    {
        // Barriers and an empty tank ignore the post-hit grace period, but not the respawn one.
        if (RespawnTimer > 0 || _clearTimer >= 0) return;
        if (Invulnerable > 0 && Fuel > 0 && Time < _respawnedAt + 2) return;
        Lives--;
        RespawnTimer = 2.2f;
        _events.Add(new Explosion(Player, 2));
        _events.Add(new PlayerDied(Player));
    }

    private void Respawn()
    {
        _respawnedAt = Time;
        Shields = Ship.Shields;
        Fuel = MathF.Max(Fuel, Ship.MaxFuel * 0.7f);
        Invulnerable = 2.5f;
        Player = new(0, 3, Player.Z);
        Shots.RemoveAll(s => s.Hostile);

        // Start in the next opening rather than inside or just short of a wall.
        foreach (var barrier in Stage.Barriers)
        {
            if (barrier.Z + 1.5f > Player.Z && barrier.Z - Player.Z < 10)
            {
                Player.X = barrier.GapX;
                Player.Y = Math.Clamp((barrier.GapBottom + barrier.GapTop) / 2, MinAltitude, MaxAltitude);
            }
        }
    }

    public static bool Overlaps(Vector3 a, Vector3 aHalf, Vector3 b, Vector3 bHalf)
    {
        var d = Vector3.Abs(a - b);
        var s = aHalf + bHalf;
        return d.X <= s.X && d.Y <= s.Y && d.Z <= s.Z;
    }
}
