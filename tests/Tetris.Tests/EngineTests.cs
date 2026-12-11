using Tetris.Core;
using Xunit;

namespace Tetris.Tests;

public sealed class EngineTests
{
    private static Board Bottom(params string[] bottom) => Board.FromRows([.. Enumerable.Repeat("000000000000", 16 - bottom.Length), .. bottom]);
    [Fact] public void BoardHasRequiredDimensions() { var b = new Board(); Assert.Equal(12, Board.Width); Assert.Equal(16, Board.Height); Assert.Equal(0, b[11,15]); }
    [Theory]
    [InlineData(-2,0)] [InlineData(10,0)] [InlineData(4,15)] [InlineData(4,-1)]
    public void RejectsWallFloorAndCeilingCollision(int x,int y) => Assert.False(new Board().CanPlace(new(Tetromino.O,0,x,y)));
    [Fact] public void RejectsOccupiedCell() => Assert.False(Bottom("000001000000").CanPlace(new(Tetromino.O,0,4,14)));
    [Fact] public void FourRotationsReturnToOriginal()
    {
        foreach (var kind in Enum.GetValues<Tetromino>())
        {
            var engine = new GameEngine(GameState.CreateScenario(new(),new(kind,0,4,5)));
            for(int i=0;i<4;i++) engine.Apply(GameCommand.RotateClockwise);
            Assert.Equal(new Piece(kind,0,4,5),engine.Snapshot.Current);
        }
    }
    [Fact] public void RotationKicksAwayFromRightWall()
    {
        var state = GameState.CreateScenario(new(),new(Tetromino.I,1,9,5));
        var engine = new GameEngine(state); engine.Apply(GameCommand.RotateClockwise);
        Assert.Equal(2,engine.Snapshot.Current.Rotation); Assert.True(engine.Snapshot.Board.CanPlace(engine.Snapshot.Current));
        Assert.True(engine.Snapshot.Current.X < 9);
    }
    [Theory] [InlineData(1)] [InlineData(2)] [InlineData(3)] [InlineData(4)]
    public void ClearsAdjacentRowsAndScoresExactly100PerLine(int count)
    {
        var board = Bottom(Enumerable.Repeat("111110111111",count).ToArray());
        var engine = new GameEngine(GameState.CreateScenario(board,new(Tetromino.I,1,3,0)));
        engine.Apply(GameCommand.HardDrop); var s=engine.Snapshot;
        Assert.Equal(count,s.Lines); Assert.Equal(100L*count,s.Score);
        Assert.Equal(1,s.PiecesLocked);
    }
    [Fact] public void CompactsRemainingRowsInCorrectOrder()
    {
        var engine = new GameEngine(GameState.CreateScenario(Bottom("200000000000","111110111111"),new(Tetromino.I,1,3,0)));
        engine.Apply(GameCommand.HardDrop); Assert.Equal(2,engine.Snapshot.Board[0,15]);
        Assert.Equal(0,engine.Snapshot.Board[0,14]);
    }
    [Fact] public void LevelIncreasesAfterTenLines()
    {
        var engine = new GameEngine(GameState.CreateScenario(Bottom("111110111111"),new(Tetromino.I,1,3,0),lines:9));
        engine.Apply(GameCommand.HardDrop); Assert.Equal(2,engine.Snapshot.Level); Assert.Equal(740,engine.Snapshot.FallIntervalMs);
    }
    [Fact] public void SpeedHasSafeMinimum() => Assert.Equal(80,GameState.CreateScenario(new(),Piece.Spawn(Tetromino.T),lines:10000).FallIntervalMs);
    [Fact] public void PauseFreezesGravityAndInput()
    {
        var e = new GameEngine(123); e.Apply(GameCommand.TogglePause); string before=e.Snapshot.Fingerprint();
        for(int i=0;i<1000;i++) e.StepFrame([GameCommand.Left,GameCommand.HardDrop]);
        Assert.Equal(before,e.Snapshot.Fingerprint());
        e.Apply(GameCommand.TogglePause); Assert.False(e.Snapshot.IsPaused);
    }
    [Fact] public void GravityDropsAtConfiguredInterval()
    {
        var e=new GameEngine(1); int y=e.Snapshot.Current.Y;
        for(int i=0;i<49;i++) e.StepFrame(); Assert.Equal(y,e.Snapshot.Current.Y);
        e.StepFrame(); Assert.Equal(y+1,e.Snapshot.Current.Y);
    }
    [Fact] public void BlockedSpawnEndsGameAndCommandsBecomeHarmless()
    {
        var rows=Enumerable.Repeat("000000000000",16).ToArray(); rows[0]=rows[1]="000011110000";
        var e=new GameEngine(GameState.CreateScenario(Board.FromRows(rows),new(Tetromino.O,0,0,14)));
        e.Apply(GameCommand.HardDrop); Assert.True(e.Snapshot.IsGameOver); string hash=e.Snapshot.Fingerprint();
        e.StepFrame([GameCommand.HardDrop,GameCommand.TogglePause]); Assert.Equal(hash,e.Snapshot.Fingerprint());
    }
    [Fact] public void CloneOwnsBoardBagAndGravityState()
    {
        var original = new GameEngine(42); for(int i=0;i<20;i++) original.StepFrame();
        var saved=original.Snapshot; var copy=new GameEngine(saved); var same=new GameEngine(saved);
        copy.Apply(GameCommand.HardDrop); Assert.NotEqual(copy.Snapshot.Fingerprint(),original.Snapshot.Fingerprint());
        Assert.Equal(saved.Fingerprint(),original.Snapshot.Fingerprint());
        for(int i=0;i<10;i++) { original.Apply(GameCommand.HardDrop); same.Apply(GameCommand.HardDrop); }
        Assert.Equal(original.Snapshot.Fingerprint(),same.Snapshot.Fingerprint());
    }
    [Fact] public void FirstSevenPiecesContainEachKindOnce()
    {
        var e=new GameEngine(123); var kinds=new HashSet<Tetromino>();
        for(int i=0;i<7;i++) { kinds.Add(e.Snapshot.Current.Kind); for(int j=0;j<5;j++) e.Apply(i%2==0?GameCommand.Left:GameCommand.Right); e.Apply(GameCommand.HardDrop); }
        Assert.Equal(7,kinds.Count);
    }
    [Fact]
    public void InvalidCommandsAndRapidInputDoNotBreakPlacement()
    {
        uint seed = 123;
        var engine = new GameEngine(seed);
        string initialState = engine.Snapshot.Fingerprint();
        engine.Apply((GameCommand)999);
        Assert.Equal(initialState, engine.Snapshot.Fingerprint());

        GameCommand[] inputs =
        [
            GameCommand.Left, GameCommand.Right, GameCommand.RotateClockwise,
            GameCommand.RotateCounterclockwise, GameCommand.SoftDrop, GameCommand.HardDrop
        ];
        for (int frame = 0; frame < 20_000; frame++)
        {
            engine.StepFrame([inputs[frame % inputs.Length], inputs[(frame + 1) % inputs.Length]]);
            var state = engine.Snapshot;
            if (state.IsGameOver)
            {
                engine = new GameEngine(++seed);
                continue;
            }

            Assert.True(state.Board.CanPlace(state.Current), $"第 {frame + 1} 帧的活动方块位置无效。");
        }
    }
    [Fact] public void AiPlanIsReachableAndDoesNotMutateSource()
    {
        var s=new GameState(42); var hash=s.Fingerprint(); var plan=new AiPlanner().FindPlan(s);
        Assert.NotEmpty(plan.Commands); Assert.Equal(GameCommand.HardDrop,plan.Commands[^1]); Assert.True(plan.Candidates>10);
        Assert.Equal(hash,s.Fingerprint()); var e=new GameEngine(s); e.StepFrame(plan.Commands);
        Assert.Equal(1,e.Snapshot.PiecesLocked); Assert.False(e.Snapshot.IsGameOver);
    }
    [Fact] public void AiCancellationIsObserved()
    {
        using var cancel=new CancellationTokenSource(); cancel.Cancel();
        Assert.Throws<OperationCanceledException>(()=>new AiPlanner().FindPlan(new(1),cancel.Token));
    }
}
