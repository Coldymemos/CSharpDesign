using System.Diagnostics;
using System.Drawing.Imaging;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.Json;
using Tetris.Core;
using Tetris.WinForms;

internal static class Program
{
    // 离线演示使用真实引擎和真实 OnPaint；自动操作有字幕，不冒充人工录屏。
    [STAThread]
    private static void Main(string[] args)
    {
        if(args.Length!=2) throw new ArgumentException("参数：ffmpeg 路径、输出目录");
        ApplicationConfiguration.Initialize(); string output=Path.GetFullPath(args[1]); Directory.CreateDirectory(output);
        string data=Path.Combine(output,"demo-data"); Directory.CreateDirectory(data);
        var store=new HighScoreStore(Path.Combine(data,"highscore.xml"));
        File.WriteAllText(store.FilePath,"<broken");
        MainForm form=Create();
        var processInfo=new ProcessStartInfo(args[0]) { UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardError=true };
        foreach(var a in new[]{"-y","-f","rawvideo","-pixel_format","bgr24","-video_size","980x840","-framerate","10","-i","-","-c:v","libx264","-preset","fast","-crf","23","-pix_fmt","yuv420p","-movflags","+faststart",Path.Combine(output,"演示视频.mp4")}) processInfo.ArgumentList.Add(a);
        using var ffmpeg=Process.Start(processInfo)!; var error=ffmpeg.StandardError.ReadToEndAsync();
        var engine=new GameEngine(42); var recorder=new ReplayRecorder(42); var planner=new AiPlanner(); ReplayPlayer? replay=null;
        bool checksum=false; long savedScore=0;
        using var bitmap=new Bitmap(980,840,PixelFormat.Format24bppRgb);
        using var captionFont=new Font("Microsoft YaHei UI",20,FontStyle.Bold,GraphicsUnit.Pixel);
        using var detailFont=new Font("Microsoft YaHei UI",14,FontStyle.Regular,GraphicsUnit.Pixel);
        var bytes=new byte[980*840*3];
        for(int frame=0;frame<1500;frame++)
        {
            double seconds=frame/10.0;
            if(frame==240) { engine=new(42); recorder=new(42); }
            if(frame==700)
            {
                var captured=recorder.Capture(engine.Snapshot); ReplayFile.Write(Path.Combine(output,"演示回放.tetris.json"),captured);
                replay=new ReplayPlayer(ReplayFile.Read(Path.Combine(output,"演示回放.tetris.json")));
                savedScore=engine.Snapshot.Score; store.Save(savedScore);
            }
            if(frame==1150)
            {
                File.WriteAllText(store.FilePath,"<damaged>invalid xml"); form.Dispose(); form=Create(); engine=new(2026);
            }
            if(frame==1350)
            {
                store.Save(Math.Max(savedScore,engine.Snapshot.Score)); form.Dispose(); form=Create();
            }
            if(frame<700 || frame>=1150)
            {
                for(int tick=0;tick<6;tick++)
                {
                    var commands=new List<GameCommand>();
                    if(frame==180 && tick==0 || frame==240 && tick==0 && engine.Snapshot.IsPaused) commands.Add(GameCommand.TogglePause);
                    if(frame<180 && tick==0)
                    {
                        if(frame%6==0) commands.Add(GameCommand.Left);
                        if(frame%20==0) commands.Add(GameCommand.RotateClockwise);
                        if(frame%30==0) commands.Add(GameCommand.HardDrop);
                    }
                    if((frame>=240 && frame<700 || frame>=1250) && frame%5==0 && tick==0 && !engine.Snapshot.IsGameOver)
                        commands.AddRange(planner.FindPlan(engine.Snapshot).Commands);
                    engine.StepFrame(commands); if(frame<700) recorder.RecordFrame(commands);
                }
            }
            if((frame<700 || frame>=1150) && engine.Snapshot.Score > (long)typeof(MainForm).GetField("highScore",BindingFlags.NonPublic|BindingFlags.Instance)!.GetValue(form)!)
            {
                var persisted=store.Save(engine.Snapshot.Score); Set("highScore",persisted.Score); Set("warning",persisted.Warning??"");
            }
            if(frame>=750 && frame<1150 && replay is not null)
            {
                bool paused=frame is >=820 and <850;
                if(!paused) for(int i=0;i<(frame<900?6:12);i++) replay.Step();
                if(replay.IsFinished) checksum=replay.ChecksumMatches;
                Set("playback",replay); Set("playbackPaused",paused); Set("playbackSpeed",frame<900?1.0:2.0);
            }
            Set("view", frame>=750 && frame<1150 ? replay!.Snapshot : engine.Snapshot);
            Set("aiEnabled",frame>=240 && frame<700 || frame>=1150);
            if(frame>=700 && frame<1150) Set("highScore",savedScore);
            string caption=seconds switch
            {
                <18=>"01  启动与自动按键演示：12 × 16 棋盘、旋转、移动和落下",
                <24=>"02  暂停：重力与操作被冻结，按 P 可以继续",
                <70=>"03  AI 观战：搜索可达落点，再预测下一个方块",
                <75=>"04  将种子和操作帧写入 JSON，XML 自动保存最高分",
                <82=>"05  从文件重新读取回放：相同操作重建相同状态",
                <85=>"06  回放暂停：播放进度保持不变",
                <90=>"07  继续播放：支持单独控制回放状态",
                <115=>"08  回放加速至 2×，结束后核对完整状态指纹",
                <135=>"09  异常演示：实际损坏 XML 后重新创建窗口，仍可游戏",
                _=>"10  修复存档并重新读取：最高分恢复，游戏正常运行"
            };
            Set("notice",frame>=750 && frame<1150 && replay!.IsFinished ? checksum?"回放结束 · 状态校验一致 ✓":"回放校验失败" : "自动演示 · 全部画面由游戏实际渲染器生成");
            using(var g=Graphics.FromImage(bitmap))
            {
                g.Clear(Color.FromArgb(13,17,26));
                typeof(MainForm).GetMethod("OnPaint",BindingFlags.NonPublic|BindingFlags.Instance)!.Invoke(form,[new PaintEventArgs(g,new Rectangle(0,0,980,760))]);
                using var brush=new SolidBrush(Color.FromArgb(232,239,250));
                g.DrawString(caption,captionFont,brush,22,775);
                g.DrawString($"TETRIS 2026  ·  .NET 10 / C#  ·  自动演示无配音    {seconds:000.0} / 150 秒",detailFont,brush,22,812);
            }
            if(frame is 400 or 1250 or 1400) bitmap.Save(Path.Combine(output,$"screenshot-{frame}.png"));
            var locked=bitmap.LockBits(new Rectangle(0,0,980,840),ImageLockMode.ReadOnly,PixelFormat.Format24bppRgb);
            Marshal.Copy(locked.Scan0,bytes,0,bytes.Length); bitmap.UnlockBits(locked);
            ffmpeg.StandardInput.BaseStream.Write(bytes);
        }
        ffmpeg.StandardInput.Close(); ffmpeg.WaitForExit(); form.Dispose();
        if(ffmpeg.ExitCode!=0) throw new IOException(error.GetAwaiter().GetResult());
        File.WriteAllText(Path.Combine(output,"showcase-evidence.json"),JsonSerializer.Serialize(new { seconds=150,frames=1500,replayChecksumMatches=checksum,scoreAfterRepair=store.Load().Score,render="actual MainForm.OnPaint with automatically scripted engine inputs; not a manual screen recording" },new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine("150 秒自动演示已生成。回放校验："+checksum);
        MainForm Create()
        {
            var f=new MainForm(store); typeof(MainForm).GetField("timer",BindingFlags.NonPublic|BindingFlags.Instance)!.GetValue(f)!.GetType().GetMethod("Stop")!.Invoke(typeof(MainForm).GetField("timer",BindingFlags.NonPublic|BindingFlags.Instance)!.GetValue(f),null);
            f.ClientSize=new Size(980,760); return f;
        }
        void Set(string name,object? value)=>typeof(MainForm).GetField(name,BindingFlags.NonPublic|BindingFlags.Instance)!.SetValue(form,value);
    }
}
