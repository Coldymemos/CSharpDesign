using System.Text.Json;

namespace Tetris.Core;

public sealed record RecordedInput(int Frame, GameCommand Command);
public sealed class ReplayDocument
{
    public int Version { get; set; } = 1;
    public uint Seed { get; set; }
    public int FrameCount { get; set; }
    public List<RecordedInput> Inputs { get; set; } = [];
    public string FinalFingerprint { get; set; } = "";
    public void Validate()
    {
        if (Version != 1 || FrameCount is < 0 or > 2_000_000 || Inputs is null || Inputs.Count > 500_000 ||
            FinalFingerprint is null || FinalFingerprint.Length != 64 || FinalFingerprint.Any(c => !Uri.IsHexDigit(c)))
            throw new InvalidDataException("回放版本、长度或校验值无效。");
        int previous = -1, inFrame = 0;
        foreach (var input in Inputs)
        {
            if (input is null || input.Frame < previous || input.Frame < 0 || input.Frame >= FrameCount || !Enum.IsDefined(input.Command))
                throw new InvalidDataException("回放包含非法或乱序操作。");
            inFrame = input.Frame == previous ? inFrame + 1 : 1;
            if (inFrame > 64) throw new InvalidDataException("单帧操作过多。");
            previous = input.Frame;
        }
    }
}
public sealed class ReplayRecorder(uint seed)
{
    public const int MaxFrames = 2_000_000;
    private readonly List<RecordedInput> inputs = [];
    public int FrameCount { get; private set; }
    public bool IsFull => FrameCount >= MaxFrames || inputs.Count > 499_936;
    public void RecordFrame(IReadOnlyList<GameCommand> commands)
    {
        if (IsFull) return;
        foreach (var command in commands.Take(64)) inputs.Add(new(FrameCount, command));
        FrameCount++;
    }
    public ReplayDocument Capture(GameState state) => new() { Seed = seed, FrameCount = FrameCount, Inputs = [.. inputs], FinalFingerprint = state.Fingerprint() };
}
public sealed class ReplayPlayer
{
    private readonly ReplayDocument document;
    private readonly GameEngine engine;
    private int cursor;
    public int Frame { get; private set; }
    public bool IsFinished => Frame >= document.FrameCount;
    public bool ChecksumMatches => IsFinished && Snapshot.Fingerprint() == document.FinalFingerprint;
    public int TotalFrames => document.FrameCount;
    public GameState Snapshot => engine.Snapshot;
    public ReplayPlayer(ReplayDocument document)
    {
        document.Validate();
        // 不保留调用者的可变集合，避免播放过程中被外部修改。
        this.document = new ReplayDocument { Version = document.Version, Seed = document.Seed, FrameCount = document.FrameCount, Inputs = [.. document.Inputs], FinalFingerprint = document.FinalFingerprint };
        engine = new(document.Seed);
    }
    public void Step()
    {
        if (IsFinished) return;
        var commands = new List<GameCommand>();
        while (cursor < document.Inputs.Count && document.Inputs[cursor].Frame == Frame) commands.Add(document.Inputs[cursor++].Command);
        engine.StepFrame(commands); Frame++;
    }
}
public static class ReplayFile
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = false, MaxDepth = 16 };
    public static ReplayDocument Read(string path)
    {
        using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        if (file.Length > 16 * 1024 * 1024) throw new InvalidDataException("回放文件超过 16 MB。");
        var document = JsonSerializer.Deserialize<ReplayDocument>(file, Options) ?? throw new InvalidDataException("回放为空。");
        document.Validate(); return document;
    }
    public static void Write(string path, ReplayDocument document)
    {
        document.Validate();
        string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            { JsonSerializer.Serialize(file, document, Options); file.Flush(true); }
            File.Move(temporary, path, true);
        }
        finally { try { File.Delete(temporary); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { } }
    }
}
