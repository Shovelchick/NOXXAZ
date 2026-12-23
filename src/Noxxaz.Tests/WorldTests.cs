using System.Numerics;
using Noxxaz.Core;
using Xunit;
using Barrier = Noxxaz.Core.Barrier;

namespace Noxxaz.Tests;

public class WorldTests
{
    private const float Dt = 1f / 60;

    private static StageData Load(int number) =>
        StageData.Load(Path.Combine(AppContext.BaseDirectory, "Stages", $"stage{number}.json"));

    private static StageData Empty(params Barrier[] barriers) => Load(1) with { Barriers = barriers, Spawns = [] };

    public static TheoryData<int, int> StagesAndShips()
    {
        var data = new TheoryData<int, int>();
        for (var stage = 1; stage <= 5; stage++)
        for (var ship = 0; ship < ShipSpec.All.Count; ship++)
            data.Add(stage, ship);
        return data;
    }

    [Theory, MemberData(nameof(StagesAndShips))]
    public void AutopilotCanFinishEveryStage(int number, int ship)
    {
        var world = new World(Load(number), lives: 3, score: 0, ship: ShipSpec.All[ship]);
        var deaths = 0;
        var cleared = false;
        for (var i = 0; i < 60 * 300 && !world.IsOver && !world.IsComplete; i++)
        {
            foreach (var e in world.Step(Dt, Autopilot.Drive(world)))
            {
                if (e is PlayerDied) deaths++;
                if (e is StageCleared) cleared = true;
            }
        }

        Assert.True(cleared, $"z={world.Player.Z:F0} fuel={world.Fuel:F0} deaths={deaths} boss={world.Boss?.Health}");
    }

    [Fact]
    public void AWallInTheWayIsForeseenButAnOpeningIsNot()
    {
        Assert.True(new World(Empty(new Barrier(20, 0, 4, 4, 6)), 3, 0).CollisionAhead(25));
        Assert.False(new World(Empty(new Barrier(20, 0, 4, 2, 4)), 3, 0).CollisionAhead(25));
        Assert.False(new World(Empty(new Barrier(40, 0, 4, 4, 6)), 3, 0).CollisionAhead(25));
    }

    [Theory]
    [InlineData(EnemyKind.Mine, 0, 3, true)]
    [InlineData(EnemyKind.Mine, 5, 3, false)]
    [InlineData(EnemyKind.Fighter, 0.5f, 3, true)]
    [InlineData(EnemyKind.Turret, 0, 3, false)]
    public void TheCollisionForecastMatchesWhatHappens(EnemyKind kind, float x, float y, bool expected)
    {
        var world = new World(Empty() with { Spawns = [new Spawn(20, kind, x, y)] }, 3, 0);
        world.Step(Dt, default);
        var forecast = world.CollisionAhead(25);

        var crashed = false;
        for (var i = 0; i < 60 * 4; i++)
        {
            foreach (var e in world.Step(Dt, default))
                if (e is Explosion) crashed = true;
        }

        Assert.Equal(expected, forecast);
        Assert.Equal(expected, crashed);
    }

    [Fact]
    public void FlyingIntoAWallCostsALife()
    {
        var world = new World(Empty(new Barrier(20, 0, 4, 4, 6)), 3, 0);
        for (var i = 0; i < 60 * 3; i++) world.Step(Dt, default);
        Assert.Equal(2, world.Lives);
    }

    [Fact]
    public void FlyingThroughTheOpeningIsSafe()
    {
        var world = new World(Empty(new Barrier(20, 0, 4, 2, 4)), 3, 0);
        for (var i = 0; i < 60 * 4; i++) world.Step(Dt, default);
        Assert.Equal(3, world.Lives);
    }

    [Fact]
    public void RunningOutOfFuelCostsALife()
    {
        var world = new World(Empty() with { Length = 100000 }, 3, 0);
        for (var i = 0; i < 60 * 68; i++) world.Step(Dt, default);
        Assert.Equal(2, world.Lives);
    }

    private static StageData WithEnemies(params Spawn[] spawns) => Load(1) with { Barriers = [], Spawns = spawns };

    private static void Run(World world, float seconds, PlayerInput input = default)
    {
        for (var i = 0; i < seconds / Dt; i++) world.Step(Dt, input);
    }

    [Theory]
    [InlineData(0, 5, 100), InlineData(1, 3, 70), InlineData(2, 7, 130)]
    public void EachShipStartsWithItsOwnShieldsAndFuel(int ship, int shields, float fuel)
    {
        var world = new World(Empty(), 3, 0, ship: ShipSpec.All[ship]);
        Assert.Equal(shields, world.Shields);
        Assert.Equal(fuel, world.Fuel);
    }

    [Fact]
    public void MissileDestroysTheClosestEnemyFirst()
    {
        var world = new World(WithEnemies(new(18, EnemyKind.Mine, 3, 5), new(14, EnemyKind.Mine, -3, 1)), 3, 0);
        world.Step(Dt, default);
        var near = world.Enemies.Single(e => e.Position.Z == 14);

        world.Step(Dt, new(0, 0, false, Missile: true));
        Run(world, 0.6f);

        Assert.DoesNotContain(near, world.Enemies);
        Assert.Contains(world.Enemies, e => e.Position.Z == 18);
    }

    [Fact]
    public void MissileWaitsForItsCooldown()
    {
        var world = new World(WithEnemies(new(20, EnemyKind.Mine, 3, 5), new(24, EnemyKind.Mine, -3, 5)), 3, 0);
        world.Step(Dt, default);
        world.Step(Dt, new(0, 0, false, Missile: true));
        Assert.Single(world.Missiles);
        Run(world, 1f);
        world.Step(Dt, new(0, 0, false, Missile: true));
        Assert.Empty(world.Missiles);
        Assert.InRange(world.MissileCooldown, 1.9f, 2.1f);
    }

    [Fact]
    public void MissileStaysOnTheRailWithoutATarget()
    {
        var world = new World(Empty(), 3, 0);
        world.Step(Dt, new(0, 0, false, Missile: true));
        Assert.Empty(world.Missiles);
        Assert.Equal(0, world.MissileCooldown);
    }

    [Fact]
    public void BombDestroysWhatIsOnScreenAndSparesTheRest()
    {
        var world = new World(WithEnemies(
            new(14, EnemyKind.Mine, -3, 4), new(18, EnemyKind.Turret, 3),
            new(16, EnemyKind.FuelTank, 6), new(31, EnemyKind.Mine, 7, 5)), 3, 0);

        world.Step(Dt, new(0, 0, false, Bomb: true));
        Run(world, 0.8f);

        Assert.Equal([EnemyKind.FuelTank, EnemyKind.Mine], world.Enemies.Select(e => e.Kind).OrderBy(k => k == EnemyKind.Mine));
        Assert.Equal(300, world.Score);
        Assert.InRange(world.BombCooldown, 19f, 19.3f);
    }

    [Fact]
    public void WallsBlockOutsideTheirOpening()
    {
        var wall = new Barrier(0, 2, 4, 1, 3);
        Assert.False(wall.Blocks(2, 2, 0.5f, 0.3f));
        Assert.True(wall.Blocks(-1, 2, 0.5f, 0.3f));
        Assert.True(wall.Blocks(2, 4, 0.5f, 0.3f));
        Assert.False(wall.Blocks(-8, Barrier.Height + 1, 0.5f, 0.3f));
    }
}
