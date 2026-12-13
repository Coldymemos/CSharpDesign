using System.Xml;
using System.Xml.Serialization;

namespace Tetris.Core;

[XmlRoot("TetrisHighScore")]
public sealed class HighScoreDocument
{
    public int Version { get; set; } = 1;
    public long Score { get; set; }
}
public sealed record StoreResult(long Score, string? Warning = null);

public sealed class HighScoreStore(string path, string? backupPath = null)
{
    private readonly HighScoreStore? backup = backupPath is null ? null : new HighScoreStore(backupPath);
    private static readonly XmlSerializer Serializer = new(typeof(HighScoreDocument));
    public string FilePath { get; } = Path.GetFullPath(path);
    public StoreResult Load()
    {
        var primary = ReadFile();
        if (backup is null) return primary;
        var copy = backup.ReadFile();
        if (copy.Score <= primary.Score) return primary;
        var restored = WriteFile(copy.Score);
        return new(restored.Score, restored.Warning is null
            ? "已从备用 XML 恢复历史最高分。"
            : "已读取备用 XML，主存档暂时无法更新。");
    }
    private StoreResult ReadFile()
    {
        try
        {
            using var stream = new FileStream(FilePath, FileMode.Open, FileAccess.Read, FileShare.Read);
            using var reader = XmlReader.Create(stream, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 4096 });
            var doc = Serializer.Deserialize(reader) as HighScoreDocument;
            return doc is { Version: 1, Score: >= 0 } ? new(doc.Score) : new(0, "最高分存档内容无效，已使用 0 分继续。");
        }
        catch (FileNotFoundException) { return new(0); }
        catch (DirectoryNotFoundException) { return new(0); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or XmlException)
        { return new(0, "最高分读取失败（损坏、占用或权限不足），可继续游戏。"); }
    }
    public StoreResult Save(long score)
    {
        if (score < 0) throw new ArgumentOutOfRangeException(nameof(score));
        if (backup is null) return WriteFile(score);
        var primary = WriteFile(Math.Max(score, backup.ReadFile().Score));
        var copy = backup.WriteFile(primary.Score);
        if (primary.Warning is null) return new(copy.Score);
        return copy.Warning is null
            ? new(copy.Score, "主存档写入失败，最高分已保存到备用 XML。")
            : primary;
    }
    private StoreResult WriteFile(long score)
    {
        string? temporary = null;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            // 进程间写入互斥；读取最新值再取最大值，避免旧窗口覆盖新纪录。
            using var guard = new FileStream(FilePath + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            var old = ReadFile(); score = Math.Max(score, old.Score);
            temporary = FilePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                Serializer.Serialize(stream, new HighScoreDocument { Score = score }); stream.Flush(true);
            }
            File.Move(temporary, FilePath, true);
            return new(score);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        { return new(score, "最高分暂未保存（占用或目录只读）；本次纪录仍保留在内存。"); }
        finally
        {
            if (temporary is not null) try { File.Delete(temporary); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
    }
}
