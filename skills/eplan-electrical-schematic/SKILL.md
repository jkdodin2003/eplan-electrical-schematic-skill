---
name: eplan-electrical-schematic
description: >-
  终极融合版 EPLAN Electric P8 (2022–2027) 工业级电气图纸设计与自动化工程技能。
  深度整合「离线 64 位原生 API 出版级出图与 5 重零错误验收体系」与「GitHub 标杆社区 Canary-ECAD 跨版本/避坑/部件库/Actions/3D 规范」。
  内置环境体检、先探库后画图、免费官方 2026/2027 文档 RAG 检索、IEC/GB 原生符号与菊花链自动连线拓扑、
  中文国标图框网格对齐、防压线精排、Standard 0错0警、.zw1 独立还原验证及 PDF 逐页视觉审查闭环。
whenToUse: >-
  当用户要求使用 EPLAN Electric P8 (2022–2027) 绘制、重构、转绘、修改、校验或导出电气原理图、
  主回路/控制回路、PLC I/O、配电系统图、封面目录、端子排、部件库批量处理、3D 安装空间、.zw1 备份包或标准电气 PDF 时立即调用本技能。
user-invocable: true
disable-model-invocation: false
---

# EPLAN Electric P8 工业级电气图纸与自动化终极技能 (v2.0)

本技能融合了**一线工业 0 错 0 警实战制图体系**与 **GitHub 标杆开源社区（`Canary-ECAD/eplan-scripting-skill`）的 EPLAN 2022–2027 全版本工程规范**，用于把 DeepSeek Harness 等 AI Agent 调教为高级电气 CAD 自动化工程师。

---

## 一、快速决策路由：先选对执行路线，再选对文档

### 1.1 按任务类型选择执行引擎（严禁选错路线）

| 任务场景 | 推荐路线 | 原因 |
| :--- | :--- | :--- |
| **从零绘制 / 重构 / 批量生成整套电气原理图、封面、图框、校验与 `.zw1` 交付**（95% 场景） | **主引擎：离线 64 位原生 API EXE**（`scripts/build.ps1` + `scripts/NativeRunner.cs`） | 强类型编译秒级报错、全量访问 `DataModel`/`HEServices`/`MasterData`、10 秒可生成 3~32 页原生 0 错 0 警图纸、零弹窗、零 MCP 依赖 |
| **无 API 许可证 / 仅允许在已打开的 EPLAN 内跑轻脚本 / 扩展菜单** | **备选：EPLAN 内嵌脚本 + 运行时反射**（见 [`references/architecture-and-api.md`](./references/architecture-and-api.md)） | 用 `AppDomain.CurrentDomain.GetAssemblies()` 扫描 `FindType()` 绕开脚本 `CS0234` 限制，严守 C# 5 语法底线并通过 `SysMessagesCollection` 捕获编译错误 |
| **用户明确要求边看已打开的 EPLAN 2025–2027 GUI 边做实时交互微调** | **可选增强：按需接入本地 `eplan-mcp` (`discovery` 模式)** | 详见随包文档 `optional-mcp/MCP_DECISION_AND_SETUP.md`；未配置时默认不强依赖 |

### 1.2 遇到未知符号 / API / Action / 报错码时的查询优先级（严禁凭记忆瞎猜！）

1. **第一优先：实测本机 EPLAN** —— 运行 [`scripts/ProbeSymbols.cs`](./scripts/ProbeSymbols.cs) 查本机真实符号名/变体/引脚坐标，运行 [`scripts/ReflectIds.cs`](./scripts/ReflectIds.cs) 查本机真实 `Properties.*` 与成员签名。
2. **第二优先：查免费官方 EPLAN 2026/2027 文档 RAG** —— 运行 [`scripts/query_eplan_docs.py`](./scripts/query_eplan_docs.py)（精确查 Action/类名/错误码用 `--mode keyword` 命中 2027 FTS5 索引；模糊查功能/参数用 `--mode semantic` 命中 2026 语义索引，无需 API Key，无 MCP 进程开销）。
3. **第三优先：查本技能 `references/` 手册** —— 按下文第四节按需读取对应专题，绝不靠大脑幻觉拼写 API！

---

## 二、十条不可违背的工程红线（反偷懒 / 防翻车 / 防误伤）

1. **禁止用普通图形直线（`Line`）冒充电气连线**：原理图导线必须全部由真实符号（`IEC_symbol`/`IEC_single_symbol`）+ 路由节点（`SPECIAL`: `CO`, `TLRU`, `TLRO`, `PCP`, `BP`）经 `new Generate().Connections(project)` 自动计算生成。
2. **禁止盲猜符号名、变体号、引脚坐标或 Action 参数**：动工前必须先跑 `preflight_check.ps1`、`ProbeSymbols.cs`、`ReflectIds.cs` 或 `query_eplan_docs.py`。注意按整数 ID 遍历符号库时 `SymbolId` 是稀疏不连续的，缺失必须 `continue` 而非 `break`。
3. **严格匹配本机 EPLAN 运行时（2022–2026 vs 2027）**：
   - **EPLAN 2022–2026** 运行在 **.NET Framework 4.8.1**，托管程序集为 `Eplan.EplApi.*u.dll`；
   - **EPLAN 2027+** 运行在 **.NET 8**，托管程序集为 `Eplan.EplApi.*Netu.dll`（同目录 `*u.dll` 是 native twin，绝不可引用或硬编码加载！）。`scripts/build.ps1` 已自动识别并切换编译链。
4. **绝对禁止覆盖或误关用户原工程**：
   - 修改已有项目时必须先克隆到独立工作副本再动工；
   - 切勿使用受 GUI 焦点影响的 `XPrjActionProjectClose`（多选时会把用户真实工程一起关掉！），必须按 `ProjectLinkFilePath` 从 `ProjectManager.OpenProjects` 精确匹配后调用 `project.Close()`。
5. **禁止放任 EPLAN 默认停靠属性文字**：每放一个符号/端子/断点/CDP，必须先 `NoLabels(sr)` 全部隐藏，再对需要显示的属性先 `UndockText()` 后设置精确 `(dx, dy, height, align)`，从根源杜绝文字压线与重叠。
6. **母线 T 节点必须启用菊花链点布线（`POINT_WIRING`）**：中间分支放 `TLRU`/`TLRO` 变体 `0` + `SymbolWiringType = POINT_WIRING`，末端支路改用拐角 `CO`，保证单引脚 ≤ 2 线，根除 `007-019` 报错。
7. **逻辑对象必须严格闭环**：线圈 `IsMainFunction = true`，配套触点 `IsMainFunction = false` 且同标号（根治 `007-009`）；每个端子排同步建隐藏「端子排定义」主功能；PE 端子切 PE 功能定义；热继电器 `FT3` 引脚 `1/3/5` 设为 `Pin.ConnPointType.Wireing`；线圈 `ContactImage` 关闭 `AutoAlign` 并放到蓝色 `0V` 母线下方独立走廊；Layer `100..499` 默认蓝色统一洗为黑色。
8. **严守 `Dispose`、事务锁与错误透传纪律**：
   - 一切写入必须在 `using (new LockingStep())` 内，一切操作严格串行（禁止并发打同一个 EPLAN 实例）；
   - `ActionCallingContext` / `EplanRemoteClient` 等必须 `using`/`finally` 释放；
   - 禁止空 `catch {}`；调用 Action 失败后直接读取 `acc.GetException()` 与 `acc.SysMessages`，**绝不盲目重跑破坏性操作**（如 `restore` 返回 `false` 时可能已覆盖文件！）。
9. **图框网格必须与 EPLAN 跨页参考物理对齐**：用 [`scripts/make_gb_a3_frame.py`](./scripts/make_gb_a3_frame.py) 生成的中文国标 A3 图框必须满足 `A261 = 10×40mm`、`A262 = 6×43.5mm`、`A263 = 10/25`，并绑定动态页名 `11011` 与页码 `11012`。
10. **禁止“画完初稿直接交差”——必须过 5 重验收关**：
    - ① `Check().VerifyProject(p, "Standard")` 强制 **0 Errors / 0 Warnings**；
    - ② 导出 `wires.tsv` 做电气网表与线号闭环复核；
    - ③ `scripts/visual_qa_audit.py` 自动扫描图幅尺寸、文字重叠、越框、禁用模板残字并渲染 180 DPI 高清 PNG；
    - ④ **AI 必须逐页视觉审查 PNG**，发现任何压线、拥挤、偏移立刻调坐标重跑（通常 2~3 轮精修）；
    - ⑤ 运行 `scripts/ReleaseVerify.cs` 完成 `.zw1` 备份 → 全新空目录独立还原 → 还原后 `Standard` 0 错 0 警 → 导出最终交付 PDF（并可选像素级对比 0 差异）。

---

## 三、标准六阶段作业流程（强制状态机）

1. **阶段 1 · 需求拆解与架构表**：列出页码规划（`/1` 封面目录与参数、`/2` 主回路、`/3` 安全链与控制回路、`/4+` PLC I/O/端子/报表）、完整元器件选型清单（含型号参数）与电位/线号表，确认安全联锁与线圈触点 100% 配对。
2. **阶段 2 · 环境体检与探库零幻觉**：
   - 运行 `powershell -ExecutionPolicy Bypass -File scripts/preflight_check.ps1` 确认本机 EPLAN 版本、模板/图框/宏真实路径与 Python 视觉库；
   - 运行 `scripts/build.ps1 -Module ProbeSymbols` 实测所需符号变体和精确连接点坐标；有疑问时用 `ReflectIds.cs` 或 `scripts/query_eplan_docs.py` 核实。
3. **阶段 3 · 国标图框与毫米网格规划**：
   - 用 `scripts/make_gb_a3_frame.py --install-to-eplan` 生成并注册本项目专属中文国标 A3 `.fn1` 图框；
   - 按 [`references/layout-aesthetics-and-collision.md`](./references/layout-aesthetics-and-collision.md) 锁定 4mm/8mm 模数坐标表，确保待相连连接点严格共线（误差 `0 mm`）。
4. **阶段 4 · 编写 C# 生成器并首轮建库**：
   - 以 [`examples/minimal_3page_blueprint.cs`](./examples/minimal_3page_blueprint.cs) 为骨架编写项目 `BuildProject.cs`，通过 `scripts/build.ps1` 编译执行，产出 `.elk/.edb`、`wires.tsv`、`eplan-check.tsv` 与初版彩色 PDF。
5. **阶段 5 · 自动校验 + 逐页看图精修（核心分水岭）**：
   - 依据 [`references/verification-and-pitfalls.md`](./references/verification-and-pitfalls.md) 将 `eplan-check.tsv` 归零至 **0 Errors / 0 Warnings**；
   - 运行 `python scripts/visual_qa_audit.py <draft.pdf> --out-dir qa_pngs --format A3`；
   - 逐页打开审阅 PNG，修掉每一处字线碰撞、操作柄撞字、电缆杠压线号、间距不匀问题后重跑。
6. **阶段 6 · 独立还原终验与交付**：
   - 运行 `scripts/build.ps1 -Module ReleaseVerify -JobArgs ...` 完成 `.zw1` 备份 → 独立空目录还原 → 还原工程 0 错 0 警强断言 → 导出最终交付级彩色 PDF；
   - 汇报交付路径、页数、功能数、自动连线数、`Standard` 校验结果与逐页预览。

---

## 四、按需查阅专项手册（Progressive Disclosure）

| 遇到的问题 / 任务阶段 | 查阅文件 |
| :--- | :--- |
| 离线原生 API 启动壳、EPLAN 2022–2027 (`.NET Framework` vs `.NET 8 *Netu`) 适配、无 API 许可脚本反射方案、DXF 底图、项目宏与报表 | [`references/architecture-and-api.md`](./references/architecture-and-api.md) |
| 实测 IEC/SPECIAL 符号速查表、稀疏 SymbolId 遍历坑、菊花链 T 节点、GB 相色笔宽、国标 `.fn1` 图框网格对齐 | [`references/symbol-routing-and-standards.md`](./references/symbol-routing-and-standards.md) |
| 出版级排版规范、`NoLabels + UndockText` 定位、A3 黄金坐标表、字号层级、母线线号去重与高密度自动避障算法 | [`references/layout-aesthetics-and-collision.md`](./references/layout-aesthetics-and-collision.md) |
| 5 重验收闭环 + EPLAN 报错自修复字典（`007-009`/`007-019`）+ 社区实测 12 大生产陷阱（C#5、静默编译错、伪异步挂死、误关项目、旧版升级） | [`references/verification-and-pitfalls.md`](./references/verification-and-pitfalls.md) |
| 常用 EPLAN Actions 参数速查、部件库 `XPamExportXml` 批量维护（`22009 ARTICLE_NOTE` 坑）、Pro Panel 3D 安装空间与 Remote Client 速查 | [`references/actions-parts-and-3d.md`](./references/actions-parts-and-3d.md) |
| 脱敏 0 错 0 警三页工业电气原理图参考代码骨架 | [`examples/minimal_3page_blueprint.cs`](./examples/minimal_3page_blueprint.cs) |
