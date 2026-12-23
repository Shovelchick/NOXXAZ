using System.Numerics;
using Nozzaz.Core;
using Xunit;
using Barrier = Nozzaz.Core.Barrier;

namespace Nozzaz.Tests;

public class WorldTests
{
    private const float Dt = 1f / 60;

    private static StageData Load(int number) =>
        StageData.Load(Path.Combine(AppContext.BaseDirectory, "Stages", $"stage{number}.json"));

    private static StageData Empty(params Barrier[] barriers) => Load(1) with { Barriers = barriers, Spawns = [] };

    [Theory]
    [InlineData(1), InlineData(2), InlineData(3), InlineData(4), InlineData(5)]
    public void AutopilotCanFinishEveryStage(int number)
    {
        var world = new World(Load(number), lives: 3, score: 0);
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
