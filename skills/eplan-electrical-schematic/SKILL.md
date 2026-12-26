---
name: eplan-electrical-schematic
description: >-
  当用户要求用 EPLAN Electric P8 新建、转换、修改、校验或交付原生电气图纸、PLC I/O、端子排、BOM、.zw1 工程包或电气 PDF 时使用。也适用于已有 EPLAN 工程返工、跨版本还原或最终交付复核。所有元器件强制使用本机官方符号库/部件库/宏库或 EPLAN Data Portal/品牌官网原厂数据，严禁用普通线条/方框手绘拼凑替代。
user-invocable: true
disable-model-invocation: false
---
# EPLAN Electric P8 电气图纸与自动化技能 (v2.2.0)

**全面支持 EPLAN Electric P8 2.7–2.9 SP1 与 2022–2027 全版本。** **开工先读 [小模型也能照做](references/start-here.md)，改已有客户老图/优化端子排先读 [已有工程改图与端子排重构防返工手册](references/existing-project-rework.md)，发版前填写 [发版前证据表](references/release-evidence.md)。** 要求 PDF 精确跳到器件时，必须执行 [器件级 PDF 核验](references/pdf-object-verification.md)。只跳到正确页不能算通过。先冻结独立期望表，新模板、批量或高风险变更先做代表性样张；不要用“编译成功”替代接线、页号及还原复核。无匹配版本或缺工程依据时，只交规划/草稿，不猜型号、端子或安全逻辑。

---

## 先区分工程要求与参考做法

**验收约束交付结果，不限制模型实现路线。** 图框、网格、排版、样例、工具、代码和步骤是可选参考。按批准的项目规范、实际 EPLAN 版本和可用权限，灵活使用或组合原生 API、项目宏、脚本、MCP 或人工编辑。非默认路线有同等可核验证据就可通过，不为换做法重复返工。客户指定标准优先。小改先核受影响页和引用；新模板、批量或高风险变更先做代表页。

**模板与工程依据。** 客户有批准模板时，使用正确版本，继承图框、编号、格式与明确约定；模板和示例的旧项目内容不构成设计依据。没有客户模板时，选目标 EPLAN 版本可用、符合项目所在地适用标准（如适用的 GB/IEC 及项目规范）的原生模板、符号库和制图规则，记录采用版本，不能猜选型、保护参数或安全逻辑。模板、需求与适用的强制标准冲突时，标出并交工程负责人确认。

**不交半成品。** 开工从批准范围列出适用的主回路、控制/安全、PLC I/O、端子、电缆、线号/位号/电位、器件交叉引用、BOM 和必要报表。不能漏项，也不强加不在范围的页面。发版以实际交付工程、同修订的 PDF 与独立期望表逐项核对：查假连线、悬空/错接、端子及地址错配、跨页错跳；逐页看压线、撞字、缺字、越框。电气设计安全及现场验收与软件检查分开；未经工程签审或现场复核，不称为可施工。此原则对所有调用本 Skill 的 Agent 一致。

**交付前做一次双向检查。** 不得仅因未用默认 A3、布局、脚本或步骤而判失败，也不得因“自由发挥”绕过验收。按独立批准资料核原生连线、位号、端子、线号、电位、跨页引用和在范围内的 I/O/BOM；检查终版无缺字、碰撞、越框或旧模板残留，完成约定的备份还原及 PDF 核验。有缺陷则失败；缺依据或证据标未验证，不宣称通过。不猜安全逻辑，不覆盖用户原工程。

---

## 一、快速决策路由：按项目选路线

### 1.1 按任务类型选择执行引擎（可用等效路线）

| 任务场景 | 推荐路线 | 原因 |
| :--- | :--- | :--- |
| **从零绘制 / 重构 / 批量生成整套电气原理图、封面、图框、校验与 `.zw1` 交付（2.7–2.9 / 2022–2027）** | **主引擎：离线 64 位原生 API EXE**（`scripts/build.ps1` + `scripts/NativeRunner.cs`） | 强类型编译秒级报错、全量访问 `DataModel`/`HEServices`/`MasterData`、自动识别 `EPLAN_LEGACY_2X` 与 `.NET 8 *Netu`，不依赖桌面 MCP |
| **已有客户 `.zw1` 改图 / 双层端子排优化 / 跨接桥与报表整理** | **离线原生 API + 双基线门禁**（必读 [`references/existing-project-rework.md`](./references/existing-project-rework.md)） | 先冻结改前非端子连通网表、原警告基数、分排物理片数与原图作者标识（设 `EPLAN_CUSTOM_USER`），杜绝拆多片数、乱页序、引入新警告或写花标题栏 |
| **无 API 许可证 / 仅允许在已打开的 EPLAN 内跑轻脚本 / 扩展菜单** | **备选：EPLAN 内嵌脚本 + 运行时反射**（见 [`references/architecture-and-api.md`](./references/architecture-and-api.md)） | 用 `AppDomain.CurrentDomain.GetAssemblies()` 扫描 `FindType()` 绕开脚本 `CS0234` 限制，严守 C# 5 语法底线并通过 `SysMessagesCollection` 捕获编译错误 |
| **用户明确要求边看已打开的 EPLAN 2025–2027 GUI 边做实时交互微调** | **可选增强：按需接入本地 `eplan-mcp` (`discovery` 模式)** | 详见随包文档 `optional-mcp/MCP_DECISION_AND_SETUP.md`；未配置时默认不强依赖 |

### 1.2 遇到未知符号 / API / Action / 报错码时的查询优先级（严禁凭记忆瞎猜！）

1. **使用原生逻辑连接**：不得以普通图线冒充电气连线。可用已验证的符号、宏或路由机制，用原生网表核对实际位号、连接点、端子与电位。
2. **不猜符号、针脚或 API**：用本机探针、官方版本文档或已验证库确认，不要求把列举脚本全部跑一遍。枚举稀疏符号 ID 时遇空值不要提前终止。
3. **第三优先：查本技能 `references/` 手册** —— 按下文第四节按需读取对应专题，绝不靠大脑幻觉拼写 API！

---

## 二、工程验收要求与常用做法

0. **【元器件强制库源与官网扒取铁律｜严禁线条/方框手绘替代！】**：
   - **只要图纸上需要放置任何电气元器件（无论是原理图符号、PLC/变频器/伺服/电源/仪表/断路器，还是柜体安装板 2D/3D 器件），一律严禁用普通图形 `Line` / `Rectangle` / `Circle` / `Polygon` 拼凑冒充元器件！**
   - 必须严格按以下三级优先级获取最专业、最真实的元器件：
     1. **第一优先（本机 EPLAN 官方符号库 / 部件库 / 宏库 & 客户模板）**：原理图全部使用 `IEC_symbol` / `IEC_single_symbol` / `GB_symbol` / `SPECIAL` 原生符号或经验证的 `.ema`/`.ems` 宏及挂载真实部件编号的原生设备/PLC 对象；安装板布局优先使用部件库自带的图形宏或 3D 宏；
     2. **第二优先（去官网 / EPLAN Data Portal 扒最专业、最真实的原厂数据）**：本机库里没有的具体型号（如西门子 SIOS、施耐德、ABB、菲尼克斯、魏德米勒、汇川、三菱、欧姆龙、正泰、威图等），必须主动去 **EPLAN Data Portal** 或**品牌官网技术下载页**扒取原厂 `.edz` 部件包、`.ema` 原理图/安装板宏或原厂 2D `.dxf`/`.dwg`（导入后封装为带真实连接点与部件属性的规范 EPLAN 宏/部件）；
     3. **第三兜底（仅当官网与 Data Portal 均确无该型号现成数据时）**：绝不可画几个普通线条方框凑数！必须基于官方手册真实引脚定义与外形尺寸，使用 EPLAN 原生设备黑盒（`DeviceBox`）/ `PLCBox` + 原生连接点符号（`DCP` / 端子引脚）创建**具备真实电气连接与跨页逻辑的正规对象**（或规范封装 `.ema` 宏），并向用户如实说明哪些型号官网无原厂 `.edz`/`.ema`。
1. **禁止用普通图形直线（`Line`）冒充电气连线**：原理图导线必须全部由真实符号（`IEC_symbol`/`IEC_single_symbol`）+ 路由节点（`SPECIAL`: `CO`, `TLRU`, `TLRO`, `PCP`, `BP`）经 `new Generate().Connections(project)` 自动计算生成。
2. **禁止盲猜符号名、变体号、引脚坐标或 Action 参数**：动工前必须先跑 `preflight_check.ps1`、`ProbeSymbols.cs`、`ReflectIds.cs` 或 `query_eplan_docs.py`。注意按整数 ID 遍历符号库时 `SymbolId` 是稀疏不连续的，缺失必须 `continue` 而非 `break`。
3. **严格匹配本机 EPLAN 运行时（2.7–2.9 vs 2022–2026 vs 2027+）**：
   - **EPLAN 2.7–2.9** 运行在 **.NET Framework 4.x**，托管程序集为 `Eplan.EplApi.*u.dll`，`build.ps1` 自动定义 `EPLAN_LEGACY_2X`（适配 `Backup.Project` 12 参数与 `Pin.PotentialType`、兼容 `.ept`/`.zw9` 模板）；详见 [`references/eplan-29-compat.md`](./references/eplan-29-compat.md)；
   - **EPLAN 2022–2026** 运行在 **.NET Framework 4.8.1**，托管程序集为 `Eplan.EplApi.*u.dll`；
   - **EPLAN 2027+** 运行在 **.NET 8**，托管程序集为 `Eplan.EplApi.*Netu.dll`（同目录 `*u.dll` 是 native twin，绝不可引用或硬编码加载！）。`scripts/build.ps1` 已自动识别并切换编译链。
4. **绝对禁止覆盖、污染或误关用户原工程**：
   - 修改已有项目时必须先克隆到独立工作副本再动工；改客户老图前先核对原图作者并设 `EPLAN_CUSTOM_USER`，严禁把本机 Windows 用户名写入全套标题栏（`11022`）或 PDF 元数据；
   - 切勿使用受 GUI 焦点影响的 `XPrjActionProjectClose`（多选时会把用户真实工程一起关掉！），必须按 `ProjectLinkFilePath` 从 `ProjectManager.OpenProjects` 精确匹配后调用 `project.Close()`；
   - 打包活工程 `.elk/.edb` 时必须剔除 `.lck` 锁文件；高版本 `.zw1` 无法降级被 2.9 打开，严禁用 2022–2027 工程冒充 2.9。
5. **以终版可读性验收**：默认停靠或自定义定位都可用，确保无缺字、压线、遮挡和字段遗漏。
6. **母线拓扑按实际接线验收**：菊花链点布线是适用时的参考。收到 P007019 或 P005025 时查器件和实际连接，不能盲目改线或抬高限制来消警告。
7. **逻辑对象与引用闭环**：按项目要求核对主/辅功能、关联位号、端子排和 PE 定义。热继电器引脚、触点图位置、分层和配色按项目批准的资料与实测配置决定，不固定为样例值。
8. **严守 `Dispose`、事务锁与错误透传纪律**：
   - 一切写入必须在 `using (new LockingStep())` 内，一切操作严格串行（禁止并发打同一个 EPLAN 实例）；
   - `ActionCallingContext` / `EplanRemoteClient` 等必须 `using`/`finally` 释放；
   - 禁止空 `catch {}`；调用 Action 失败后直接读取 `acc.GetException()` 与 `acc.SysMessages`，**绝不盲目重跑破坏性操作**（如 `restore` 返回 `false` 时可能已覆盖文件！）。
9. **图框与跨页参考正确**：国标 A3 为示例；批准的客户图框或其他幅面同样可用。核对实际网格、动态页名页码和引用定位。
10. **不得以初稿代替已验的交付物——须完成适用的 5 类核验（可用等效工具）**：
    - ① `Check().VerifyProject(p, "Standard")` 强制 **0 Errors / 0 Warnings**；
    - ② 导出 `wires.tsv` 做电气网表与线号闭环复核；
    - ③ `scripts/visual_qa_audit.py --forbid-env-user` 自动扫描图幅尺寸、文字重叠、越框、正文+PDF Info/XMP 元数据中的本机用户名与模板残字，并渲染 180 DPI 高清 PNG；
    - ④ **AI 必须逐页视觉审查 PNG**，发现任何压线、拥挤、偏移立刻调坐标重跑（通常 2~3 轮精修）；
    - ⑤ 运行 `scripts/ReleaseVerify.cs` 完成 `.zw1` 备份 → 全新空目录独立还原 → 还原后 `Standard` 0 错 0 警 → 导出最终交付 PDF（并可选像素级对比 0 差异）。

---

## 三、参考六阶段流程（可按项目合并或替换）

1. **阶段 1 · 需求拆解与架构表**：列出页码规划（`/1` 封面目录与参数、`/2` 主回路、`/3` 安全链与控制回路、`/4+` PLC I/O/端子/报表）、完整元器件选型清单（含型号参数）与电位/线号表，确认安全联锁与线圈触点 100% 配对。
2. **阶段 2 · 环境体检、探库与元器件原厂数据齐套（零幻觉、零手绘拼凑）**：
   - 运行 `powershell -ExecutionPolicy Bypass -File scripts/preflight_check.ps1` 确认本机 EPLAN 版本、模板/图框/宏真实路径与 Python 视觉库；
   - 运行 `scripts/build.ps1 -Module ProbeSymbols` 实测所需符号变体和精确连接点坐标；有疑问时用 `ReflectIds.cs` 或 `scripts/query_eplan_docs.py` 核实；
   - **元器件齐套检查**：对照选型清单逐一核对本机符号库/宏库/部件库，凡本机缺件的型号，先从 **EPLAN Data Portal 或品牌官网**下载原厂 `.edz`/`.ema`/原厂 2D DXF·DWG 并规范入库/封装后再动工，严禁跳过库源直接拿普通线条/矩形手绘元器件。
3. **阶段 3 · 国标图框与毫米网格规划**：
   - 按项目规范用 `scripts/make_gb_a3_frame.py` 生成或复用 A3 `.fn1` 图框；默认输出到项目工作目录，不自行安装或覆盖共享主数据。
   - 按 [`references/layout-aesthetics-and-collision.md`](./references/layout-aesthetics-and-collision.md) 选用合适的项目坐标网格，确保待相连连接点严格共线（误差 `0 mm`）。
4. **阶段 4 · 编写 C# 生成器并首轮建库**：
   - 以 [`examples/minimal_3page_blueprint.cs`](./examples/minimal_3page_blueprint.cs) 为骨架编写项目 `BuildProject.cs`，先过一页样张，再通过 `scripts/build.ps1` 批量编译执行，产出 `.elk/.edb`、`wires.tsv`、`eplan-check.tsv` 与初版彩色 PDF。
5. **阶段 5 · 自动校验 + 逐页看图精修（核心分水岭）**：
   - 依据 [`references/verification-and-pitfalls.md`](./references/verification-and-pitfalls.md) 将 `eplan-check.tsv` 归零至 **0 Errors / 0 Warnings**；
   - 运行 `python scripts/visual_qa_audit.py <draft.pdf> --out-dir qa_pngs --format A3`；
   - 逐页打开审阅 PNG，修掉每一处字线碰撞、操作柄撞字、电缆杠压线号、间距不匀问题后重跑。
6. **阶段 6 · 独立还原终验与交付**：
   - 运行 `scripts/build.ps1 -Module ReleaseVerify -JobArgs ...` 在两个全新、不嵌套的输出目录完成 `.zw1` 备份 → 独立还原 → 还原工程 0 错 0 警强断言 → 导出最终交付级彩色 PDF；
   - 汇报交付路径、页数、功能数、自动连线数、`Standard` 校验结果与逐页预览。

---

## 四、按需查阅专项手册（Progressive Disclosure）

| 遇到的问题 / 任务阶段 | 查阅文件 |
| :--- | :--- |
| EPLAN 2.7–2.9 兼容规范、GitHub 2.9 生态取舍（`Suplanus`/`Canary-ECAD`）、2.9 vs 2022+ 破坏性 API 差异与双案实战踩坑全集 | [`references/eplan-29-compat.md`](./references/eplan-29-compat.md) |
| **已有客户老图改造 / 双层端子排优化 / 跨接桥、报表页序与标题栏作者防写花铁律** | [`references/existing-project-rework.md`](./references/existing-project-rework.md) |
| 离线原生 API 启动壳、EPLAN 2.7–2.9 & 2022–2027 (`.NET Framework` vs `.NET 8 *Netu`) 适配、无 API 许可脚本反射方案、DXF 底图、项目宏与报表 | [`references/architecture-and-api.md`](./references/architecture-and-api.md) |
| 实测 IEC/SPECIAL 符号速查表、稀疏 SymbolId 遍历坑、菊花链 T 节点、GB 相色笔宽、国标 `.fn1` 图框网格对齐 | [`references/symbol-routing-and-standards.md`](./references/symbol-routing-and-standards.md) |
| 出版级排版规范、`NoLabels + UndockText` 定位、A3 黄金坐标表、字号层级、母线线号去重与高密度自动避障算法 | [`references/layout-aesthetics-and-collision.md`](./references/layout-aesthetics-and-collision.md) |
| 5 重验收闭环 + EPLAN 报错自修复字典（`001-010`/`001-024`/`001-025`/`005-018`/`005-039`/`007-005`/`007-009`/`P007019`/`P005025`）+ 生产陷阱 | [`references/verification-and-pitfalls.md`](./references/verification-and-pitfalls.md) |
| 器件级 PDF 内部跳转坐标核验（`/XYZ` 与 EPLAN 2022 标记矩形）与独立阅图副本规范 | [`references/pdf-object-verification.md`](./references/pdf-object-verification.md) |
| 常用 EPLAN Actions 参数速查、部件库 `XPamExportXml` 批量维护（`22009 ARTICLE_NOTE` 坑）、Pro Panel 3D 安装空间与 Remote Client 速查 | [`references/actions-parts-and-3d.md`](./references/actions-parts-and-3d.md) |
| 脱敏 0 错 0 警三页工业电气原理图参考代码骨架 | [`examples/minimal_3page_blueprint.cs`](./examples/minimal_3page_blueprint.cs) |
