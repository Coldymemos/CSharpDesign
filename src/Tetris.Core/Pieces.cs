namespace Tetris.Core;

public enum Tetromino : byte { I = 1, O, T, S, Z, J, L }
public enum GameCommand { Left, Right, RotateClockwise, RotateCounterclockwise, SoftDrop, HardDrop, TogglePause }
public readonly record struct Cell(int X, int Y);
public readonly record struct Piece(Tetromino Kind, int Rotation, int X, int Y)
{
    public Piece Move(int dx, int dy) => this with { X = X + dx, Y = Y + dy };
    public Piece Turn(int direction) => this with { Rotation = (Rotation + direction + 4) % 4 };
    public IEnumerable<Cell> Cells()
    {
        foreach (var c in Shapes.Get(Kind, Rotation).ToArray()) yield return new Cell(X + c.X, Y + c.Y);
    }
    public static Piece Spawn(Tetromino kind) => new(kind, 0, 4, 0);
}

public static class Shapes
{
    private static readonly Cell[][][] Data = Build();
    public static ReadOnlySpan<Cell> Get(Tetromino kind, int rotation)
    {
        if (!Enum.IsDefined(kind) || rotation is < 0 or > 3) throw new ArgumentOutOfRangeException(nameof(kind));
        return Data[(int)kind - 1][rotation];
    }
    private static Cell[][][] Build()
    {
        Cell[][] start = [
            [new(0,1),new(1,1),new(2,1),new(3,1)],
            [new(1,0),new(2,0),new(1,1),new(2,1)],
            [new(1,0),new(0,1),new(1,1),new(2,1)],
            [new(1,0),new(2,0),new(0,1),new(1,1)],
            [new(0,0),new(1,0),new(1,1),new(2,1)],
            [new(0,0),new(0,1),new(1,1),new(2,1)],
            [new(2,0),new(0,1),new(1,1),new(2,1)]];
        var result = new Cell[7][][];
        for (int k = 0; k < 7; k++)
        {
            result[k] = new Cell[4][];
            result[k][0] = start[k];
            for (int r = 1; r < 4; r++)
                result[k][r] = k == 1 ? start[k].ToArray() : result[k][r - 1].Select(c => new Cell((k == 0 ? 3 : 2) - c.Y, c.X)).ToArray();
        }
        return result;
    }
}
