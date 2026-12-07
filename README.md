# ⚡ EPLAN Electric P8 AI 工业级电气图纸技能 (Skill v2.0)

> **让 DeepSeek Harness / Claude Code / Codex / Antigravity 直接画出「IEC/GB 标准、0 Errors / 0 Warnings、出版级零碰撞排版、可独立还原 `.zw1`」的原生 EPLAN Electric P8 (2022–2027) 电气工程！**

[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](./LICENSE)
[![EPLAN Support](https://img.shields.io/badge/EPLAN%20P8-2022%20--%202027-success.svg)](#)
[![Compatible Agents](https://img.shields.io/badge/Agents-DeepSeek%20Harness%20%7C%20Claude%20Code%20%7C%20Codex%20%7C%20Antigravity-orange.svg)](#)

---

## 🎯 为什么普通 AI 画 EPLAN 图纸总是惨不忍睹？

大多数通用 AI Agent 在没有强工程约束时，操作 EPLAN 会出现 5 大典型翻车：
1. **用普通 `Line` 画假导线**：看起来像条线，EPLAN 里完全没有真实连接、没有网表、没有线号。
2. **盲猜符号名与引脚坐标**：导致导线斜飞、引脚接错、或者踩中 EPLAN 静默编译失败（`CS####`）以为卡死。
3. **文字糊成一团**：放任 EPLAN 默认停靠属性标签（Docked Text），设备号、额定值、线号、操作柄全部互相压线。
4. **校验满屏红叉黄警**：`007-009`（线圈无匹配触点）、`007-019`（单点超 2 线）、缺少端子排定义、PE 电位冲突、导出符号全发蓝。
5. **画完草稿就交差**：从不转图自检，也不验证 `.zw1` 打包到别人电脑上能否还原。

**本 Skill 彻底解决以上全部痛点！** 它融合了**一线工业 EPLAN 0 错 0 警实战制图体系**与 **GitHub 标杆开源社区（[`Canary-ECAD/eplan-scripting-skill`](https://github.com/Canary-ECAD/eplan-scripting-skill)）的 EPLAN 2022–2027 跨代生产规范**，把 AI 调教为严格遵守工艺纪律的高级电气 CAD 自动化工程师。

---

## 🏗️ 核心工作流架构

```mermaid
flowchart LR
    A["1. 需求拆解<br/>页码/BOM/电位表"] --> B["2. 实测探库<br/>Preflight + ProbeSymbols<br/>+ ReflectIds + RAG"]
    B --> C["3. 国标图框<br/>make_gb_a3_frame.py<br/>1..10 / A..F 网格对齐"]
    C --> D["4. 原生API建库<br/>build.ps1 (2022-2027)<br/>菊花链 + 去蓝 + 精排"]
    D --> E["5. 视觉与逻辑迭代<br/>Standard 0错0警<br/>180DPI 转图逐页目检"]
    E -->|发现瑕疵| D
    E -->|全部完美| F["6. 独立还原交付<br/>ReleaseVerify.cs<br/>.zw1 备份→空目录还原→终版PDF"]
```

---

## ✨ 十大核心特性（融合实战 + 开源精华）

- **离线 64 位原生 API 主引擎（非脆弱 GUI 点击）**：通过 `NativeRunner.cs` + `build.ps1` 自动识别本机 **EPLAN 2022–2026（`.NET Framework 4.8.1 *u.dll`）** 与 **EPLAN 2027+（`.NET 8 *Netu.dll`）**，编译错误当场暴露、10 秒生成整套多页原生工程。
- **先探库后制图，零 API 幻觉**：内置 `ProbeSymbols.cs`（实测符号/变体/精确引脚 XY）、`ReflectIds.cs`（反射查本机属性 ID）以及免 Key 零依赖的官方 2026/2027 文档检索 CLI `query_eplan_docs.py`。
- **自动连线零报错五大铁律**：
  - T 型分支强制 `TLRU`/`TLRO` 变体 `0` + `POINT_WIRING` 菊花链（消除 `007-019`）；
  - 线圈 `IsMainFunction=true` 与触点 `false` 闭环配对（消除 `007-009`）；
  - 热继电器 `FT3` 引脚 `1/3/5` 显式设为 `Wireing`、隐藏「端子排定义」、PE 端子切 PE 功能定义；
  - 图层 `100..499` 默认蓝色清洗为黑色、缺失 CDP 兜底补 `CDPNG`。
- **出版级视觉美学与国标图框对齐**：
  - 每放元件先 `NoLabels()` 隐藏默认杂乱标注，再 `UndockText()` 按 4mm/8mm 模数坐标精排；
  - 实测高辨识度 GB 相色（L1 深金黄 `52` / L2 绿 `92` / L3 红 `1` / N 蓝 `5` / PE `94`），触点映像下置 0V 蓝线下方独立走廊；
  - `make_gb_a3_frame.py` 生成的中文国标 `.fn1` 图框保证 `A261/A262/A263` 与边框 `1..10 / A..F` 物理 100% 重合。
- **5 重交付验收闭环**：`Standard` 0 错 0 警 → `wires.tsv` 网表核对 → `visual_qa_audit.py` 自动扫描文字碰撞/越框/残留词 + 转 180 DPI 高清 PNG → AI 逐页目检精修 → `ReleaseVerify.cs` 打包 `.zw1` 并在全新空目录独立还原复验通过后导出交付 PDF。
- **附带 EPLAN 2022–2027 生产避坑字典**：涵盖 C# 5 脚本静默编译失败、防误关用户工程（不用 `XPrjActionProjectClose`）、旧版本工程静默升级、部件库 `22009 ARTICLE_NOTE` 陷阱、Pro Panel 3D 反射配方等。

---

## 🚀 30 秒快速部署（支持 AI 自己部署自己！）

### 方式 1：让 DeepSeek Harness / Claude Code / Codex 自动部署（最省心）

克隆本仓库（或直接点击 GitHub 右上角 `Code -> Download ZIP` 解压），然后把下面这段话直接发给你的 AI Agent（完整话术见 [`PROMPTS.md`](./PROMPTS.md)）：

```text
请严格按照这个目录里的 AGENT_AUTO_DEPLOY.md 自动帮我完成 EPLAN 电气图纸技能的部署与环境体检：
1. 执行 deploy.ps1 将 skills/eplan-electrical-schematic 安装到 ~/.dsh/skills/ 和 ~/.agents/skills/；
2. 检查并补齐 Python 视觉质检依赖（pypdfium2 pdfplumber pillow numpy）；
3. 跑完本机 EPLAN 版本体检、只读 API 编译冒烟测试以及云端官方 RAG 文档连通性测试；
4. 先不要擅自安装重型本地 MCP（按 AGENT_AUTO_DEPLOY.md 默认模式即可），输出中文体检报告。
```

### 方式 2：使用通用 `skills` CLI 一键安装

```bash
npx skills add jkdodin2003/eplan-electrical-schematic-skill
```

### 方式 3：手动 PowerShell 一键安装

```powershell
git clone https://github.com/jkdodin2003/eplan-electrical-schematic-skill.git
cd eplan-electrical-schematic-skill
powershell -ExecutionPolicy Bypass -File .\deploy.ps1 -InstallVisualDeps
```

安装完成后**重启 DeepSeek Harness / Agent 会话**，即可通过 `/eplan-electrical-schematic` 或直接描述电气画图需求自动触发！

---

## 🤔 需要配置 EPLAN MCP 服务吗？

**默认结论：不需要安装重型本地 MCP！**

经过对 `Canary-ECAD/eplan-mcp` 源码与 DeepSeek Harness 上下文机制的实测对比：
- 本地 `eplan-mcp` 默认发布 199 个工具，每轮会吃掉约 **49,000 tokens** 的 schema 上下文，强依赖 64 位 `pythonnet` 环境与 EPLAN 2024–2027 远程访问端口（`49152`），而且不包含出图美学与验收规则。
- 本 Skill 内置的 **「离线 64 位原生 API 主引擎 + 零依赖 `query_eplan_docs.py`」** 零常驻进程、零端口暴露、兼容 **EPLAN 2022–2027 全版本**，10 秒即可生成出版级 0 错 0 警工程。

> 如确有「开着 EPLAN 2025–2027 GUI 窗口实时交互」或「直接挂载远程文档 RAG MCP」需求，请查阅随包附带的 [`optional-mcp/MCP_DECISION_AND_SETUP.md`](./optional-mcp/MCP_DECISION_AND_SETUP.md) 与 [`optional-mcp/dsh_rag_mcp_snippet.yml`](./optional-mcp/dsh_rag_mcp_snippet.yml)（内含限制上下文的 `discovery` 安全接入模板）。

---

## 📂 仓库结构一览

```text
eplan-electrical-schematic-skill/
├── README.md                                  # 项目说明主页
├── LICENSE                                    # MIT 开源许可证
├── AGENT_AUTO_DEPLOY.md                       # AI Agent 自部署执行剧本
├── PROMPTS.md                                 # 开箱即用的调教与出图提示词
├── deploy.ps1                                 # 一键安装 + 环境体检 + 编译冒烟脚本
├── optional-mcp/                              # 可选 MCP 评估与 DSH 配置片段
│   ├── MCP_DECISION_AND_SETUP.md
│   └── dsh_rag_mcp_snippet.yml
└── skills/
    └── eplan-electrical-schematic/
        ├── SKILL.md                           # 核心调度技能与十条工程红线
        ├── LICENSE_AND_CREDITS.md             # 许可证与开源社区致谢
        ├── references/                        # 5 份按需加载专项手册
        │   ├── architecture-and-api.md        # 2022–2027 架构、事务锁、DXF 与宏
        │   ├── symbol-routing-and-standards.md# 实测符号库、菊花链拓扑、GB相色与图框
        │   ├── layout-aesthetics-and-collision.md # 排版美学、NoLabels+Undock、自动避障
        │   ├── verification-and-pitfalls.md   # 5 重验收与 007-009/007-019/C#5 避坑表
        │   └── actions-parts-and-3d.md        # Actions、部件库 XML、3D 空间与 Remoting
        ├── scripts/                           # 9 个拿来即用的工程工具链
        │   ├── preflight_check.ps1            # 全本机 EPLAN 版本/模板/Python 体检
        │   ├── build.ps1                      # 2022–2027 自动匹配 csc / dotnet 编译运行器
        │   ├── NativeRunner.cs                # 无头原生启动壳（STAThread + NoInlining + 锁）
        │   ├── ProbeSymbols.cs                # 符号名/变体/精确连接点偏移探针
        │   ├── ReflectIds.cs                  # EPLAN API 属性 ID 与成员反射探针
        │   ├── query_eplan_docs.py            # 零依赖免费官方 2026/2027 文档 RAG CLI
        │   ├── make_gb_a3_frame.py            # 中文国标 GB/IEC A3 图框 (.fn1) 生成器
        │   ├── ReleaseVerify.cs               # .zw1 备份 -> 空目录独立还原 -> 0错0警终验
        │   └── visual_qa_audit.py             # 180DPI 转图 + 文字碰撞/越框/像素对比审计
        └── examples/
            └── minimal_3page_blueprint.cs     # 脱敏 0 错 0 警三页工业原理图黄金代码骨架
```

---

## 🤝 致谢与声明

- EPLAN 2022–2027 跨代运行时（`.NET 8 *Netu`）、脚本引擎 C# 5 避坑机制、部件库 XML 及免费公开文档检索端点参考了优秀的 MIT 开源社区项目 [`Canary-ECAD/eplan-scripting-skill`](https://github.com/Canary-ECAD/eplan-scripting-skill) 与 [`Canary-ECAD/eplan-mcp`](https://github.com/Canary-ECAD/eplan-mcp)（Copyright (c) 2025 Christian D. Lopez）。
- 本项目为独立开源工程技能配置，与 EPLAN GmbH & Co. KG 无任何关联。如果这个 Skill 帮到了你或你的团队，欢迎点个 **Star ⭐** 支持！
