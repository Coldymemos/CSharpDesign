# TETRIS 2026 俄罗斯方块

C# 课程设计：固定 **12 列 × 16 行**，WinForms 图形界面，`.NET 10`。扩展功能为两层搜索 AI 与录制回放。运行游戏不依赖第三方包。

## 环境与启动

- Windows 10 / 11，x64。
- 开发：.NET 10 SDK；已验证工作区本地 SDK 10.0.404。
- 运行发布版：.NET 10 **Desktop Runtime**（只安装普通 .NET Runtime 不够）。
- 测试包首次还原需要访问 NuGet。

直接运行 `publish/win-x64/Tetris.WinForms.exe`；必须保留整个发布目录中的 DLL、JSON 等文件。

```powershell
dotnet restore Tetris.sln --configfile NuGet.Config
dotnet build Tetris.sln -c Release --no-restore
dotnet test tests/Tetris.Tests -c Release --no-restore
dotnet run --project src/Tetris.WinForms -c Release --no-restore
dotnet publish src/Tetris.WinForms -c Release --no-restore --self-contained false -o publish/win-x64
```

当前电脑未全局安装 SDK，可将命令中的 `dotnet` 换为 `& .\tools\dotnet.ps1`，脚本优先使用工作区 `.dotnet/dotnet.exe`。编译前关闭正在运行的开发版本，避免 DLL 被占用。框架依赖发布方式参见 [Microsoft 发布文档](https://learn.microsoft.com/en-us/dotnet/core/deploying/)。

```powershell
& .\tools\dotnet.ps1 run --project src/Tetris.WinForms -c Release --no-restore -- --demo --data-dir .\artifacts\manual-data
```

`--demo` 启动即开启 AI；`--data-dir <目录>` 指定最高分目录，方便异常演示。未知启动参数会显示说明后退出。

## 操作与规则

| 按键 | 功能 |
| --- | --- |
| ← / → | 左右移动，长按连移 |
| ↑ / X，Z | 顺时针、逆时针旋转 |
| ↓，空格 | 软降、硬降 |
| P / Esc | 暂停或继续；回放中只控制播放器 |
| N | 新一局，并开始新录制 |
| F2 | 切换手动 / AI 观战 |
| S，O | 保存当前回放、打开回放 |
| + / − | 回放 0.25×、0.5×、1×、2×、4× |

界面也有鼠标按钮。失去焦点自动暂停；重新获得焦点后按 P 继续。左右同时长按时不重复横移。AI 模式保留暂停、新局、文件等控制，移动交给 AI。

一次消除 k 行只得 `100 × k` 分，软硬降不额外计分。分数与最高分显示为 `0x` 开头的十六进制。每 10 行升一级，下落间隔 `max(80, 800 - (level-1)×60)` 毫秒。新块出生碰撞即结束。

旋转使用简化踢墙：原位、左一、右一、左二、右二、上一；并非完整 SRS。无隐藏行、无锁定延迟。七袋随机生成器保证每袋七种形状各一个。

## 最高分与回放

默认最高分：`%LOCALAPPDATA%\Tetris2026\highscore.xml`。缺少文件按 0 分开始；损坏、占用、只读等异常会显示提示，允许继续玩。得分超过内存最高分时尝试写盘，失败则保留内存值，后续得分、新局或退出时重试。写盘采用独占锁、重新取最大值、临时文件及替换。存档损坏时无法恢复旧数值；新纪录写入成功可以修复文件。

录制自新局开始，保存为 `.tetris.json`。包含随机种子、操作帧和最终状态指纹；打开后可以暂停和变速，结束时显示校验结果。录制最长 2,000,000 帧且最多约 500,000 条操作，达到上限后提示保存并开始新局。播放器还限制 16 MB 文件大小、JSON 深度、帧序、枚举和每帧操作量。回放只保证版本 1、相同核心规则下的一致性，不能恢复为可交互的中途棋局。

## 架构与验证

```text
Tetris.WinForms → Tetris.Core ← Tetris.Tests
                      ↑
                 Tetris.Bench
```

核心不引用界面。`GameState.Clone()` 深复制棋盘、活动块、七袋、PRNG、计时与暂停状态。`GameEngine.StepFrame()` 每次推进 16 ms。AI 基于 BFS 可达姿态找落点，首层最好的六个候选再看下一块。后台结果只在方块姿态和锁定数仍匹配时应用。

当前 36 项 xUnit 测试覆盖碰撞、旋转、消行、计分、等级、复制、暂停、快速输入、AI、XML 故障和确定性回放。快速输入测试在终局后自动开新局，累计输入 20,000 帧。真实键盘长按和同时按键见[答辩与验收](docs/答辩与验收.md)中的手动步骤。初版测试记录位于 `artifacts/test-results/tests.trx`。

```powershell
dotnet run --project tools/Tetris.Bench -c Release --no-restore -- 100
```

实际测量见 `artifacts/benchmark.json`：种子 11、42、2026 各 100 个方块，得分 3200、3100、3100，均未终局。AI 平均规划约 3.15–6.42 ms。十万帧轻量逻辑平均约 0.285 μs，不含绘制、AI 或存盘，不能直接推算实际帧率。

## 提交与学术诚信

- `docs/俄罗斯方块研究报告.docx`：沿用原课程模板，正文约 3300 汉字，含代码、图和可核查参考链接。
- `docs/AI使用声明.md`、`docs/答辩与验收.md`：声明、说明与现场修改练习。
- `delivery/俄罗斯方块作业材料.zip`：源码、发布目录、报告、150 秒自动演示、真实 Git 日志及验证证据。
- `tools/Tetris.Showcase`：自动视频生成工具，使用真实核心及界面渲染器，不是人工录屏。字幕无配音；小组可在理解代码后另录真人讲解。

报告封面需要填写成员姓名、学号、真实分工和有差异的贡献比。作业要求至少 12 次实际开发提交，分布在至少 4 个日期。[查看开发日志](docs/开发日志.md)和[仓库提交记录](https://github.com/Coldymemos/CSharpDesign/commits/master/)。

本工程由 OpenAI Codex 辅助生成。请先阅读、运行并理解核心逻辑，再按课程要求提交和答辩；报告未将工具生成内容冒充个人已掌握的成果。
