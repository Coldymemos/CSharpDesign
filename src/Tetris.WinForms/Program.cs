using Tetris.Core;

namespace Tetris.WinForms;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        string data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Tetris2026");
        string? backup = Path.Combine(AppContext.BaseDirectory, "data", "highscore.xml");
        bool demo = false;
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] == "--demo") demo = true;
            else if (args[i] == "--data-dir" && i + 1 < args.Length)
            {
                backup = null;
                try { data = Path.GetFullPath(args[++i]); }
                catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
                { MessageBox.Show("数据目录无效。", "启动参数"); return; }
            }
            else { MessageBox.Show("支持参数：--demo 以及 --data-dir <目录>。", "启动参数"); return; }
        }
        Application.Run(new MainForm(new HighScoreStore(Path.Combine(data, "highscore.xml"), backup), demo));
    }
}
