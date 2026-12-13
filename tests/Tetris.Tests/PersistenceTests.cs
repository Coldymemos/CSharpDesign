using Tetris.Core;
using Xunit;

namespace Tetris.Tests;

public sealed class PersistenceTests : IDisposable
{
    private readonly string directory=Path.Combine(Path.GetTempPath(),"TetrisTests",Guid.NewGuid().ToString("N"));
    private string FilePath=>Path.Combine(directory,"highscore.xml");
    public PersistenceTests()=>Directory.CreateDirectory(directory);
    [Fact] public void MissingFileStartsAtZero() { var s=new HighScoreStore(FilePath).Load(); Assert.Equal(0,s.Score); Assert.Null(s.Warning); }
    [Theory] [InlineData("broken")] [InlineData("<TetrisHighScore><Score>-1</Score></TetrisHighScore>")]
    [InlineData("<!DOCTYPE a [<!ENTITY x SYSTEM 'file:///nope'>]><TetrisHighScore><Score>&x;</Score></TetrisHighScore>")]
    public void CorruptionAndDtdReturnWarning(string text) { File.WriteAllText(FilePath,text); Assert.NotNull(new HighScoreStore(FilePath).Load().Warning); }
    [Fact] public void XmlRoundTripAndNeverLowersHighScore()
    {
        var s=new HighScoreStore(FilePath); Assert.Null(s.Save(400).Warning); Assert.Null(s.Save(100).Warning);
        Assert.Equal(400,new HighScoreStore(FilePath).Load().Score); Assert.Contains("<TetrisHighScore",File.ReadAllText(FilePath));
    }
    [Fact] public void RestartRestoresMissingPrimaryFromBackup()
    {
        string copy = Path.Combine(directory, "data", "highscore.xml");
        Assert.Null(new HighScoreStore(FilePath, copy).Save(400).Warning);
        File.Delete(FilePath);
        Assert.Equal(400, new HighScoreStore(FilePath, copy).Load().Score);
        Assert.Equal(400, new HighScoreStore(FilePath).Load().Score);
        Assert.Equal(0, new HighScoreStore(Path.Combine(directory, "isolated.xml")).Load().Score);
    }
    [Fact] public void RestartAfterLockedPrimaryKeepsHigherScore()
    {
        string copy = Path.Combine(directory, "data", "highscore.xml");
        var store = new HighScoreStore(FilePath, copy);
        store.Save(100);
        using (var locked = File.Open(FilePath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            Assert.NotNull(store.Save(500).Warning);
            Assert.Equal(500, new HighScoreStore(FilePath, copy).Load().Score);
        }
        Assert.Equal(500, new HighScoreStore(FilePath, copy).Load().Score);
        Assert.Equal(500, new HighScoreStore(FilePath).Load().Score);
    }
    [Fact] public void LockedFileFailurePreservesInMemoryScoreAndCanRetry()
    {
        var s=new HighScoreStore(FilePath); s.Save(100);
        using(var locked=new FileStream(FilePath,FileMode.Open,FileAccess.ReadWrite,FileShare.None))
        { Assert.NotNull(s.Load().Warning); var result=s.Save(300); Assert.NotNull(result.Warning); Assert.Equal(300,result.Score); }
        Assert.Null(s.Save(300).Warning); Assert.Equal(300,s.Load().Score);
    }
    [Fact] public void ReadOnlyFileReturnsWarning()
    {
        var s=new HighScoreStore(FilePath); s.Save(100); File.SetAttributes(FilePath,FileAttributes.ReadOnly);
        try { Assert.NotNull(s.Save(200).Warning); } finally { File.SetAttributes(FilePath,FileAttributes.Normal); }
    }
    [Fact] public void InvalidParentPathReturnsWarning()
    {
        File.WriteAllText(FilePath,"occupied"); var result=new HighScoreStore(Path.Combine(FilePath,"score.xml")).Save(500);
        Assert.NotNull(result.Warning); Assert.Equal(500,result.Score);
    }
    [Fact] public void OversizedXmlIsRejected() { File.WriteAllText(FilePath,new string('x',5000)); Assert.NotNull(new HighScoreStore(FilePath).Load().Warning); }
    [Fact] public void ReplayMatchesEntireStateIncludingPauseAndRandomBag()
    {
        var e=new GameEngine(123); var recorder=new ReplayRecorder(123);
        for(int frame=0;frame<500;frame++)
        {
            GameCommand[] commands=frame switch { 10 or 40=>[GameCommand.TogglePause], _ when frame%19==0=>[GameCommand.RotateClockwise,GameCommand.HardDrop], _ when frame%7==0=>[GameCommand.Left], _=>[] };
            e.StepFrame(commands); recorder.RecordFrame(commands);
        }
        string path=Path.Combine(directory,"game.json"); ReplayFile.Write(path,recorder.Capture(e.Snapshot));
        var player=new ReplayPlayer(ReplayFile.Read(path)); while(!player.IsFinished) player.Step();
        Assert.True(player.ChecksumMatches); Assert.Equal(e.Snapshot.Fingerprint(),player.Snapshot.Fingerprint());
    }
    [Fact] public void RejectsInvalidReplayInput()
    {
        var d=new ReplayDocument { FrameCount=2,FinalFingerprint=new string('A',64),Inputs=[new(1,GameCommand.Left),new(0,GameCommand.Right)] };
        Assert.Throws<InvalidDataException>(d.Validate); d.Inputs=[new(0,(GameCommand)999)]; Assert.Throws<InvalidDataException>(d.Validate);
    }
    [Fact] public void RejectsExcessiveCommandsInOneFrame()
    {
        var d=new ReplayDocument { FrameCount=1,FinalFingerprint=new string('A',64),Inputs=Enumerable.Repeat(new RecordedInput(0,GameCommand.Left),65).ToList() };
        Assert.Throws<InvalidDataException>(d.Validate);
    }
    [Fact] public void PlayerCopiesExternalInputCollection()
    {
        var e=new GameEngine(1); var d=new ReplayDocument { Seed=1,FrameCount=1,FinalFingerprint="" }; e.StepFrame(); d.FinalFingerprint=e.Snapshot.Fingerprint();
        var player=new ReplayPlayer(d); d.Inputs.Add(new(0,GameCommand.HardDrop)); player.Step(); Assert.True(player.ChecksumMatches);
    }
    public void Dispose() { Directory.Delete(directory,true); }
}
