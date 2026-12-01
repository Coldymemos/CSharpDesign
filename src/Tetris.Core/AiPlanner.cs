namespace Tetris.Core;

public sealed record AiPlan(IReadOnlyList<GameCommand> Commands, double Evaluation, int Candidates);

public sealed class AiPlanner
{
    private sealed record Node(Piece Piece, List<GameCommand> Path);
    private sealed record Candidate(GameState State, List<GameCommand> Path, double Value);

    public AiPlan FindPlan(GameState state, CancellationToken cancellationToken = default)
    {
        if (state.IsGameOver || state.IsPaused) return new([], double.NegativeInfinity, 0);
        var candidates = Enumerate(state, cancellationToken).OrderByDescending(c => c.Value).ToArray();
        Candidate? best = null; double bestValue = double.NegativeInfinity;
        // 第二层只展开首层最好的 6 个候选，控制延迟。
        foreach (var candidate in candidates.Take(6))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var next = Enumerate(candidate.State, cancellationToken).Select(c => c.Value).DefaultIfEmpty(-100_000).Max();
            double value = candidate.Value + 0.7 * next;
            if (value > bestValue) { bestValue = value; best = candidate; }
        }
        return best is null ? new([], bestValue, candidates.Length) : new(best.Path, bestValue, candidates.Length);
    }

    private static List<Candidate> Enumerate(GameState state, CancellationToken token)
    {
        var results = new List<Candidate>();
        if (state.IsGameOver) return results;
        var seen = new HashSet<Piece> { state.Current };
        var landed = new HashSet<Piece>();
        var queue = new Queue<Node>(); queue.Enqueue(new(state.Current, []));
        while (queue.TryDequeue(out var node))
        {
            token.ThrowIfCancellationRequested();
            var landing = node.Piece;
            while (state.Board.CanPlace(landing.Move(0, 1))) landing = landing.Move(0, 1);
            if (landed.Add(landing))
            {
                var simulation = state.Clone(); simulation.Current = landing;
                var engine = new GameEngine(simulation); engine.Apply(GameCommand.HardDrop);
                var after = engine.Snapshot;
                results.Add(new(after, [.. node.Path, GameCommand.HardDrop], Evaluate(after, after.Lines - state.Lines)));
            }
            Visit(node.Piece.Move(-1, 0), GameCommand.Left);
            Visit(node.Piece.Move(1, 0), GameCommand.Right);
            Visit(node.Piece.Move(0, 1), GameCommand.SoftDrop);
            if (GameEngine.RotatedPlacement(state.Board, node.Piece, 1) is { } cw) Visit(cw, GameCommand.RotateClockwise);
            if (GameEngine.RotatedPlacement(state.Board, node.Piece, -1) is { } ccw) Visit(ccw, GameCommand.RotateCounterclockwise);
            void Visit(Piece p, GameCommand command)
            {
                if (state.Board.CanPlace(p) && seen.Add(p)) queue.Enqueue(new(p, [.. node.Path, command]));
            }
        }
        return results;
    }
    private static double Evaluate(GameState state, int cleared)
    {
        if (state.IsGameOver) return -100_000;
        int totalHeight = 0, holes = 0, bumpiness = 0, previous = 0, maxHeight = 0;
        for (int x = 0; x < Board.Width; x++)
        {
            int height = 0;
            for (int y = 0; y < Board.Height; y++)
            {
                if (state.Board[x, y] != 0 && height == 0) height = Board.Height - y;
                else if (state.Board[x, y] == 0 && height > 0) holes++;
            }
            if (x > 0) bumpiness += Math.Abs(height - previous);
            totalHeight += height; maxHeight = Math.Max(maxHeight, height); previous = height;
        }
        return 8.0 * cleared - 0.55 * totalHeight - 8.0 * holes - 0.35 * bumpiness - 0.5 * maxHeight;
    }
}
