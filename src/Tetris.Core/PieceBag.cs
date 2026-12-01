namespace Tetris.Core;

// 自带可复制的 PRNG，避免 System.Random 隐藏状态影响存档与回放。
internal sealed class PieceBag
{
    private uint state;
    private Tetromino[] bag = [];
    private int index;
    internal PieceBag(uint seed) => state = seed == 0 ? 0x9E3779B9u : seed;
    internal PieceBag Clone() => new(state) { bag = (Tetromino[])bag.Clone(), index = index };
    internal Tetromino Peek() { EnsureBag(); return bag[index]; }
    internal Tetromino Take() { var value = Peek(); index++; return value; }
    private void EnsureBag()
    {
        if (index < bag.Length) return;
        bag = Enum.GetValues<Tetromino>(); index = 0;
        for (int i = bag.Length - 1; i > 0; i--)
        {
            state ^= state << 13; state ^= state >> 17; state ^= state << 5;
            int j = (int)(state % (uint)(i + 1));
            (bag[i], bag[j]) = (bag[j], bag[i]);
        }
    }
    internal string Fingerprint => $"{state}:{index}:{string.Join(',', bag)}";
}
