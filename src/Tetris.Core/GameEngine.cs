using System.Security.Cryptography;
using System.Text;

namespace Tetris.Core;

public sealed class GameState
{
    public Board Board { get; internal set; }
    public Piece Current { get; internal set; }
    public long Score { get; internal set; }
    public int Lines { get; internal set; }
    public int Level => 1 + Lines / 10;
    public int FallIntervalMs => Math.Max(80, 800 - (Level - 1) * 60);
    public int PiecesLocked { get; internal set; }
    public bool IsPaused { get; internal set; }
    public bool IsGameOver { get; internal set; }
    internal int GravityMs { get; set; }
    internal PieceBag Bag { get; set; }
    public Tetromino Next => Bag.Peek();
    public GameState(uint seed)
    {
        Board = new Board();
        Bag = new PieceBag(seed); Current = Piece.Spawn(Bag.Take()); _ = Bag.Peek();
    }
    private GameState(GameState source)
    {
        Board = source.Board.Clone();
        Current = source.Current;
        Score = source.Score;
        Lines = source.Lines;
        PiecesLocked = source.PiecesLocked;
        IsPaused = source.IsPaused;
        IsGameOver = source.IsGameOver;
        GravityMs = source.GravityMs;
        Bag = source.Bag.Clone();
    }
    public GameState Clone() => new(this);
    public static GameState CreateScenario(Board board, Piece current, uint seed = 1, int lines = 0, long score = 0)
    {
        if (!board.CanPlace(current) || lines < 0 || lines > 1_000_000 || score < 0) throw new ArgumentException("场景初始状态无效。");
        return new GameState(seed) { Board = board.Clone(), Current = current, Lines = lines, Score = score };
    }
    public string Fingerprint()
    {
        var s = new StringBuilder();
        for (int y = 0; y < Board.Height; y++) for (int x = 0; x < Board.Width; x++) s.Append(Board[x, y]);
        s.Append($"|{Current}|{Score}|{Lines}|{PiecesLocked}|{IsPaused}|{IsGameOver}|{GravityMs}|{Bag.Fingerprint}");
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(s.ToString())));
    }
}

public sealed class GameEngine
{
    public const int FrameMs = 16;
    private readonly GameState state;
    public GameEngine(uint seed) => state = new GameState(seed);
    public GameEngine(GameState state) => this.state = state.Clone();
    public GameState Snapshot => state.Clone();
    public void StepFrame(IEnumerable<GameCommand>? commands = null)
    {
        if (commands is not null) foreach (var command in commands.Take(64)) Apply(command);
        if (state.IsGameOver || state.IsPaused) return;
        state.GravityMs += FrameMs;
        if (state.GravityMs >= state.FallIntervalMs) { state.GravityMs -= state.FallIntervalMs; DropOne(); }
    }
    public void Apply(GameCommand command)
    {
        if (!Enum.IsDefined(command) || state.IsGameOver) return;
        if (command == GameCommand.TogglePause) { state.IsPaused = !state.IsPaused; return; }
        if (state.IsPaused) return;
        switch (command)
        {
            case GameCommand.Left: TryMove(-1, 0); break;
            case GameCommand.Right: TryMove(1, 0); break;
            case GameCommand.RotateClockwise: TryRotate(1); break;
            case GameCommand.RotateCounterclockwise: TryRotate(-1); break;
            case GameCommand.SoftDrop: DropOne(); break;
            case GameCommand.HardDrop:
                LockPiece(state, state.Board.GetLanding(state.Current));
                break;
        }
    }
    private bool TryMove(int dx, int dy)
    {
        var candidate = state.Current.Move(dx, dy);
        if (!state.Board.CanPlace(candidate)) return false;
        state.Current = candidate; return true;
    }
    public static Piece? RotatedPlacement(Board board, Piece piece, int direction)
    {
        // 简化踢墙：原位、左右一格、左右两格、向上一格；不冒充完整 SRS。
        foreach (var offset in new Cell[] { new(0,0), new(-1,0), new(1,0), new(-2,0), new(2,0), new(0,-1) })
        {
            var candidate = piece.Turn(direction).Move(offset.X, offset.Y);
            if (board.CanPlace(candidate)) return candidate;
        }
        return null;
    }
    private void TryRotate(int direction)
    {
        if (RotatedPlacement(state.Board, state.Current, direction) is { } rotated) state.Current = rotated;
    }
    private void DropOne() { if (!TryMove(0, 1)) LockPiece(state, state.Current); }
    internal static GameState SimulateLock(GameState source, Piece landing)
    {
        var simulation = source.Clone();
        LockPiece(simulation, landing);
        return simulation;
    }
    private static void LockPiece(GameState state, Piece piece)
    {
        state.Board.Lock(piece);
        int cleared = state.Board.ClearFullRows();
        state.Score += 100L * cleared; state.Lines += cleared;
        state.PiecesLocked++; state.GravityMs = 0;
        state.Current = Piece.Spawn(state.Bag.Take()); _ = state.Bag.Peek();
        state.IsGameOver = !state.Board.CanPlace(state.Current);
    }
}
