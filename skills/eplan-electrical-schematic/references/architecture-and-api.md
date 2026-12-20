# EPLAN Electric P8 无头离线 API 架构与全版本兼容手册 (2.7–2.9 & 2022–2027)

> 融合了多套 0 错 0 警工业 EPLAN 2.9 / 2022–2027 交付工程架构与开源社区实测的跨代运行时规范。

---

## 1. 四种自动化路线对比与选型

| 路线 | 机制 | 许可与环境要求 | 推荐场景 |
| :--- | :--- | :--- | :--- |
| **路线 A：离线 64 位原生 API EXE（默认首选）** | 用 `csc.exe` / `dotnet` 编译调用 `Eplan.EplApi.Starter` + `EplApplication` + `DataModel`，配合 `QuietMode = ShowNoDialogs` 无头运行 | 本机装有 EPLAN（2.7–2.9 或 2022–2027） | **95% 制图/重构/发布场景**。强类型秒级报错、10 秒生成整套多页 0 错 0 警图纸、零弹窗、零 MCP 进程风险 |
| **路线 B：内嵌脚本 + 运行时反射（无 API 许可备选）** | 通过 `ExecuteScript` 在 EPLAN 内执行 C#，用 `FindType()` 反射访问 `DataModel`/`HEServices`/`EServices` | 无需额外 API 许可 | 仅限客户环境无离线 API 编译权限或需在已打开的 EPLAN 内做轻改造（严守 C# 5 语法底线！） |
| **路线 C：宿主 AddIn 动态调度** | 实现 `IEplAddIn` + `IEplAction` 编译为 `Eplan.EplAddIn.*.dll` 加载进 EPLAN | 需匹配 EPLAN 运行时（2026=.NET 4.8.1，2027=.NET 8） | 必须依托 GUI 宿主环境批量调度复杂报表/交互功能 |
| **路线 D：本地 `eplan-mcp` + 远程 RAG MCP（按需增强）** | Python MCP 经 `pythonnet` + `EplanRemoteClient` 驱动运行中的 EPLAN | 需 EPLAN 2024–2027、开启「远程访问」、安装 `pythonnet` | 仅在用户明确要求“开着 EPLAN 窗口边看边让 AI 交互微调”时启用（详见 `optional-mcp/`） |

---

## 2. EPLAN 2.7–2.9 与 2022–2027 跨代运行时与程序集铁律（防 `TypeLoadException` / `BadImageFormatException`）

| EPLAN 版本 | 底层 .NET 运行时 | 正确的托管 API 程序集 | 识别特征（检查 `Platform\<ver>\Bin`） |
| :--- | :--- | :--- | :--- |
| **2.7 – 2.9** | **.NET Framework 4.x** (`v4.0.30319`) | `Eplan.EplApi.*u.dll`（加 `/define:EPLAN_LEGACY_2X`） | 目录版本号以 `2.` 开头，详见 [`eplan-29-compat.md`](./eplan-29-compat.md) |
| **2022 – 2026** | **.NET Framework 4.8.1** (`v4.0.30319`) | `Eplan.EplApi.*u.dll`（如 `DataModelu.dll`） | 目录中**不存在** `*Netu.dll` 且版本号 ≥ `2022` |
| **2027+** | **.NET 8 (`net8.0-windows`)** | `Eplan.EplApi.*Netu.dll`（如 `DataModelNetu.dll`） | 目录中存在 `Eplan.EplApi.*Netu.dll` 与 `Grpc.Net.Client.dll` |

- **绝对禁忌 1**：在 EPLAN 2027 目录中，`Eplan.EplApi.*u.dll` 是混合模式 **native twin**，绝不能当作托管程序集引用或 `Assembly.Load`，否则直接抛出 `BadImageFormatException`！
- **绝对禁忌 2**：不能把 `.NET 8` 编译出的 DLL 加载到 EPLAN 2026 及以前版本中（即使编译通过，加载时必报 `TypeLoadException: System.Runtime.Loader.AssemblyLoadContext`）。
- **自动适配**：本技能的 [`scripts/build.ps1`](../scripts/build.ps1) 与 [`scripts/preflight_check.ps1`](../scripts/preflight_check.ps1) 会自动检查目录里是否存在 `*Netu.dll`：
  - 若为 2022–2026：自动引用 `*u.dll` 并用 64 位 `.NET Framework csc.exe` 编译；
  - 若为 2027+：自动引用 `*Netu.dll` 并通过临时 `net8.0-windows` SDK 工程由 `dotnet build` 编译（`<Private>false</Private>` 不拷贝专有二进制）。

---

## 3. 离线原生启动壳生命线（`NativeRunner.cs`）

1. **`[STAThread]`**：主入口必须标注单线程单元，满足 EPLAN 底层 COM 线程要求。
2. **`[MethodImpl(MethodImplOptions.NoInlining)]` 隔离 `Work()`**：必须在 `Main()` 先完成 `AssemblyResolver.SetBinPaths()` + `PinToEplan()` 后，再进入 `Work()`，防止 CLR JIT 提前解析 `DataModel` 抛出 `FileNotFoundException`。
3. **`QuietMode.ShowNoDialogs` + `finally { app.Exit(); }`**：彻底屏蔽阻塞弹窗，且无论是否抛异常都必须安全退出以释放 `.edb` 锁和许可证。
4. **`using (var step = new LockingStep())`**：所有写入与建库操作必须在事务锁内串行执行；同时**切勿把未关闭的 EPLAN GUI 与离线 EXE 同时指向同一个 `.elk/.edb`**。
5. **身份隔离（`EPLAN_CUSTOM_USER`）**：`NativeRunner.cs` 在 `app.Init()` 之前支持通过环境变量 `EPLAN_CUSTOM_USER` 覆盖 `app.User`，改客户老图或做净版交付时可彻底防止本机 Windows 用户名写入页属性 `11022` 与 PDF 元数据。

---

## 4. 核心工程操作 API 速查

### 4.1 干净重建项目、导入自定义图框与图层去蓝清洗
```csharp
string edbDir = Path.ChangeExtension(elkPath, ".edb");
if (File.Exists(elkPath)) File.Delete(elkPath);
if (Directory.Exists(edbDir)) Directory.Delete(edbDir, true);

var pm = new ProjectManager();
Project project = pm.CreateProject(elkPath, templateZw9);
foreach (var old in project.Pages.ToArray()) old.Remove();

var ret = new Masterdata().AddToProjectEx(project, new StringCollection { frameName + ".fn1" });
if (ret.Count > 0)
    throw new InvalidDataException("Frame import error: " + string.Join(",", ret.Values.Cast<object>()));

// 图层去蓝清洗（防止模板默认蓝色 Layer 100..499 导致导出 PDF 符号发蓝）
foreach (var l in project.LayerTable.Layers.Where(l => l.Id >= 100 && l.Id < 500 && l.Pen.ColorId == 5)) {
    var pen = l.Pen; pen.ColorId = 0; l.Pen = pen; l.Store();
}
```

### 4.2 页面创建与中文多语言字符串
```csharp
static MultiLangString Zh(string s) {
    var m = new MultiLangString();
    m.AddString(ISOCode.Language.L_zh_CN, s);
    return m;
}
var props = new PagePropertyList();
props.PAGE_COUNTER = 2;
var pg = new Page();
pg.Create(project, DocumentTypeManager.DocumentType.Circuit, props); // TitlePage / Circuit / CircuitSingleLine / Graphics
pg.Properties.PAGE_FORMPLOT = frameName;
pg.Properties.PAGE_NOMINATIOMN = Zh("电气主回路原理图"); // 官方拼写确实为 PAGE_NOMINATIOMN
```

### 4.3 部件入库与设备挂载（支持自动 BOM / 部件汇总表）
```csharp
static void AddPart(Project project, Function f, string partNr, string maker, string typeNr, string descr, string tech, uint qty = 1) {
    var art = project.Articles.FirstOrDefault(a => a.PartNr == partNr);
    if (art == null) {
        art = new Article();
        art.Create(project, partNr, "1");
        art.Properties.ARTICLE_MANUFACTURER = maker;
        art.Properties.ARTICLE_TYPENR = typeNr;
        art.Properties.ARTICLE_ORDERNR = typeNr;
        art.Properties.ARTICLE_DESCR1 = Zh(descr);
        art.Properties.ARTICLE_CHARACTERISTICS = Zh(tech);
    }
    f.AddArticleReference(partNr, "1", qty);
}
```

### 4.4 DXF 建筑底图导入（避开千倍缩放陷阱！）
EPLAN `Import().DXFPage` 默认把 DXF 单位当作**米**（×1000 转 mm）。若建筑 DXF 为 1:`scale` 的图纸毫米坐标（如 A1 1:100），必须设 `XScale = YScale = scale / 1000.0`（如 `0.1`），否则底图会被放大 1000 倍飞出图框！

### 4.5 项目内嵌窗口宏（确保 `.zw1` 打包带走不丢图）
将自定义 `.ema` 宏存放在 `<Project>.edb\DOC\项目宏库\*.ema` 下，并通过 `Backup().Project(..., bIncludeExternalDocs: true, bIncludeMasterData: true, bIncludeReferencedData: true)` 打包，异机独立还原 100% 保留。
