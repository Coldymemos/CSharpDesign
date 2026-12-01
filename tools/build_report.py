"""Use the retained course template; requires python-docx and Pillow."""
from pathlib import Path
from copy import deepcopy
from hashlib import sha256
import json, re, zipfile
from docx import Document
from docx.shared import Pt, Inches
from docx.oxml import OxmlElement
from docx.oxml.ns import qn

ROOT = Path(__file__).resolve().parent.parent
reference = ROOT / '课程设计报告模板.docx'
out = ROOT / 'docs' / '俄罗斯方块研究报告.docx'
out.parent.mkdir(exist_ok=True)
doc = Document(reference)
table = doc.tables[0]
body_text = []

def font(run, size=12, bold=False):
    run.font.name = 'Times New Roman'
    run.font.size = Pt(size)
    run.font.bold = bold
    run.font.color.rgb = __import__('docx').shared.RGBColor(0,0,0)
    run._element.get_or_add_rPr().rFonts.set(qn('w:eastAsia'), '宋体')

def clear(cell):
    for element in list(cell._tc):
        if element.tag != qn('w:tcPr'): cell._tc.remove(element)
    cell.add_paragraph()

def paragraph(cell, text, heading=False, size=12):
    p=cell.paragraphs[0] if len(cell.paragraphs)==1 and not cell.paragraphs[0].text else cell.add_paragraph()
    p.paragraph_format.line_spacing=1
    p.paragraph_format.space_after=Pt(6)
    p.paragraph_format.space_before=Pt(8 if heading else 0)
    p.paragraph_format.keep_with_next=heading
    if not heading: p.paragraph_format.first_line_indent=Pt(24)
    font(p.add_run(text),size,heading)
    body_text.append(text)
    return p

def block(cell, heading, text):
    paragraph(cell,heading,True,14)
    for line in text.strip().split('\n'):
        if line.strip(): paragraph(cell,line.strip())

table.cell(0,0).paragraphs[0].text='C#程序设计课程设计报告'
for r in table.cell(0,0).paragraphs[0].runs: font(r,16,True)
table.cell(1,1).text='俄罗斯方块的设计与实现  日期 2026年12月1日'
table.cell(2,1).text='成员信息待小组据实填写，贡献比不得相同'
for i in range(4,8):
    for j, text in enumerate(['待填写','待填写','按实际工作填写','待填写']): table.cell(i,j).text=text
for row_index,row in enumerate(table.rows[:8]):
    for cell in row.cells:
        for p in cell.paragraphs:
            for run in p.runs: font(run,16 if row_index==0 else 11,row_index==0)

cells=[table.cell(i,0) for i in range(8,12)]
for row in table.rows[8:]:
    for e in list(row._tr.trPr) if row._tr.trPr is not None else []:
        if e.tag in (qn('w:trHeight'),qn('w:cantSplit')): row._tr.trPr.remove(e)
for cell in cells: clear(cell)

block(cells[0],'摘要', '''本项目面向 C# 课程设计要求，使用 .NET 10 与 Windows Forms 实现十二列、十六行的俄罗斯方块，并将规则、界面和验证工具分别组织。核心功能包括移动、旋转、消行、线性计分、等级加速、暂停及游戏结束，分数以十六进制显示，最高分通过 XML 持久化。扩展功能选择两层启发式搜索 AI 与可暂停、变速的录制回放。为提高稳定性，项目使用固定时间步、可复制随机数状态、受限输入队列、后台搜索和原子文件替换。实际验证包含三十六项自动测试及固定种子的性能测量。本文说明实现依据、异常恢复过程和已发现的问题，同时明确成员贡献与跨日期开发记录仍须由小组据实补充。''')
block(cells[0],'第一章 引言', '''1.1 项目背景
俄罗斯方块把离散棋盘、实时输入、随机序列和文件存储集中在一个较小项目中，适合验证面向对象设计及异常处理能力。课程评分强调健壮性与代码理解，因此项目目标不仅是能消行，还要使规则可以脱离窗口运行、错误能够定位、关键结论能够复测。
1.2 游戏类型与目标
本项目为单人下落式益智游戏。界面左侧显示棋盘和落点投影，右侧显示分数、等级、已消行数、下一块与历史最高分。AI 用于观战，录制回放用于复现操作。程序面向 Windows 10 或 Windows 11 的 x64 环境，开发需要 .NET 10 SDK，普通运行需要 .NET 10 Desktop Runtime。''')
block(cells[0],'第二章 需求理解与假设', '''2.1 核心需求逐项落实
棋盘逻辑固定为十二列、十六行，不随窗口缩放改变。七种标准四格骨牌采用局部坐标表示。每次锁定后检查所有行，一次消除 k 行只增加一百乘 k 分；软降和硬降均不另加分。分数及最高分以带 0x 前缀的十六进制表示，等级和行数使用十进制。启动时读取 XML，缺少存档时从零分开始。
2.2 歧义处理
题目未规定旋转体系、升级门槛和初始下落速度。本实现采用明示的简化踢墙规则，不声称完整支持 SRS；按原位、左右一格、左右两格、向上一格的顺序寻找合法位置。每消除十行升一级，一级每八百毫秒下降一格，之后每级减少六十毫秒，最低八十毫秒。顶边之外属于非法位置；新方块出生即碰撞时判定结束，没有隐藏出生行和锁定延迟。
2.3 扩展范围与验收边界
AI 和回放共两项扩展，不实现网络对战、排行榜数据库及自定义形状。XML 保存的是历史最高分，不能恢复未完成棋局；JSON 保存操作回放，两者职责不同。窗口失去焦点时自动暂停，避免操作其他软件期间意外结束游戏。成员姓名、学号和贡献比没有证据，因此保持待填写；跨四个日期的日志也不能由一次开发代替。''')

block(cells[1],'第三章 设计与实现', '''3.1 模块与依赖
Tetris.Core 包含 Board、Piece、GameState、GameEngine、AiPlanner、HighScoreStore 及 Replay 模块，不引用 Windows Forms。界面项目负责定时器、按键和绘制，通过 GameCommand 调用规则。测试项目只引用核心库，性能工具也直接创建核心状态。这种依赖方向使规则错误可以在无窗口环境下复现，避免为了测试消行而人工堆叠整盘。
3.2 碰撞旋转与消行
Board 使用二维字节数组，零表示空位，一至七对应颜色和形状。CanPlace 逐个检查方块的四个格子，只要越界或遇到已有格子就拒绝整次操作。旋转先构造候选值，再验证后赋值，因此失败时不会出现转了一半的方块。消行使用从底向上的读写指针，满行跳过，其他行向下复制，最后把顶部余行清零，连续满行不会因数组移动而漏检。
3.3 状态复制与随机数
GameState.Clone 深拷贝棋盘与七袋生成器，同时复制活动方块、重力累计时间、分数和暂停状态。Piece 是值类型记录，复制后不会共享可变坐标。随机数使用显式保存状态的 xorshift32，七袋中每种形状各出现一次；种子零映射为固定非零值。只复制棋盘而遗漏随机数或袋内索引，会使未来出块出现差异，因此测试也比较后续多块的完整指纹。
3.4 游戏循环与界面
窗口定时器只负责唤醒。Stopwatch 测量实际经过时间，再按十六毫秒的固定逻辑步推进。一次最多累计二百五十毫秒并处理十六步，减少窗口拖动后突然追赶大量时间的风险。输入队列最多六十四条，系统重复按键被集合过滤，长按通过程序控制重复间隔。左右同时按住时停止重复移动，旋转和硬降按一次执行一次。绘制只读状态副本，窗口缩放按统一比例计算，不改动棋盘格数。
3.5 AI 搜索与评价
AI 先广度优先遍历移动、下移和旋转可达的姿态，再从各姿态硬降，按落地位置去重。每个候选通过复制状态实际锁定并消行，评价高度、空洞、凹凸和本次消行数。首层最优六个候选继续搜索下一块，第二层贡献乘零点七。它能够看到下一块，不能预知更远的随机序列。搜索在后台执行；界面接收结果时核对当前姿态与已锁定块数，过期计划直接丢弃。任务支持取消，避免新局还应用上一局的结果。
3.6 XML 与回放文件
最高分通过 XmlSerializer 写入带版本的文档。读取限制 XML 长度、禁止 DTD 和外部解析器，损坏或被占用时返回警告，界面保留可玩的状态。写入先取得独占锁，重新读取已有最高分并取最大值，随后写临时文件、刷新到磁盘并替换目标，减少半份文件的问题。失败时保留内存纪录，在后续得分、新局或关闭时重试。
回放记录种子、总帧数与每条操作所在帧。重力由相同规则重新计算，暂停操作也在序列中。播放器校验版本、文件大小、命令枚举、帧序和单帧命令上限；播放暂停与倍速属于播放器状态，不篡改原操作。最终 SHA256 指纹包含棋盘、方块、袋状态与计时等，用来发现回放文件被改动或规则版本不一致。
3.7 第三方依赖
游戏运行只使用 .NET 自带库，测试使用 xUnit、Visual Studio 测试适配器和 Microsoft.NET.Test.Sdk。报告生成工具使用 python-docx，自动演示编码使用 FFmpeg；它们属于交付工具，不是游戏运行依赖。''')
paragraph(cells[1],'锁定后的核心代码节选',True)
code='''int cleared = state.Board.ClearFullRows();
state.Score += 100L * cleared;
state.Lines += cleared;
state.PiecesLocked++;
state.GravityMs = 0;
state.Current = Piece.Spawn(state.Bag.Take());
state.IsGameOver = !state.Board.CanPlace(state.Current);'''
p=cells[1].add_paragraph();p.paragraph_format.space_after=Pt(6)
for i,line in enumerate(code.splitlines()):
    r=p.add_run(line+('\n' if i<6 else ''));font(r,9);r.font.name='Consolas'

block(cells[2],'第四章 分析', '''4.1 测试与实现效果
本次 Release 自动测试共三十六项，全部通过，包括墙与地面碰撞、四次旋转还原、踢墙、连续一至四行消除、线性计分、行压缩顺序、十行升级、最低间隔、暂停、出生阻塞及复制隔离。存储测试实际占用文件、设置只读属性并构造损坏和超长 XML；回放测试包含暂停与多次出块，校验完整状态一致。两万次快速逻辑输入仍保持活动方块合法或处于终局。该结果不能替代真实键盘、不同显卡及不同缩放比例的人工试玩。
4.2 量化结果及限制
性能工具在 Release 模式预热后，分别用种子十一、四十二和二〇二六，各限制一百个方块。三局分别得到三千二百分、三千一百分和三千一百分，均未在预算内结束，平均为三千一百三十三点三分。AI 平均规划耗时分别约六点四二、三点六一、三点一五毫秒，对应百分之九十五分位约十三点七七、四点二七、三点九五毫秒。首组耗时较高，可能与运行时继续优化及系统负载相关，不能据此断言种子本身导致差异。
十万帧纯逻辑测量平均每帧约零点二八五微秒，每帧包含左右移动和旋转，每两百帧重建空棋盘以避免终局后的空步。该数据排除了绘制、AI 调度和存盘，属于轻量路径耗时，不能当作整帧耗时或帧率。原始记录位于 benchmark.json，报告不宣称已测代码覆盖率。硬件和运行时变化后应重新运行，而不是沿用此数值。
4.3 异常恢复与优化取舍
XML 读写异常是可预期的外部故障，局部捕获后显示警告；核心规则中的程序错误没有统一吞掉。异步 AI 用状态副本保证主线程不会被搜索循环阻塞。候选去重与六候选二层搜索限制开销，但可能错过首层暂时较差、远期更优的决策。当前存盘是同步的小文件操作，普通本地文件足够，极慢或断开的远程目录仍可能造成延迟，后续可加入后台存储队列。''')
block(cells[2],'第五章 开发过程与反思', '''5.1 实际开发记录
本次实现从二〇二六年十二月一日的空代码工作区开始，保留了已有课程模板。电脑具有 .NET 10 运行时但缺少 SDK，因此在工作区下载官方 SDK，再创建核心库、界面、测试和量化工具。Git 提交以实际时间记录，提交作者标为 Codex AI，避免把自动生成记录冒充某位成员的独立成果。至少四个日期的要求尚未满足，需要小组后续真实试玩、修复与讲解练习形成记录。
5.2 已发现并修正的问题
首次桌面观察发现按钮文字被省略，页脚文字挤在一起，原因是字体使用磅而画布同时按尺寸缩放，高 DPI 放大了文本与预设空间的不一致。改用像素字体后又观察到默认窗口中文字过小，因此再次调整字号与初始窗口尺寸。这说明仅凭代码和一次截图不能确认缩放正确，最小窗口与高 DPI 都需要检查。
另一个实际问题是 KeyDown 对所有按键设置 SuppressKeyPress，导致 Alt 加 F4 关闭被拦截。修复方式是在处理游戏键前放行 Alt 或 Control 组合，随后用桌面快捷键确认窗口能正常关闭。编译期间还遇到运行中的游戏锁定输出 DLL，关闭测试窗口再构建即可；这属于开发流程问题，不能误判为源码编译错误。
5.3 AI 辅助的边界
本工程由 OpenAI Codex 辅助生成代码、测试、文档和自动演示。需要否决的简化思路包括照搬常见十乘二十棋盘、使用按消行数量递增奖励的传统计分表，以及只复制棋盘却依赖不可复制的随机数对象；它们分别违反尺寸、线性分数和回放一致性要求。最终实现直接固定需求常量、让计分集中在锁定路径，并显式复制随机状态。这里记录的是设计审查中排除的方案，不声称它们都曾进入提交历史。
AI 工具不能证明小组成员理解代码，也不能补造真实开发日期。报告由工具整理，成员应核对代码节选、运行数据与自身分工，现场能够解释消行读写指针、为什么浅复制不足，以及存档失败后怎样恢复。理解后再做小改动，比背诵生成的解释更能暴露薄弱点。''')
image=ROOT/'artifacts/showcase/screenshot-400.png'
if image.exists():
    p=cells[2].add_paragraph();p.add_run().add_picture(str(image),width=Inches(5.4))
    paragraph(cells[2],'图 1 真实游戏渲染器生成的 AI 观战画面，字幕说明自动操作',False,10)

block(cells[3],'第六章 结论', '''本项目完成了规定尺寸、十六进制分数、XML 高分持久化与独立测试的俄罗斯方块，扩展了带下一块搜索的 AI 和确定性回放。主要经验是把规则与绘制分开、把外部故障限制在文件边界、用复制状态开展预测，再用测试检查不变量。现有成果仍有边界：简化旋转不等同正式比赛规则，启发式权重没有大样本调参，自动演示不能代替答辩讲解。后续工作应优先完成跨日期人工验证、成员信息与贡献记录，再考虑标准旋转系统、后台存储及更深搜索。''')
paragraph(cells[3],'参考文献',True,14)
refs=[
('Microsoft Windows Forms 定时器','https://learn.microsoft.com/en-us/dotnet/desktop/winforms/controls/run-procedures-at-set-intervals-with-wf-timer-component'),
('Microsoft XML 与 SOAP 序列化','https://learn.microsoft.com/en-us/dotnet/standard/serialization/xml-and-soap-serialization'),
('Microsoft 使用 xUnit 测试 C#','https://learn.microsoft.com/en-us/dotnet/core/testing/unit-testing-csharp-with-xunit'),
('Microsoft .NET 发布概述','https://learn.microsoft.com/en-us/dotnet/core/deploying/'),
('Microsoft .NET 10 下载','https://dotnet.microsoft.com/en-us/download/dotnet/10.0')]
for i,(name,url) in enumerate(refs,1):
    p=paragraph(cells[3],f'[{i}] {name}，访问日期 2026年12月1日。',False,10)
    p.paragraph_format.keep_with_next=True
    p=cells[3].add_paragraph();font(p.add_run(url),9)
paragraph(cells[3],'附录 AI 使用声明',True,14)
paragraph(cells[3],'使用工具为 OpenAI Codex。辅助范围包括需求拆解、C# 核心逻辑和 WinForms 界面、xUnit 测试、异常处理、基准脚本、报告草稿及自动演示视频。代码和文档由工具生成并经过本次自动测试及桌面验证；尚不能据此证明每位成员已掌握实现。小组成员须在提交前核对、消化并补充本人真实分工、贡献比和后续修改记录。未使用编造的姓名学号、伪造日期或虚构覆盖率。声明确认人及日期：待各成员据实填写。')

for row in table.rows:
    for cell in row.cells:
        for p in cell.paragraphs:
            for run in p.runs:
                if not run.font.size: font(run)

# 原模板四个空白大格对应四章；本题要求六章。
# 保留封面与外边框，将叙述格串接成一个可连续跨页的内容格，避免长行整体另起页。
for cell in cells[1:]:
    for element in list(cell._tc):
        if element.tag != qn('w:tcPr'): cells[0]._tc.append(element)
for row in list(table.rows)[9:]: table._tbl.remove(row._tr)

temp=out.with_suffix('.working.docx');doc.save(temp)
# Preserve every opaque template part; only body, picture relationships and types change.
with zipfile.ZipFile(reference) as original,zipfile.ZipFile(temp) as working,zipfile.ZipFile(out,'w',zipfile.ZIP_DEFLATED) as result:
    editable={'word/document.xml','word/_rels/document.xml.rels','[Content_Types].xml'}
    for name in working.namelist():
        data=working.read(name) if name in editable or name not in original.namelist() else original.read(name)
        result.writestr(name,data)
temp.unlink()
text='\n'.join(body_text)
abstract=text.split('摘要\n',1)[1].split('\n第一章',1)[0]
print(json.dumps({'output':str(out),'bodyChineseCharacters':len(re.findall('[\u4e00-\u9fff]',text.split('参考文献')[0])),'abstractChineseCharacters':len(re.findall('[\u4e00-\u9fff]',abstract)),'referenceSha256':sha256(reference.read_bytes()).hexdigest()},ensure_ascii=True))
