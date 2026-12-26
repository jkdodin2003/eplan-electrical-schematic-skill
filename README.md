# ⚡ EPLAN Electric P8 AI 工业级电气图纸技能 (Skill v2.2.0)

**简体中文** | [English](./README.en.md)

> **全面支持 EPLAN Electric P8 `2.7–2.9 SP1` 与 `2022–2027` 全版本！**
> 让 DeepSeek Harness / Claude Code / Codex / Antigravity / Cursor 稳定产出「**IEC/GB 标准、官方库/官网原厂元器件（严禁散线手绘）、原生网表闭环、出版级零碰撞排版、老图改图不写花不返工、可独立空目录还原 `.zw1`**」的专业电气工程。

[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](./LICENSE)
[![EPLAN Support](https://img.shields.io/badge/EPLAN%20P8-2.7--2.9%20%7C%202022--2027-success.svg)](#%E5%85%A8%E7%89%88%E6%9C%AC%E6%94%AF%E6%8C%81%E7%9F%A9%E9%98%B5-eplan-2729--20222027)
[![Version](https://img.shields.io/badge/Release-v2.2.0-brightgreen.svg)](https://github.com/jkdodin2003/eplan-electrical-schematic-skill/releases/tag/v2.2.0)
[![Compatible Agents](https://img.shields.io/badge/Agents-DeepSeek%20Harness%20%7C%20Claude%20Code%20%7C%20Codex%20%7C%20Antigravity%20%7C%20Cursor-orange.svg)](#)

**姐妹仓库推荐**：需要无头 **AutoCAD / AutoCAD Electrical (ACADE 2020–2027+)** 电气原理图、老图改造与柜体布局？请移步 👉 [`autocad-electrical-schematic-skill`](https://github.com/jkdodin2003/autocad-electrical-schematic-skill)

---

## 🎯 为什么普通 AI 画/改 EPLAN 图纸总是惨不忍睹、反复返工？

通用 AI Agent 没有硬核工艺约束时，操作 EPLAN 极易踩中 6 大致命雷区：
1. **用普通 `Line`/方框冒充真实导线与元器件**：导线没有网表、没有线号和交叉引用；元器件拿散线矩形写俩字凑数，既无电气连接点又极不专业。
2. **跨版本 API 盲猜直接崩**：把 2022+ 的 `Backup.Project` 11 参数、`PinPotentialType` 或 `.zw9` 照搬到 **EPLAN 2.9** 必编译失败；或者把 2.9 工程拿 2024 打开另存导致客户 2.9 打不开。
3. **文字糊成一团、图面到处撞字**：放任默认停靠属性标签（Docked Text），设备号、额定值、线号、操作柄、电缆杠互相压线。
4. **改客户老图反而改出大事故**：把同电位端子盲目拆成“一点一号”导致物理片数越改越多、手动跳线没清干净导致跨接桥错位/断桥、报表页序乱掉、引入新的 `005-039` 警告，甚至把**本机 Windows 用户名写花整套 29 页标题栏（属性 `11022`）**！
5. **校验满屏报错与隐性漏项**：`001-010`（缺端子排定义）、`001-024`（鞍形跳线方向冲突）、`001-025`（多余跳线引脚号）、`005-018`（同电位多 CDP 冲突）、`005-025`（超连接目标）、`007-005`（缺主功能）、`007-009`（线圈无匹配触点）。
6. **画完草稿就交差**：不转图逐页看、不核 PDF 元数据与跳转目标、不跑全新空目录 `.zw1` 还原就发给客户。

**本 Skill (v2.2.0) 把两代 EPLAN（2.9 SP1 与 2022–2027）的一线实战避坑经验与自动化门禁全部固化为可执行脚本与硬规范**，让 AI 少踩坑、少返工、真正按专业电气工程师标准交活。

---

## 🧩 全版本支持矩阵（EPLAN 2.7–2.9 & 2022–2027）

> 🆕 **v2.2.0 正式完善并实机验证 EPLAN Electric P8 2.9 SP1（`2.9.4`）双案量产支持！**

| 维度 | EPLAN 2.7 – 2.9 SP1 | EPLAN 2022 – 2026 | EPLAN 2027+ | 本 Skill 自动适配机制 |
| :--- | :--- | :--- | :--- | :--- |
| **底层运行时** | `.NET Framework 4.x` (`*u.dll`) | `.NET Framework 4.8.1` (`*u.dll`) | `.NET 8` (`*Netu.dll`) | `build.ps1` 自动探测并切换 `csc.exe` / `dotnet build` |
| **条件编译宏** | 自动 `/define:EPLAN_LEGACY_2X` | 无 | `net8.0-windows` | 一套代码跨 2.9 与 2022–2027 零改动编译 |
| **`Backup.Project` 签名** | **12 参数**（必传 `Backup.Medium.Disk`） | **11 参数**（无 `Backup.Medium`） | **11 参数** | `ReleaseVerify.cs` 内置 `#if EPLAN_LEGACY_2X` 双适配 |
| **电位类型枚举** | `DataModel.Pin.PotentialType` | `Base.Enums.PinPotentialType` | 同左 | `minimal_3page_blueprint.cs` 内置别名双适配 |
| **项目模板与公共盘符** | `.ept`（如 `IEC_tpl003.ept`）+ `.zw9`；支持 `C/D/E/F:` 盘 | 主用 `.zw9` | `.zw9` | `preflight_check.ps1` 与 `ProbeSymbols.cs` 自动回退扫描 |
| **部件库与编码** | `.mdb`（走 API `Article.Create`，不直连 OLEDB）；`csc /codepage:65001` | `.alk` / `.adb` | `.alk` / `.adb` | 全版本统一走 `DataModel`/`MasterData` API |
| **许可与降级红线** | 依赖 `License Client 9.1.x`；**不可打开高版本 `.zw1`** | 不可降级回 2.9 | 不可降级 | `preflight_check.ps1` 自动预警 2.x 与 2022+ 同机混装冲突 |

更完整的 2.9 破坏性 API 差异、自定义 `.fn1` 注入、`CommandLineInterpreter` 备选备份参数、活工程 `.lck` 过滤及实机避坑细则见 [`skills/eplan-electrical-schematic/references/eplan-29-compat.md`](./skills/eplan-electrical-schematic/references/eplan-29-compat.md)。

---

## 🏗️ 核心工作流架构

```mermaid
flowchart LR
    A["1. 冻结基线与三张表<br/>页清单/接线表/交付表<br/>老图先拍双基线快照"] --> B["2. 实测探库<br/>Preflight(2.9~2027)<br/>+ ProbeSymbols + ReflectIds"]
    B --> C["3. 图框与身份隔离<br/>EPLAN_CUSTOM_USER<br/>防本机用户名污染"]
    C --> D["4. 原生API建库/重构<br/>build.ps1 自动适配<br/>2.9 / 2022-2026 / 2027+"]
    D --> E["5. 视觉+逻辑+网表核验<br/>Standard 校验 + 网表等价<br/>180DPI 转图 + 元数据复扫"]
    E -->|发现瑕疵/退化| D
    E -->|全部达标| F["6. 独立空目录还原交付<br/>ReleaseVerify.cs + 页清单/器件级PDF门禁<br/>.zw1 备份→独立还原→终版PDF"]
```

---

## ✨ 核心亮点（v2.2.0 实战升级）

- **1. 2.7–2.9 与 2022–2027 全版本原生编译链（非脆弱 GUI 点击）**
  - `build.ps1` + `NativeRunner.cs` 自动识别 `EPLAN 2.7–2.9 (EPLAN_LEGACY_2X)`、`2022–2026 (.NET Framework 4.8.1 *u.dll)` 与 `2027+ (.NET 8 *Netu.dll)`，自动带 `/codepage:65001` 防中文路径乱码，编译错误秒级暴露。
- **2. 已有客户老图改造 / 双层端子排重构防返工体系（🆕 新增专项手册）**
  - 沉淀自真实 EPLAN 2.9 端子排改造返工复盘（[`existing-project-rework.md`](./skills/eplan-electrical-schematic/references/existing-project-rework.md)）：
  - 改前强制拍 **非端子器件连通网表指纹**（`nets_before.txt`）+ **原始校验码基数**（`baseline_check.tsv`）+ **分排物理片数与作者台账**；
  - 严禁把同电位端子盲目拆成“一点一号”导致物理片数暴增；
  - 明确双层端子上/下层 `Level`/`SortCode`/`IsMainTerminal` 与 **“先临时 `IsMainTerminal=true` 再改 `ArticleReferences`”** API 顺序坑、仅下层有线补未放置上层主端子、清空手动跳线索引属性 `20350/20351`、180° 翻转根治 `001-024`、清空 `[3]/[4]` 根治 `001-025`、护住 `TerminalLineupDiagram` 报表页序，并断言**严禁引入新 Error/Warning 增量**（如 `005-039`）。
- **3. 标题栏作者与 PDF 元数据零污染保护（🆕 工具级硬拦截）**
  - `NativeRunner.cs` 原生支持环境变量 `EPLAN_CUSTOM_USER`，在 `app.Init()` 之前覆盖 `app.User`，彻底杜绝本机 Windows 用户名写花全套页面只读属性 `11022`；
  - `ReleaseVerify.cs` 独立空目录还原改用**纯净项目名**，不再带入 `_独立还原核验` 临时后缀污染书签与标题栏；
  - `visual_qa_audit.py` 新增 `--forbid-env-user` 与 **PDF Info 字典 + XMP 元数据深度复扫**。
- **4. 先探库、强库源、零手绘拼凑与零 API 幻觉**
  - **元器件强制库源与官网扒取铁律**：严禁用普通图形 `Line`/`Rectangle`/`Circle` 手绘拼凑任何元器件；所有器件优先使用本机官方符号库/宏库/部件库，缺件先从 **EPLAN Data Portal 或品牌官网**获取原厂 `.edz`/`.ema`/原厂 2D 图档规范封装；官网确无数据时也仅允许按官方手册以 EPLAN 原生 `DeviceBox`/`PLCBox` + 原生连接点构建正规电气对象。
  - 内置 `ProbeSymbols.cs`（自动回退 `.zw9`/`.ept`，实测符号/变体/精确引脚 XY）、`ReflectIds.cs`（反射查本机属性 ID）以及零依赖免费官方 2026/2027 文档检索 CLI `query_eplan_docs.py`。
- **5. 5 重验收闭环 + 页清单 & 器件级 PDF 跳转门禁**
  - `Standard` 校验 + 报错自修复字典（含 `001-010/024/025`、`005-018/025/039`、`007-005/009`、`P007019`、`P005025`）→ `wires.tsv` 网表闭环 → `visual_qa_audit.py` 180 DPI 渲染、碰撞/越框/元数据审计 + AI 逐页目检 → `ReleaseVerify.cs` 双新目录独立还原（拒绝覆盖、拒绝嵌套与路径穿越）→ `page_manifest_gate.py` 页清单门禁 & `pdf_object_gate.py` 器件级跳转坐标门禁（含 EPLAN 2022 标记矩形与可选独立阅图副本 `create_pdf_viewer_copy.py`）。
- **6. 面向小模型也能照做的顺序执行规范**
  - 提供 [`start-here.md`](./skills/eplan-electrical-schematic/references/start-here.md)（冻结三张表 → 样张过关再批量 → 发版四动作）与 [`release-evidence.md`](./skills/eplan-electrical-schematic/references/release-evidence.md)（强制按“通过 / 失败 / 未验证 / 不在范围”留证，不准拿空报告冒充通过）。

---

## 🚀 30 秒快速部署（安全首次安装，绝不静默覆盖旧版）

### 方式 1：让 DeepSeek Harness / Claude Code / Codex 自动部署（最省心）

克隆本仓库（或点击 GitHub 右上角 `Code -> Download ZIP` 解压），把下面这段话直接发给你的 AI Agent（更多实用提示词见 [`PROMPTS.md`](./PROMPTS.md)）：

```text
请严格按照这个目录里的 AGENT_AUTO_DEPLOY.md 自动帮我完成 EPLAN 电气图纸技能的部署与环境体检：
1. 根据当前 Agent 环境运行 deploy.ps1（通用 Agent 用默认 -Target Agents，DeepSeek Harness 用 -Target DeepSeek）；若目标目录已有旧版请先停止并汇报，不要擅自覆盖；
2. 检查并补齐 Python 视觉与 PDF 核验依赖（pypdfium2 pdfplumber pillow numpy pypdf）；
3. 跑完本机 EPLAN 版本体检（2.7–2.9 / 2022–2027）、只读 API 编译冒烟测试以及官方 RAG 文档连通性测试；
4. 先不要擅自安装重型本地 MCP（按 AGENT_AUTO_DEPLOY.md 默认模式即可），输出中文体检报告。
```

### 方式 2：使用通用 `skills` CLI 一键安装

```bash
npx skills add jkdodin2003/eplan-electrical-schematic-skill
```

### 方式 3：手动 PowerShell 安装

```powershell
git clone https://github.com/jkdodin2003/eplan-electrical-schematic-skill.git
cd eplan-electrical-schematic-skill

# 通用 Agent (.agents/skills)
powershell -ExecutionPolicy Bypass -File .\deploy.ps1 -Target Agents -InstallVisualDeps

# 或 DeepSeek Harness (.dsh/skills)
powershell -ExecutionPolicy Bypass -File .\deploy.ps1 -Target DeepSeek -InstallVisualDeps
```

> **安全说明**：`deploy.ps1` 先在临时暂存目录校验全部核心文件 SHA-256 再原子移动，目标目录若已存在技能将拒绝覆盖并提示先备份，防止误毁用户自定义配置。安装完成后**启动新会话**即可通过 `/eplan-electrical-schematic` 触发。

---

## 🤔 需要配置 EPLAN MCP 服务吗？

**默认结论：不需要安装重型本地 MCP！**

- 本地 `eplan-mcp` 默认发布 199 个工具，每轮消耗约 **49,000 tokens** 上下文，强依赖 64 位 `pythonnet` 与 EPLAN 2024–2027 远程端口（`49152`），**且对 EPLAN 2.9 兼容性差**。
- 本 Skill 内置的 **「离线 64 位原生 API 主引擎 + `query_eplan_docs.py`」** 零常驻进程、零端口暴露、通吃 **EPLAN 2.7–2.9 与 2022–2027 全版本**，十几秒即可产出出版级工程。
- 如确有「开着 EPLAN 2025–2027 GUI 窗口实时交互」或挂载远程文档 RAG MCP 需求，请查阅 [`optional-mcp/MCP_DECISION_AND_SETUP.md`](./optional-mcp/MCP_DECISION_AND_SETUP.md) 与 [`optional-mcp/dsh_rag_mcp_snippet.yml`](./optional-mcp/dsh_rag_mcp_snippet.yml)。

---

## 📂 仓库结构一览

```text
eplan-electrical-schematic-skill/
├── README.md                                  # 项目说明主页（2.7–2.9 & 2022–2027）
├── LICENSE                                    # MIT 开源许可证
├── AGENT_AUTO_DEPLOY.md                       # AI Agent 自部署执行剧本
├── PROMPTS.md                                 # 新建出图 / EPLAN 2.9 / 老图改造防返工提示词
├── deploy.ps1                                 # 安全不覆盖安装 + 环境体检 + 编译冒烟脚本
├── optional-mcp/                              # 可选 MCP 评估与 DSH 配置片段
│   ├── MCP_DECISION_AND_SETUP.md
│   └── dsh_rag_mcp_snippet.yml
├── tests/                                     # 本地无 EPLAN 自动化回归测试套件
│   ├── ReleaseVerifyStub.cs                   # 2.9 (EPLAN_LEGACY_2X) & 2022+ 双模式桩测试
│   ├── test_page_manifest_gate.py             # 页清单与目录链接回归测试
│   ├── test_pdf_object_gate.py                # 器件级 PDF 跳转坐标正负样例测试
│   ├── test_eplan_native_link_gate.py         # EPLAN 2022 原生标记矩形链接测试
│   ├── test_viewer_copy.py                    # 独立阅图副本生成与护栏测试
│   ├── test_viewer_roundtrip.py               # 独立阅图副本闭环复验测试
│   └── test_visual_qa_metadata.py             # PDF Info/XMP 元数据与本机用户名拦截测试
└── skills/
    └── eplan-electrical-schematic/
        ├── SKILL.md                           # 核心调度技能与工程红线 (v2.2.0)
        ├── LICENSE_AND_CREDITS.md             # 许可证与开源社区致谢
        ├── references/                        # 10 份按需加载专项手册
        │   ├── start-here.md                  # 小模型顺序上手：冻结三张表 → 样张 → 发版
        │   ├── release-evidence.md            # 发版前证据表与最小交接模板
        │   ├── eplan-29-compat.md             # 🆕 EPLAN 2.7–2.9 兼容规范与实战踩坑全集
        │   ├── existing-project-rework.md     # 🆕 已有老图改造与端子排重构防返工手册
        │   ├── architecture-and-api.md        # 2.7–2.9 & 2022–2027 架构、锁、DXF 与宏
        │   ├── symbol-routing-and-standards.md# 实测符号库、拓扑、GB相色与图框网格
        │   ├── layout-aesthetics-and-collision.md # 出版级排版、NoLabels+Undock、避障回归
        │   ├── verification-and-pitfalls.md   # 5 重验收与全版本报错自修复字典
        │   ├── pdf-object-verification.md     # 器件级 PDF 跳转坐标与独立阅图副本规范
        │   └── actions-parts-and-3d.md        # Actions、部件库 XML、3D 空间与 Remoting
        ├── scripts/                           # 12 个拿来即用的工程工具链
        │   ├── preflight_check.ps1            # 2.7–2.9 & 2022–2027 环境体检 + 混装冲突预警
        │   ├── build.ps1                      # 自动匹配 2.9 (EPLAN_LEGACY_2X) / 2022–2026 / 2027+
        │   ├── NativeRunner.cs                # 无头原生启动壳（STAThread + EPLAN_CUSTOM_USER + 锁）
        │   ├── ProbeSymbols.cs                # 符号名/变体/精确引脚坐标探针（支持 .zw9/.ept）
        │   ├── ReflectIds.cs                  # EPLAN API 属性 ID 与成员反射探针
        │   ├── query_eplan_docs.py            # 零依赖免费官方 2026/2027 文档 RAG CLI
        │   ├── make_gb_a3_frame.py            # 中文国标 GB/IEC A3 图框 (.fn1) 生成器
        │   ├── ReleaseVerify.cs               # .zw1 备份 -> 空目录独立还原 -> 0错0警终验
        │   ├── visual_qa_audit.py             # 180DPI 转图 + 碰撞/越框 + PDF Info/XMP 审计
        │   ├── page_manifest_gate.py          # 页清单、页序与链接落地页独立门禁
        │   ├── pdf_object_gate.py             # 器件级 PDF 跳转坐标 & EPLAN 2022 标记校验
        │   └── create_pdf_viewer_copy.py      # 可选：为批准链接生成标准 /XYZ 独立阅图副本
        └── examples/
            └── minimal_3page_blueprint.cs     # 兼容 2.9 与 2022+ 的脱敏三页工业原理图骨架
```

---

## 🧪 本地回归验证

克隆后即使本机尚未安装 EPLAN，也可在仓库根目录一键跑完全部 Python 门禁回归（`pypdf` + `reportlab`）：

```powershell
python -m unittest discover -s tests -v
```

---

## 🌐 工业自动化 AI 开源生态全家桶（`jkdodin2003`）

| 开源项目 | 领域与核心能力 |
| :--- | :--- |
| **[`eplan-electrical-schematic-skill`](https://github.com/jkdodin2003/eplan-electrical-schematic-skill)**（本仓库） | EPLAN Electric P8（2.7–2.9 & 2022–2027）原生 API 电气图纸与老图改造技能 |
| **[`autocad-electrical-schematic-skill`](https://github.com/jkdodin2003/autocad-electrical-schematic-skill)** | AutoCAD / ACADE（2020–2027+）无头电气原理图、改图与柜体布局技能 |
| **[`inovance-autoshop-mcp`](https://github.com/jkdodin2003/inovance-autoshop-mcp)** | 汇川 PLC（H5U/Easy/H3U）零界面无头 MCP + 原厂编译 + HMI 点表导出 |
| **[`xinje-automation-mcp`](https://github.com/jkdodin2003/xinje-automation-mcp)** | 信捷 PLC（XDPPro 梯形图/C/ST）与 TouchWin 触摸屏（`.txp`）无头双 MCP |
| **[`proface-gpproex-mcp`](https://github.com/jkdodin2003/proface-gpproex-mcp)** | 普洛菲斯 Pro-face GP-Pro EX（`.prx`/`.prxe`）231 机型无头 HMI MCP |
| **[`ai-ics-guide`](https://github.com/jkdodin2003/ai-ics-guide)** | AI 工控实战向导桌面软件：勾选上述工控 MCP/Skill 一键生成部署提示词与 SOP |

---

## 🤝 致谢与声明

- EPLAN 2022–2027 跨代运行时（`.NET 8 *Netu`）、脚本引擎 C# 5 避坑机制、部件库 XML 及免费公开文档检索端点参考了优秀的 MIT 开源社区项目 [`Canary-ECAD/eplan-scripting-skill`](https://github.com/Canary-ECAD/eplan-scripting-skill) 与 [`Canary-ECAD/eplan-mcp`](https://github.com/Canary-ECAD/eplan-mcp)（Copyright (c) 2025 Christian D. Lopez）。
- EPLAN 2.7–2.9 离线启动与经典 Action 模式吸收参考了 [`Suplanus/Suplanus.Sepla`](https://github.com/Suplanus/Suplanus.Sepla) 与 [`Suplanus/EPLAN-Scripting`](https://github.com/Suplanus/EPLAN-Scripting) 的社区经验。
- 本项目为独立开源工程技能配置，与 EPLAN GmbH & Co. KG 无任何关联。如果这个 Skill 帮到了你或你的团队，欢迎点个 **Star ⭐** 支持！
