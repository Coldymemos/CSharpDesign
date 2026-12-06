using System.Diagnostics;
using System.Security.Cryptography;
using Tetris.Core;

namespace Tetris.WinForms;

public sealed partial class MainForm : Form
{
    private const double MinPlaybackSpeed = 0.25;
    private const double MaxPlaybackSpeed = 4;
    private readonly System.Windows.Forms.Timer timer = new() { Interval = 16 };
    private readonly Stopwatch clock = Stopwatch.StartNew();
    private readonly HighScoreStore store;
    private readonly Queue<GameCommand> pending = new();
    private readonly HashSet<Keys> held = [];
    private readonly Dictionary<Keys, int> repeat = [];
    private readonly Font titleFont = new("Segoe UI", 46, FontStyle.Bold, GraphicsUnit.Pixel);
    private readonly Font headingFont = new("Microsoft YaHei UI", 20, FontStyle.Bold, GraphicsUnit.Pixel);
    private readonly Font textFont = new("Microsoft YaHei UI", 18, FontStyle.Regular, GraphicsUnit.Pixel);
    private readonly Font numberFont = new("Consolas", 42, FontStyle.Bold, GraphicsUnit.Pixel);
    private GameEngine engine = new(1);
    private GameState view = new(1);
    private ReplayRecorder recorder = new(1);
    private ReplayPlayer? playback;
    private CancellationTokenSource? aiCancellation;
    private Task<AiPlan>? aiTask;
    private Piece aiStart;
    private int aiLocked;
    private int aiDelay;
    private bool aiEnabled, playbackPaused;
    private double playbackSpeed = 1, accumulator, playbackAccumulator;
    private long lastTime, highScore;
    private bool scoreDirty;
    private string warning = "", notice = "准备就绪，祝你玩得开心。";
    private readonly Dictionary<string, RectangleF> buttons = [];
    private float renderScale = 1, offsetX, offsetY;

    public MainForm(HighScoreStore store, bool demo = false)
    {
        this.store = store; aiEnabled = demo;
        Text = "TETRIS 2026 · 俄罗斯方块";
        ClientSize = new Size(1160, 900); MinimumSize = new Size(650, 530);
        StartPosition = FormStartPosition.CenterScreen;
        DoubleBuffered = true; KeyPreview = true; BackColor = Color.FromArgb(13, 17, 26);
        var loaded = store.Load(); highScore = loaded.Score; warning = loaded.Warning ?? "";
        StartNew();
        timer.Tick += (_, _) => TickGame();
        KeyDown += OnGameKeyDown; KeyUp += (_, e) => { held.Remove(e.KeyCode); repeat.Remove(e.KeyCode); };
        Deactivate += (_, _) =>
        {
            held.Clear(); repeat.Clear(); pending.Clear();
            if (playback is null && !view.IsPaused && !view.IsGameOver) Enqueue(GameCommand.TogglePause);
            if (playback is not null) playbackPaused = true;
        };
        MouseClick += OnGameClick;
        FormClosing += (_, _) => { timer.Stop(); CancelAi(); SaveHighScore(); };
        lastTime = clock.ElapsedMilliseconds; timer.Start();
    }
    private void StartNew()
    {
        SaveHighScore(); CancelAi();
        uint seed = BitConverter.ToUInt32(RandomNumberGenerator.GetBytes(4));
        engine = new(seed); recorder = new(seed); playback = null;
        // 按键仍处于按下状态，等 KeyUp 后再允许触发下一次。
        repeat.Clear(); pending.Clear(); accumulator = playbackAccumulator = 0;
        view = engine.Snapshot; notice = aiEnabled ? "AI 观战 · 两层搜索正在规划" : "新一局已开始 · 方向键移动，空格落下";
    }
    private void CancelAi()
    {
        aiCancellation?.Cancel(); aiCancellation?.Dispose(); aiCancellation = null;
        // 读取异常，避免已取消的后台任务留下未观察异常。
        if (aiTask is { } old) _ = old.ContinueWith(t => _ = t.Exception, TaskContinuationOptions.OnlyOnFaulted);
        aiTask = null; aiDelay = 0;
    }
    private void Enqueue(GameCommand command) { if (pending.Count < 64) pending.Enqueue(command); }
    private void TickGame()
    {
        long now = clock.ElapsedMilliseconds;
        if (WindowState == FormWindowState.Minimized) { lastTime = now; return; }
        accumulator += Math.Clamp(now - lastTime, 0, 250); lastTime = now;
        int budget = 16;
        while (accumulator >= GameEngine.FrameMs && budget-- > 0)
        {
            accumulator -= GameEngine.FrameMs;
            if (playback is not null)
            {
                if (!playbackPaused && !playback.IsFinished)
                {
                    playbackAccumulator += playbackSpeed;
                    while (playbackAccumulator >= 1 && !playback.IsFinished) { playback.Step(); playbackAccumulator--; }
                    view = playback.Snapshot;
                    if (playback.IsFinished) notice = GetReplayResult(playback);
                }
                continue;
            }
            UpdateHeldKeys();
            var commands = new List<GameCommand>();
            while (pending.TryDequeue(out var command)) commands.Add(command);
            AddAiCommands(commands);
            if (recorder.IsFull) { notice = "录制达到上限，请保存回放并开始新局。"; continue; }
            engine.StepFrame(commands); recorder.RecordFrame(commands); view = engine.Snapshot;
            if (view.Score > highScore) { highScore = view.Score; scoreDirty = true; SaveHighScore(); }
        }
        Invalidate();
    }
    private void AddAiCommands(List<GameCommand> commands)
    {
        if (!aiEnabled || view.IsPaused || view.IsGameOver || commands.Count > 0) return;
        aiDelay += GameEngine.FrameMs;
        if (aiTask is { IsCompleted: true })
        {
            if (aiTask.IsCompletedSuccessfully && view.Current == aiStart && view.PiecesLocked == aiLocked)
                commands.AddRange(aiTask.Result.Commands.Take(64));
            else if (aiTask.IsFaulted) { _ = aiTask.Exception; notice = "AI 规划失败，可关闭 AI 后继续手动游戏。"; aiEnabled = false; }
            aiTask = null; aiDelay = 0;
        }
        if (aiTask is null && commands.Count == 0 && aiDelay >= 160)
        {
            aiCancellation?.Dispose(); aiCancellation = new();
            var token = aiCancellation.Token; var copy = view.Clone(); aiStart = copy.Current; aiLocked = copy.PiecesLocked;
            aiTask = Task.Run(() => new AiPlanner().FindPlan(copy, token), token);
        }
    }
    private void UpdateHeldKeys()
    {
        if (aiEnabled || view.IsPaused || view.IsGameOver) return;
        foreach (var key in repeat.Keys.ToArray())
        {
            repeat[key] -= GameEngine.FrameMs;
            if (repeat[key] > 0) continue;
            repeat[key] += key == Keys.Down ? 35 : 50;
            // 同时按左右时不重复移动，避免依赖消息先后顺序。
            if ((key == Keys.Left && held.Contains(Keys.Right)) || (key == Keys.Right && held.Contains(Keys.Left))) continue;
            Enqueue(key == Keys.Left ? GameCommand.Left : key == Keys.Right ? GameCommand.Right : GameCommand.SoftDrop);
        }
    }
    private void OnGameKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Alt || e.Control) return;
        e.SuppressKeyPress = true;
        if (!held.Add(e.KeyCode)) return;
        switch (e.KeyCode)
        {
            case Keys.N: StartNew(); return;
            case Keys.F2: ToggleAi(); return;
            case Keys.S: SaveReplay(); return;
            case Keys.O: OpenReplay(); return;
            case Keys.P: case Keys.Escape:
                TogglePause();
                return;
            case Keys.Oemplus: case Keys.Add: ChangeSpeed(true); return;
            case Keys.OemMinus: case Keys.Subtract: ChangeSpeed(false); return;
        }
        if (playback is not null || aiEnabled) return;
        GameCommand? command = e.KeyCode switch
        {
            Keys.Left => GameCommand.Left, Keys.Right => GameCommand.Right, Keys.Down => GameCommand.SoftDrop,
            Keys.Up or Keys.X => GameCommand.RotateClockwise, Keys.Z => GameCommand.RotateCounterclockwise,
            Keys.Space => GameCommand.HardDrop, _ => null
        };
        if (command is { } value)
        {
            Enqueue(value);
            if (e.KeyCode is Keys.Left or Keys.Right or Keys.Down) repeat[e.KeyCode] = 150;
        }
    }
    private void ToggleAi()
    {
        if (playback is not null) return;
        aiEnabled = !aiEnabled; CancelAi(); pending.Clear(); repeat.Clear();
        notice = aiEnabled ? "AI 观战已开启 · F2 返回手动模式" : "手动模式 · 方向键与空格控制";
    }
    private void TogglePause()
    {
        if (playback is null) Enqueue(GameCommand.TogglePause);
        else if (!playback.IsFinished) playbackPaused = !playbackPaused;
    }
    private void ChangeSpeed(bool faster, bool cycleAtMax = false)
    {
        if (playback is not { IsFinished: false }) return;
        if (cycleAtMax && playbackSpeed == MaxPlaybackSpeed) playbackSpeed = MinPlaybackSpeed;
        else playbackSpeed = Math.Clamp(playbackSpeed * (faster ? 2 : 0.5), MinPlaybackSpeed, MaxPlaybackSpeed);
    }
    private static string GetReplayResult(ReplayPlayer player) =>
        player.ChecksumMatches ? "回放结束 · 状态校验一致 ✓" : "回放校验失败 · 文件可能被修改";
    private void SaveHighScore()
    {
        if (!scoreDirty) return;
        var result = store.Save(highScore); highScore = result.Score;
        scoreDirty = result.Warning is not null; warning = result.Warning ?? "";
    }
    private void WithDialog(Action action)
    {
        timer.Stop(); held.Clear(); repeat.Clear(); pending.Clear();
        try { action(); }
        catch (InvalidDataException ex) { notice = ex.Message; }
        catch (System.Text.Json.JsonException) { notice = "回放文件格式有误，请选择有效的回放文件。"; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException or System.ComponentModel.Win32Exception)
        { notice = "文件操作失败：" + ex.Message; }
        finally { lastTime = clock.ElapsedMilliseconds; accumulator = 0; timer.Start(); Invalidate(); }
    }
    private void SaveReplay() => WithDialog(() =>
    {
        if (playback is not null) { notice = "当前是回放模式，按 N 开始新的录制。"; return; }
        using var dialog = new SaveFileDialog { Filter = "俄罗斯方块回放|*.tetris.json", FileName = "game.tetris.json", AddExtension = true };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        ReplayFile.Write(dialog.FileName, recorder.Capture(view)); notice = "回放已保存 · O 打开，P 暂停，+ / − 倍速";
    });
    private void OpenReplay() => WithDialog(() =>
    {
        using var dialog = new OpenFileDialog { Filter = "俄罗斯方块回放|*.tetris.json|JSON 文件|*.json" };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        var candidate = new ReplayPlayer(ReplayFile.Read(dialog.FileName));
        SaveHighScore(); CancelAi(); playback = candidate; playbackPaused = false; playbackSpeed = 1; playbackAccumulator = 0;
        view = candidate.Snapshot;
        notice = candidate.IsFinished ? GetReplayResult(candidate) : "正在回放 · P 暂停，+ / − 调整倍速，N 返回游戏";
    });
    private void OnGameClick(object? sender, MouseEventArgs e)
    {
        var point = new PointF((e.X - offsetX) / renderScale, (e.Y - offsetY) / renderScale);
        string? action = buttons.FirstOrDefault(b => b.Value.Contains(point)).Key;
        switch (action)
        {
            case "new": StartNew(); break;
            case "pause": TogglePause(); break;
            case "ai": ToggleAi(); break;
            case "save": SaveReplay(); break;
            case "open": OpenReplay(); break;
            case "speed": ChangeSpeed(true, cycleAtMax: true); break;
        }
        Invalidate();
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing) { timer.Dispose(); CancelAi(); titleFont.Dispose(); headingFont.Dispose(); textFont.Dispose(); numberFont.Dispose(); }
        base.Dispose(disposing);
    }
}
