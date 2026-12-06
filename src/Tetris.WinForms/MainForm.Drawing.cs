using System.Drawing.Drawing2D;
using Tetris.Core;

namespace Tetris.WinForms;

public sealed partial class MainForm
{
    private static readonly Color[] Palette = [Color.Empty, Color.FromArgb(61,213,235), Color.FromArgb(250,203,83), Color.FromArgb(170,124,246), Color.FromArgb(94,215,163), Color.FromArgb(247,112,128), Color.FromArgb(96,150,249), Color.FromArgb(250,163,88)];
    private static readonly Color Muted = Color.FromArgb(148,163,184), Bright = Color.FromArgb(232,239,250), PanelColor = Color.FromArgb(21,29,43);
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e); var g = e.Graphics;
        renderScale = Math.Max(0.01f, Math.Min(ClientSize.Width / 980f, ClientSize.Height / 760f));
        offsetX = (ClientSize.Width - 980 * renderScale) / 2; offsetY = (ClientSize.Height - 760 * renderScale) / 2;
        g.TranslateTransform(offsetX, offsetY); g.ScaleTransform(renderScale, renderScale);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        Label(g, "TETRIS", titleFont, Bright, 48, 26);
        Label(g, "2026  /  俄罗斯方块", textFont, Muted, 49, 83);
        Label(g, playback is not null ? $"REPLAY  ·  {playbackSpeed:0.##}×" : aiEnabled ? "AI  /  TWO-PLY SEARCH" : "PLAYER  /  READY TO PLAY", headingFont, Palette[1], 510, 47);
        Label(g, "12 列 × 16 行     每行 100 分", textFont, Muted, 510, 80);
        DrawBoard(g);
        Card(g, 510, 134, 422, 98); Label(g, "分数  /  HEX", textFont, Muted, 530, 148);
        Label(g, $"0x{view.Score:X6}", numberFont, Bright, 528, 176);
        Card(g, 510, 246, 202, 84); Card(g, 726, 246, 206, 84);
        Label(g, "等级", textFont, Muted, 530, 257); Label(g, view.Level.ToString("00"), numberFont, Bright, 528, 279);
        Label(g, "已消行数", textFont, Muted, 746, 257); Label(g, view.Lines.ToString("000"), numberFont, Bright, 744, 279);
        Card(g, 510, 344, 422, 116); Label(g, "下一个", textFont, Muted, 530, 357);
        foreach (var c in Shapes.Get(view.Next, 0)) Block(g, 542 + c.X * 22, 390 + c.Y * 22, 22, Palette[(int)view.Next]);
        Label(g, "历史最高分", textFont, Muted, 708, 362); Label(g, $"0x{highScore:X6}", headingFont, Bright, 708, 393);
        Label(g, "↑ / X 旋转    Z 反转    ← → 移动", textFont, Muted, 510, 483);
        Label(g, "↓ 加速    空格 落下    P / Esc 暂停", textFont, Muted, 510, 509);
        Label(g, "F2 切换 AI    N 新局    回放 + / − 倍速", textFont, Muted, 510, 535);
        buttons.Clear();
        Button(g, "new", "新一局  N", 510, 578, 132); Button(g, "pause", "暂停 / 继续", 654, 578, 132);
        Button(g, "ai", aiEnabled ? "关闭 AI  F2" : "AI 观战  F2", 798, 578, 134);
        Button(g, "save", "保存回放  S", 510, 630, 132); Button(g, "open", "打开回放  O", 654, 630, 132);
        Button(g, "speed", $"倍速 {playbackSpeed:0.##}×", 798, 630, 134);
        Label(g, playback is null ? $"下落间隔 {view.FallIntervalMs} ms  ·  第 {view.PiecesLocked + 1} 个方块" : $"回放进度 {playback.Frame} / {playback.TotalFrames} 帧", textFont, Muted, 48, 680);
        Label(g, notice, textFont, Palette[1], 48, 707, 880, 22);
        if (warning.Length > 0) Label(g, warning, textFont, Palette[7], 48, 732, 880, 22);
    }
    private void DrawBoard(Graphics g)
    {
        const int x0 = 48, y0 = 134, size = 32;
        Card(g, x0 - 2, y0 - 2, Board.Width * size + 4, Board.Height * size + 4);
        using var grid = new Pen(Color.FromArgb(30,43,61));
        for (int y = 0; y < Board.Height; y++) for (int x = 0; x < Board.Width; x++)
        {
            g.DrawRectangle(grid, x0 + x * size, y0 + y * size, size, size);
            if (view.Board[x,y] != 0) Block(g, x0 + x*size, y0 + y*size, size, Palette[view.Board[x,y]]);
        }
        if (!view.IsGameOver)
        {
            var ghost = view.Current;
            while (view.Board.CanPlace(ghost.Move(0,1))) ghost = ghost.Move(0,1);
            using var ghostPen = new Pen(Color.FromArgb(95, Palette[(int)ghost.Kind]), 2);
            foreach (var c in ghost.Cells()) g.DrawRectangle(ghostPen, x0+c.X*size+4, y0+c.Y*size+4, size-8, size-8);
            foreach (var c in view.Current.Cells()) Block(g, x0+c.X*size, y0+c.Y*size, size, Palette[(int)view.Current.Kind]);
        }
        bool paused = playback is not null ? playbackPaused : view.IsPaused;
        bool replayFinished = playback is { IsFinished: true };
        if (paused || view.IsGameOver || replayFinished)
        {
            using var shade = new SolidBrush(Color.FromArgb(212,13,17,26)); g.FillRectangle(shade, x0, y0+180, 384, 140);
            string title = replayFinished ? "回放结束" : view.IsGameOver ? "游戏结束" : "已暂停";
            Label(g, title, headingFont, Bright, x0+134, y0+214);
            Label(g, replayFinished || view.IsGameOver ? "按 N 开始新一局" : "P 继续  ·  N 新一局", textFont, Muted, x0+108, y0+253);
        }
    }
    private void Button(Graphics g, string key, string text, float x, float y, float width)
    {
        var rect = new RectangleF(x,y,width,40); buttons[key] = rect; Card(g,x,y,width,40);
        Label(g,text,textFont,Bright,x+12,y+10,width-16,25);
    }
    private static void Card(Graphics g,float x,float y,float w,float h)
    { using var brush = new SolidBrush(PanelColor); g.FillRectangle(brush,x,y,w,h); }
    private static void Block(Graphics g,int x,int y,int size,Color color)
    {
        using var body = new SolidBrush(color); g.FillRectangle(body,x+2,y+2,size-4,size-4);
        using var shine = new Pen(Color.FromArgb(100,Color.White)); g.DrawLine(shine,x+4,y+4,x+size-5,y+4);
    }
    private static void Label(Graphics g,string text,Font font,Color color,float x,float y,float width=900,float height=60)
    { using var brush = new SolidBrush(color); using var format = new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap }; g.DrawString(text,font,brush,new RectangleF(x,y,width,height),format); }
}
