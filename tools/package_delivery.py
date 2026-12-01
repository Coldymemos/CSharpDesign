"""Package tracked sources, current publish output and honest verification evidence."""
from pathlib import Path
import subprocess, zipfile, hashlib, json

root=Path(__file__).resolve().parent.parent
delivery=root/'delivery';delivery.mkdir(exist_ok=True)
tracked=subprocess.check_output(['git','ls-files','-z'],cwd=root).decode('utf-8').split('\0')
with zipfile.ZipFile(delivery/'工程源码.zip','w',zipfile.ZIP_DEFLATED) as z:
    for rel in tracked:
        if rel: z.write(root/rel,rel)
log=subprocess.check_output(['git','log','--date=iso-strict','--format=%h | %ad | %an | %s'],cwd=root).decode('utf-8')
(delivery/'Git提交记录.txt').write_text(log,encoding='utf-8-sig')
subprocess.run(['git','bundle','create',str(delivery/'source-history.bundle'),'--all'],cwd=root,check=True)
notice='''俄罗斯方块作业材料

已提供：工程源码、dotnet publish 产物、研究报告、AI 使用声明、Git 日志与 bundle、150 秒自动演示视频、原始测试及性能证据。
运行：安装 .NET 10 Desktop Runtime x64，打开“发布程序/Tetris.WinForms.exe”；请保留整个发布目录。

尚需成员真实完成：
1. 报告中的姓名、学号、分工和不相同的贡献比。
2. 至少 12 次有意义的 Git 提交并分布在至少 4 个日期。目前记录只有 2026-12-01，不能声称已满足。
3. 理解代码并练习现场修改；随附无配音视频为自动渲染演示，不冒充人工录屏。

恢复 Git 历史：git clone source-history.bundle Tetris
README 和答辩验收说明见源码或独立文档。
'''
(delivery/'提交前必读.txt').write_text(notice,encoding='utf-8-sig')
items={
    '工程源码.zip':delivery/'工程源码.zip',
    'source-history.bundle':delivery/'source-history.bundle',
    'Git提交记录.txt':delivery/'Git提交记录.txt',
    '提交前必读.txt':delivery/'提交前必读.txt',
    '研究报告.docx':root/'docs/俄罗斯方块研究报告.docx',
    'AI使用声明.md':root/'docs/AI使用声明.md',
    '答辩与验收.md':root/'docs/答辩与验收.md',
    'README.md':root/'README.md',
    '演示视频.mp4':root/'artifacts/showcase/演示视频.mp4',
    '演示回放.tetris.json':root/'artifacts/showcase/演示回放.tetris.json',
    '验证证据/benchmark.json':root/'artifacts/benchmark.json',
    '验证证据/tests.trx':root/'artifacts/test-results/tests.trx',
    '验证证据/showcase-evidence.json':root/'artifacts/showcase/showcase-evidence.json',
}
for p in (root/'publish/win-x64').rglob('*'):
    if p.is_file():items['发布程序/'+p.relative_to(root/'publish/win-x64').as_posix()]=p
manifest={name:hashlib.sha256(p.read_bytes()).hexdigest() for name,p in items.items()}
archive=delivery/'俄罗斯方块作业材料.zip'
with zipfile.ZipFile(archive,'w',zipfile.ZIP_DEFLATED) as z:
    for name,p in items.items():z.write(p,name)
    z.writestr('SHA256.json',json.dumps(manifest,ensure_ascii=False,indent=2))
with zipfile.ZipFile(archive) as z:
    assert z.testzip() is None
    for name,digest in manifest.items():assert hashlib.sha256(z.read(name)).hexdigest()==digest
print(json.dumps({'archive':str(archive),'bytes':archive.stat().st_size,'files':len(items),'gitCommits':len(log.strip().splitlines()),'status':'zip CRC and all SHA256 checks passed'},ensure_ascii=True))
