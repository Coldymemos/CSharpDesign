using System.Diagnostics;
using System.Text.Json;
using Tetris.Core;

int pieces = args.Length>0 && int.TryParse(args[0],out var count) ? Math.Clamp(count,1,2000) : 100;
var records=new List<object>(); var planner=new AiPlanner();
// 预热 JIT；数据不计入统计。
planner.FindPlan(new GameState(999));
foreach(uint seed in new uint[] { 11, 42, 2026 })
{
    var engine=new GameEngine(seed); var times=new List<double>(); var recorder=new ReplayRecorder(seed);
    for(int i=0;i<pieces && !engine.Snapshot.IsGameOver;i++)
    {
        var state=engine.Snapshot; var watch=Stopwatch.StartNew(); var plan=planner.FindPlan(state); watch.Stop(); times.Add(watch.Elapsed.TotalMilliseconds);
        engine.StepFrame(plan.Commands); recorder.RecordFrame(plan.Commands);
    }
    var end=engine.Snapshot; times.Sort();
    records.Add(new { seed, pieces=end.PiecesLocked, end.Score, end.Lines, end.IsGameOver, aiMeanMs=times.Average(), aiP95Ms=times[(int)Math.Floor((times.Count-1)*0.95)] });
    if(seed==42) { Directory.CreateDirectory("artifacts"); ReplayFile.Write("artifacts/sample.tetris.json",recorder.Capture(end)); }
}
var logic=new GameEngine(1); var w=Stopwatch.StartNew();
for(int i=0;i<100000;i++) { if(i%200==0) logic=new GameEngine(1); logic.StepFrame([GameCommand.Left,GameCommand.Right,GameCommand.RotateClockwise]); }
w.Stop();
Console.WriteLine(JsonSerializer.Serialize(new { measuredAt=DateTimeOffset.Now, runtime=Environment.Version.ToString(), os=Environment.OSVersion.ToString(), ai=records, activeFrameMeanMicroseconds=w.Elapsed.TotalMicroseconds/100000, note="每 200 帧重建棋盘避免终局空步；每帧含左右移动与旋转，不含界面绘制和后台任务调度；AI 为固定种子且每局有方块预算。" },new JsonSerializerOptions { WriteIndented=true }));
