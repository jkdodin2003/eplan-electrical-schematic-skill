# 一键调教 AI 出图与防返工实战提示词模板 (Prompts v2.2.0)

## 1. 给 AI Agent 的「自动部署指令」（下载/克隆仓库后直接粘贴）

```text
请帮我部署这个 EPLAN 电气绘图技能仓库（eplan-electrical-schematic-skill v2.2.0），严格按里面的 AGENT_AUTO_DEPLOY.md 执行：
1. 根据当前 Agent 环境运行 deploy.ps1（通用 Agent 用 -Target Agents，DeepSeek Harness 用 -Target DeepSeek）；若目标目录已有旧版本请先停止汇报，不要静默覆盖；
2. 检查并补齐 Python 视觉与 PDF 核验依赖（pypdfium2 pdfplumber pillow numpy pypdf）；
3. 跑完本机 EPLAN 版本体检（2.7–2.9 / 2022–2027 及混装许可冲突检查）、只读 API 编译冒烟测试以及官方 RAG 文档连通性测试；
4. 先不要擅自安装重型本地 MCP（按 AGENT_AUTO_DEPLOY.md 默认模式即可），最后给我输出一份如实的中文部署就绪体检报告。
```

---

## 2. 全新画图：通用「一键满血出图指令」（2.9 / 2022–2027 通用）

```text
请启用 /eplan-electrical-schematic 技能，先读 references/start-here.md，严格按工程验收流程完成本次 EPLAN 电气原理图设计，绝对禁止跳步：
1. 先冻结三张表：页清单（页号原样字符串与顺序）、接线/设备表（型号、端子/引脚、电位、依据）与交付表（目标 EPLAN 版本、修订号、验收范围）；缺工程依据的选型或安全逻辑先问清楚，不要瞎猜；
2. 先运行 preflight_check.ps1 确认目标 EPLAN 版本与模板（2.9 自动走 EPLAN_LEGACY_2X 与 .ept/.zw9），再按需用 ProbeSymbols.cs 实测符号变体与精确连接点坐标；
3. 图框按项目规范复用或通过 make_gb_a3_frame.py 输出到项目工作目录，不要覆盖 EPLAN 共享主数据；运行前设置 EPLAN_CUSTOM_USER 避免本机 Windows 用户名泄露到标题栏；
4. 先做一页代表性样张并渲染目检通过后再批量生成；禁止用 Line 画假连线，属性先隐藏再 Undock 精排；
5. 运行 Standard 校验修到 0 Errors / 0 Warnings（收到 P007019/P005025 核对实际部件模板与网表，不盲目调高限制），用 visual_qa_audit.py --forbid-env-user 扫描文字重叠、越框与 PDF Info/XMP 元数据并逐页亲眼审阅 PNG 精修；
6. 新建两个不嵌套的交付目录与还原目录，运行 ReleaseVerify.cs 完成 .zw1 备份 -> 独立空目录还原 -> 还原后校验 -> 导出最终交付 PDF，跑 page_manifest_gate.py（若需器件级精确跳转再跑 pdf_object_gate.py），最后按 references/release-evidence.md 输出交接证据。

以下是本次项目的具体工艺与电气要求：
（在这里粘贴你的需求、目标 EPLAN 版本、器件清单或参考图）
```

---

## 3. EPLAN 2.9 SP1 专属出图提示词（防版本不兼容、防元数据泄露）

```text
请启用 /eplan-electrical-schematic 技能，本次目标软件为 EPLAN Electric P8 2.9 SP1，请先读 references/eplan-29-compat.md 和 references/start-here.md：
1. 务必在原生 EPLAN 2.9 环境构建与还原（严禁用 2022/2024+ 工程冒充 2.9，高版本 .zw1 客户 2.9 打不开）；
2. 用 scripts/build.ps1 自动启用 EPLAN_LEGACY_2X（12 参数 Backup.Project / Pin.PotentialType / /codepage:65001），并设置 EPLAN_CUSTOM_USER 控制标题栏作者字段，确保图面与 PDF 元数据 0 本机用户名残留；
3. 自定义 .fn1 图框使用独立文件名注入项目，不覆盖原厂图框；放完 PLC 连接点检查 PLCCP 归属位号，清净无用部件与空引用；
4. 终版通过 ReleaseVerify.cs 在全新空目录独立还原 0 错 0 警并导出终版 PDF；若需一并交付活工程 .elk/.edb，打包 ZIP 时必须过滤所有 *.lck 锁文件。

以下是本次 2.9 项目的具体要求：
（在这里粘贴需求）
```

---

## 4. 已有客户老图改造 / 双层端子排优化「防返工指令」（强力推荐！）

```text
请启用 /eplan-electrical-schematic 技能，先精读 references/existing-project-rework.md，严格按老图改造双基线门禁执行，绝不能把客户原图改花：
1. 原始 .zw1 放只读目录绝不覆写；在独立工作副本先导出三份改前基线：① 非端子器件连通网表指纹（nets_before.txt）② 原图 Standard 校验各报错码计数（baseline_check.tsv）③ 原图各排物理片数、短接桥关系、报表页序与标题栏统一作者（属性 11022）；
2. 动工前必设 EPLAN_CUSTOM_USER=<原图统一作者>，禁止把本机 Windows 用户名写入任何一页的标题栏或 PDF 元数据；
3. 端子优化先列分排物理片数对照表：严禁把同电位端子盲目拆成“一点一号”导致物理片数越改越多；双层端子严格区分上/下层 Level、SortCode、IsMainTerminal（改已有端子部件号先临时置 IsMainTerminal=true 再清理），清理旧手动跳线属性 20350/20351 与跳线引脚 [3]/[4]，必要时翻转 180° 根治 001-024，护住报表页序不乱；
4. 改后必须全部通过四项不退化断言：非端子网表 100% 等价、不引入任何原图没有的新 Error/Warning 增量（如 005-039 不准上涨）、物理片数与跨接桥连续性逐排吻合、visual_qa_audit.py --forbid-env-user 确认正文与 PDF 元数据 0 本机用户名泄露；
5. 最后走 ReleaseVerify.cs 全新空目录独立还原终验并汇报改前改后对照表。

原始工程路径与改造需求如下：
（在这里粘贴原始 .zw1 路径和客户具体修改要求）
```
