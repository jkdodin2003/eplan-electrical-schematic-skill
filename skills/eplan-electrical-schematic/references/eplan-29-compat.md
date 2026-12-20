# EPLAN 2.7–2.9 兼容与 GitHub 开源生态取舍手册

> 结合 GitHub 主流 EPLAN 2.9 开源生态（`Suplanus/Suplanus.Sepla`、`Suplanus/EPLAN-Scripting`、`DanielPa/REPL-WITH-EPLAN`、`Canary-ECAD/eplan-scripting-skill`、`Canary-ECAD/eplan-mcp`）与本机真实 **EPLAN Electric P8 2.9 SP1 (2.9.4.14642)** 反射/编译实测结果沉淀。

---

## 一、对 GitHub EPLAN 2.9 开源方案的“取其精华、去其糟粕”

| 来源与做法 | 结论 | 理由 |
| :--- | :--- | :--- |
| `Suplanus.Sepla` 的 **多版本离线启动器 + `AssemblyResolver` + `[STAThread]`** | **取其精华** | 按实际安装目录动态定位 `Platform\<ver>\Bin` 与 `Electric P8\<ver>\Bin`，先 `PinToEplan()` 再进 `[NoInlining]` 方法，零硬编码路径，通吃 2.7–2.9 与 2022–2026 |
| 每次调用 Action **新建独立的 `ActionCallingContext`** | **取其精华** | EPLAN 2.9 的 `CommandLineInterpreter.Execute` 会原地改写上下文参数，复用旧实例会造成串项目/参数污染 |
| `using (var step = new LockingStep())` 显式包裹离线写入 | **取其精华** | 离线 API 与无模式窗口没有 GUI 自动锁上下文，漏锁会报数据一致性异常或损坏 `.edb` |
| `EPLAN-Scripting` 的 **`Backup`/`Restore`/批量属性/导出常用 Action 模式** | **取其精华** | 2.9 下稳定的 Action 参数组合可直接用于自动化导出与自包含 `.zw1` 备份 |
| `Canary-ECAD` 的 **C# 5 语法底线 + `SysMessagesCollection` 抓编译错 + 安全关闭项目 + `Dispose` 纪律** | **取其精华** | 2.9 内嵌脚本同样仅支持 C# 5；`ExecuteScript` 失败仍返回成功，必须先查编译消息 |
| `REPL-WITH-EPLAN` (`csi.exe`) 交互试探思路 | **部分借鉴** | 适合快速验证单行 API，但正式产图仍坚持本技能的离线强类型 `csc.exe` 编译 + 5 重门禁，避免不可复现的临时状态 |
| 旧 repo 中 **用普通 `Line` 图形直线画导线 / 直接写死旧版 `C:\Program Files\EPLAN\` 路径** | **去其糟粕** | 假连线无网表/交叉引用，属于废图；硬编码 `C:\` 在 `D:/E:/F:` 安装环境下直接报错 |
| 旧 repo 中 **直接连 Access OLEDB/ODBC 读写 `.mdb` 部件库** | **去其精华、弃用直连** | 2.9 虽仍用 `.mdb`，但 2022+ 已彻底换成 `.alk/.adb`，硬绑 OLEDB 会导致跨代全挂；统一走 `Eplan.EplApi.MasterData` / `XPamExportXml` / 项目内 `Article.Create` |
| 旧 repo 中 **大量基于旧式菜单/工具栏 `Menu`/`Toolbar` 的 GUI 注入代码** | **去其糟粕** | 2022+ 已全面切换 Ribbon，且离线批量制图根本不需要改 GUI，引入反而制造 `MissingMethodException` |
| 旧 repo 中 **省略校验、不跑独立空目录 `.zw1` 还原、`catch {}` 吞异常** | **去其糟粕** | 极易产出缺宏、断线、跨版本打不开的半成品交付包 |
| 旧 repo 中 **推荐依赖 2.9 专属第三方重型包装库或老旧 `Eplan.EplApi.*` 非 Unicode 旧名 DLL** | **去其糟粕** | 引入外部依赖和版本锁死，直接调用官方 `Eplan.EplApi.*u.dll` 更轻、零依赖、可审计 |

---

## 二、EPLAN 2.7–2.9 与 2022–2027 实测破坏性差异（已在本机 2.9.4 编译核实）

| 差异维度 | EPLAN 2.7–2.9 (`.NET Framework 4.x`) | EPLAN 2022–2026 (`.NET Framework 4.8.1`) | EPLAN 2027+ (`.NET 8`) | 本技能处理方式 |
| :--- | :--- | :--- | :--- | :--- |
| **托管程序集** | `Eplan.EplApi.*u.dll` | `Eplan.EplApi.*u.dll` | `Eplan.EplApi.*Netu.dll` | `build.ps1` 自动识别 |
| **条件编译宏** | `EPLAN_LEGACY_2X` | 无 | `net8.0-windows` | `build.ps1` 检测到 `2.x` 时自动加 `/define:EPLAN_LEGACY_2X` |
| **`Backup.Project(...)`** | **12 参数，必须传 `Backup.Medium.Disk`**，末尾为 `bCompressPrj, bInclExtDocs, bInclImages[, bCopyReferencedData]` | **11 参数，`Backup.Medium` 已移除** | 11 参数 | `ReleaseVerify.cs` 内已用 `#if EPLAN_LEGACY_2X` 双适配 |
| **电位类型枚举** | `Eplan.EplApi.DataModel.Pin.PotentialType`（**无 `Eplan.EplApi.Base.Enums`**） | `Eplan.EplApi.Base.Enums.PinPotentialType` | 同左 | `minimal_3page_blueprint.cs` 已用 `#if EPLAN_LEGACY_2X` 别名双适配 |
| **项目模板** | `.ept`（经典项目模板，如 `IEC_tpl003.ept`）**和** `.zw9`（基本项目） | 主用 `.zw9`（`.ept` 已淘汰） | `.zw9` | `preflight_check.ps1` 与 `ProbeSymbols.cs` 优先查 `.zw9`，自动回退 `.ept` |
| **公共数据目录** | 跟随安装盘符（如 `F:\Users\Public\EPLAN\Data`） | 通常为 `C:\Users\Public\EPLAN\Data` | 同左 | 自动扫描 `C:/D:/E:/F:\Users\Public\EPLAN\Data` 并导出 `EPLAN_PUBLIC_DATA` |
| **部件库格式** | `.mdb`（如 `ESS_part001.mdb`） | `.alk` / `.adb` | `.alk` / `.adb` | 项目级统一走 `Article.Create` API，不直连 `.mdb` |
| **界面扩展** | 经典菜单/工具栏（无 Ribbon） | Ribbon 界面 | Ribbon 界面 | 默认走无头离线 API，不依赖 GUI 菜单 |
| **项目兼容性** | 2.7/2.9 工程可被 2022–2024 向上升级打开；**高版本 `.zw1` 无法被 2.9 打开** | 不可降级回 2.9 | 不可降级 | 接单必须先核对客户 EPLAN 版本；改老图优先用匹配低版本 |
| **许可客户端共存** | 依赖 `EPLAN License Client 9.1.x`（如 `9.1.17.23100`） | 依赖 `2022+` 新版许可客户端 | 同左 | **红线：切勿在同一 Windows 系统叠装 2.9 与 2024+**，否则新版许可客户端会覆盖顶坏 2.9！ |

---

## 三、EPLAN 2.9 离线开发速查提示

1. **`Restore.Project` 在 2.9.4 与 2022+ 签名一致**：5 参数 `(StringCollection, string, string, bool, bool)` 直接通用。
2. **`Export.PdfProject` 在 2.9.4 与 2022+ 签名一致**：7 参数 `(Project, string, string, Export.DegreeOfColor, bool, string, bool)` 直接通用。
3. **2.9 中文模板 `IEC_tpl003.ept` / `GB_bas001.zw9`**：使用前仍应跑 `ProbeSymbols.cs` 核实本机符号变体与坐标，不要盲猜。
4. **C# 源码编码**：使用 `csc.exe` 编译含中文字符串/路径的 UTF-8 无 BOM 文件时，必须带 `/codepage:65001`（`build.ps1` 已默认带上）。


---

## 四、EPLAN 2.9 实战踩坑与量产避坑清单（来自多套 2.9 真机案例复盘）

### 1. 标题栏本机用户名泄露（`11022`）与 PDF 元数据污染
- **踩坑现象**：在 EPLAN 2.9 中离线新建或修改多页图纸后，系统自动把当前 Windows 用户名写入页只读属性 `11022`（最后修改者）、项目属性 `10022`、用户配置 `USER.TrDMProject.UserData.*` 及导出 PDF 的 `/Author`、`/Title` 与 XMP 流；若独立还原时给项目名加了 `_独立还原核验` 等临时后缀，还会把临时字样带进客户 PDF 书签或标题栏。
- **根治做法**：
  - 在 `NativeRunner.cs` 执行前设置环境变量 `EPLAN_CUSTOM_USER`（改客户老图时填原图统一作者；新建干净图要求留空时填中性短字符如 `" "` 或 `"-"`），由启动壳在 `app.Init()` 前写入 `app.User`；
  - 新建项目需清洗默认模板痕迹时，按需覆盖 `USER.TrDMProject.UserData.Identification / Name / Longname / Email / Telephone`，并清理页属性 `11019, 11020, 11025, 11035, 11036, 11045, 11056~11059` 及项目属性中的模板残字（`EPLAN`、`Monheim`、`Firma`、`Company name`、`PC` 等，跳过只读结构 ID 如 `10009, 10010, 10069, 10184, 10303, 10517`）；
  - `ReleaseVerify.cs` 在独立空目录还原时已使用**纯净 `projectTitle`**（不拼临时后缀），导出后务必运行 `visual_qa_audit.py --forbid-env-user` 同时复扫图面正文与 PDF Info/XMP 元数据。

### 2. EPLAN 2.9 注入自定义 `.fn1` 图框的正确姿势
- 直接把绝对路径丢进 `Masterdata.AddToProjectEx` 在部分 2.9 环境会静默失败或找不到图框。
- **实测稳妥配方**：先通过 `new Masterdata().SystemEntries` 找到系统图框基准条目（如含 `FN1_001`）获取真实目录（或回退 `PathMap.SubstitutePath("$(MD_FRAMES)")`），将自定义图框以**独立新文件名**（不覆盖原厂内置 `FN1_001.fn1`！）拷贝入图框目录并调用 `AddToProjectEx(prj, new StringCollection { addArg })`，随后对每页设 `pg.Properties.PAGE_FORMPLOT = "<新图框名>"`。

### 3. 同机混装 2.9 与 2024+ 导致 `app.Init()` 挂死 / `MAX 73.04`
- **真实事故**：同一台 Windows 上后续安装 EPLAN 2024+ 时，安装程序会自动替换掉 `EPLAN License Client 9.1.x`，导致同机原本可用的 EPLAN 2.9 在离线调用 `app.Init()` 时无限挂死或报 `MAX 73.04 许可码无效`。
- **对策**：2.9 与 2022+ 必须分机/分虚拟机隔离；运行 `preflight_check.ps1` 若出现 `[WARN] 检测到同机同时安装 EPLAN 2.x 与 2022+`，务必先单测 2.9 许可可用性。**切记：高版本 `.zw1` 无法降级被 2.9 打开，严禁用 2022/2024 出图冒充 2.9！**

### 4. `CommandLineInterpreter` 备选 `.zw1` 备份/还原参数（2.7–2.9 通用）
当需要用动作命令而非 `Backup.Project` 12 参数重载打包时，实测 2.7/2.9 稳定参数集为：
```csharp
var ctx = new ActionCallingContext();
ctx.AddParameter("TYPE", "PROJECT");
ctx.AddParameter("PROJECTNAME", prjPath);
ctx.AddParameter("DESTINATIONPATH", outRoot);
ctx.AddParameter("ARCHIVENAME", zw1Name);
ctx.AddParameter("BACKUPMETHOD", "BACKUP");
ctx.AddParameter("BACKUPMEDIA", "DISK");
ctx.AddParameter("BACKUPAMOUNT", "BACKUPAMOUNT_ALL");
ctx.AddParameter("COMPRESSPRJ", "1");
ctx.AddParameter("INCLEXTDOCS", "0");
ctx.AddParameter("INCLIMAGES", "1");
ctx.AddParameter("COPYREFDATA", "0");
bool ok = new CommandLineInterpreter().Execute("backup", ctx);
```

### 5. 2.9 常见工程校验与封包细节坑
- **PLC 连接点 `PLCCP` 丢设备标识**：放 `PLCCP` 后若未显式回填 `f.Name`（或被模板清成 `=+`），会导致 PLC I/O 脱挂；生成连接前遍历 `SymbolName == "PLCCP"` 核对并回填归属 PLC 模块位号。
- **进线电源黑盒与 `007-005`**：仅放进线辅点未建主功能会触发 `007-005`，需补齐对应的主黑盒/主功能。
- **同电位多 CDP 冲突 `005-018` 与超目标 `005-025`**：N/PE 母线或 SPD 支路不要在同一电位连续段放冲突的多个连接定义点；主干+支路若超连接点目标上限触发 `005-025`，应改为“主干直通 + 单向支路 T 接”保证每个器件引脚在允许目标数内。
- **裁剪空部件引用与未用部件**：放完器件并生成连线/电缆后，清理 `PartNr` 为空或 `Count <= 0` 的 `ArticleReference`，再移除 `prj.Articles` 中未被引用的僵尸部件，保持 BOM 干净。
- **交付成对活工程（`.elk` + `.edb`）必滤 `.lck`**：客户同时要求 `.zw1` 和活工程 `.elk/.edb` 时，打包 ZIP 必须跳过 `.edb` 内的所有 `*.lck` 锁文件，否则客户解压打开会报项目被占用。
- **老图端子改造专门规范**：涉及已有 2.9 工程的端子排重构、双层端子改造或局部修改，必须先读 [`existing-project-rework.md`](./existing-project-rework.md)。
