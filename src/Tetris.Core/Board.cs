namespace Tetris.Core;

public sealed class Board
{
    public const int Width = 12;
    public const int Height = 16;
    private readonly byte[,] cells;
    public Board() => cells = new byte[Height, Width];
    private Board(byte[,] data) => cells = data;
    public byte this[int x, int y] => cells[y, x];
    public Board Clone() => new((byte[,])cells.Clone());
    public static Board FromRows(params string[] rows)
    {
        if (rows.Length != Height || rows.Any(r => r.Length != Width || r.Any(c => c is < '0' or > '7')))
            throw new ArgumentException("棋盘必须为 16 行，每行 12 个 0～7 字符。", nameof(rows));
        var board = new Board();
        for (int y = 0; y < Height; y++) for (int x = 0; x < Width; x++) board.cells[y, x] = (byte)(rows[y][x] - '0');
        return board;
    }
    public bool CanPlace(Piece piece)
    {
        foreach (var c in piece.Cells())
            if (c.X < 0 || c.X >= Width || c.Y < 0 || c.Y >= Height || cells[c.Y, c.X] != 0) return false;
        return true;
    }
    public Piece GetLanding(Piece piece)
    {
        while (CanPlace(piece.Move(0, 1)))
            piece = piece.Move(0, 1);
        return piece;
    }
    internal void Lock(Piece piece)
    {
        if (!CanPlace(piece)) throw new InvalidOperationException("不能锁定发生碰撞的方块。");
        foreach (var c in piece.Cells()) cells[c.Y, c.X] = (byte)piece.Kind;
    }
    internal int ClearFullRows()
    {
        int write = Height - 1, cleared = 0;
        for (int read = Height - 1; read >= 0; read--)
        {
            bool full = true;
            for (int x = 0; x < Width; x++) if (cells[read, x] == 0) { full = false; break; }
            if (full) { cleared++; continue; }
            for (int x = 0; x < Width; x++) cells[write, x] = cells[read, x];
            write--;
        }
        while (write >= 0) { for (int x = 0; x < Width; x++) cells[write, x] = 0; write--; }
        return cleared;
    }
}
