# EPLAN Actions 速查、部件库批量维护、3D 安装空间与 Remote Client 参考

> 本手册融合提炼自 EPLAN 2022–2027 实测生产规范（含 MIT 开源 `Canary-ECAD/eplan-scripting-skill` 核心精华），适用于原理图之外的工程级批量操作与集成开发。

---

## 1. 常用 EPLAN Actions 与真实错误捕获

几乎所有 EPLAN UI 功能底层都是一个大小写敏感的 Action。调用前务必遵守**错误透传铁律**：

```csharp
// ❌ 禁止：默认 CommandLineInterpreter() 会吞掉异常，只返回裸 false
// ✅ 推荐：通过 ActionManager.FindAction + ActionCallingContext.GetException() 读取真实原因
using (ActionCallingContext acc = new ActionCallingContext())
{
    acc.AddParameter("TYPE", "PROJECT");
    acc.AddParameter("CONFIGSCHEME", "Standard");
    var action = new ActionManager().FindAction("compress");
    bool ok = action.Execute(acc);
    if (!ok)
    {
        var ex = acc.GetException(); // 真实 BaseException（若为 null 则通常是前置条件缺失，如未打开项目）
        // 同时可遍历 acc.SysMessages 获取本次调用的详细消息
    }
}
```
- **严禁盲目重跑失败的破坏性 Action**（如 `restore`、`XPmExternalDeletePages`）：部分 Action 返回 `false` 时已执行覆盖或删除，重跑会放大灾难！

### 高频实测 Actions 速查表

| Action 名称 | 典型用途 | 核心参数（大小写敏感） |
| :--- | :--- | :--- |
| `backup` | 项目备份（`.zw1`） | `TYPE=PROJECT`, `BACKUPMEDIA=DISK`, `ARCHIVENAME`, `DESTINATIONPATH`, `PROJECTNAME` |
| `export` | 导出 PDF / DXF / DWG | `TYPE=PDFPROJECTSCHEME`, `EXPORTFILE` |
| `reports` | 生成/更新项目报表 | `TYPE=PROJECT`（需先完成连接更新） |
| `generate` | 更新连接与电缆 | `TYPE=CONNECTIONS` / `CABLES` |
| `compress` | 压缩清理项目冗余数据 | `TYPE=PROJECT`, `CONFIGSCHEME=Standard` |
| `label` | 导出材料表/标签（Excel等） | `CONFIGSCHEME`, `DESTINATIONFILE`, `LANGUAGE`, `SHOWOUTPUT=0` |
| `edit` | 打开/定位到指定页或设备 | `PROJECTNAME`, `PAGENAME`, `DEVICENAME` |
| `XGedZoomAllAction` | 图形编辑器全图缩放 | 无参数 |
| `XPrjActionUpgradeProjects` | 静默升级旧版本 EPLAN 工程 | `PROJECT=<path.elk>`（单向升级并生成 `pr_V*.zw1` 备份，见坑点手册） |
| `partsmanagementapi` | 部件库批量 XML 导出/导入 | `TYPE=EXPORT/IMPORT`, `FORMAT=XPamExportXml/XPamImportXml`, `EXPORTFILE`, `PARTNUMBER1=*`, `MODE=0..3` |
| `ExecuteScript` | 执行单次 `[Start]` C# 脚本 | `ScriptFile=<fullPath.cs>`（**绝不要先 `RegisterScript`**！） |

---

## 2. 部件库批量读写核心坑点（`MDPartsManagement` 与 `XPamExportXml`）

### 2.1 最容易踩错的属性 ID：`22009 ARTICLE_NOTE` ≠ `ARTICLE_DESCR1`
在 EPLAN 部件管理对话框中显示的 **"描述 (Description)"** 实际上对应属性 **`22009 (ARTICLE_NOTE)`**，而 `ARTICLE_DESCR1/2/3` 是独立字段！

| 属性编号 | API 名称 | XML 导出属性名 | 实际含义 |
| :--- | :--- | :--- | :--- |
| `22001` | `ARTICLE_PARTNR` | `P_ARTICLE_PARTNR` | 部件编号 |
| `22056` | `ARTICLE_ERPNR` | `P_ARTICLE_ERPNR` | ERP 编号 |
| `22258` | `ARTICLE_DISCONTINUED` | `P_ARTICLE_DISCONTINUED` | 停产标志（`0` / `1`） |
| `22007` | `ARTICLE_MANUFACTURER` | `P_ARTICLE_MANUFACTURER` | 制造商简称（Short Name） |
| `22009` | `ARTICLE_NOTE` | `P_ARTICLE_NOTE` | 部件管理界面的「描述」（多语言） |
| `22145` | `ARTICLE_GROUPSYMBOLMACRO` | `P_ARTICLE_GROUPSYMBOLMACRO` | 原理图宏路径（含 `$(MD_MACROS)`） |

### 2.2 批量 XML 导入模式（`partsmanagementapi /TYPE:IMPORT`）
- `MODE=0`：仅追加新记录；
- `MODE=1`：**仅更新已有记录（最安全，未列出的其他属性保持不动）**；
- `MODE=2`：更新已有 + 追加新记录；
- `MODE=3`：整条替换 + 追加（慎用！）。
- **注意**：导出 XML 中空属性会被省略（而非写 `""`）；多语言串格式为 `zh_CN@文本;en_US@Text;`（文本内部不可含分号 `;`）；路径变量如 `$(MD_MACROS)` 必须先经 `PathMap.SubstitutePath(...)` 解析后再操作磁盘。

### 2.3 代码逐条读取时的 `MDPropertyValue` 陷阱
访问 `part.Properties.<NAME>` 返回的是 `MDPropertyValue`，**序列化前必须判空（`.IsEmpty`）并先转成纯 `string`/数字**——如果把活的 `MDPropertyValue` 对象直接塞进 JSON 序列化器会导致死循环卡死！

---

## 3. 无 API 许可 / 3D 安装空间（Pro Panel）跨版本运行时反射配方

如果在 EPLAN 内嵌脚本或远程脚本中运行（无法静态 `using Eplan.EplApi.DataModel;` 或 `HEServices`，会报 `CS0234`），且要同时兼容 **EPLAN 2022–2026（`*u.dll`）与 2027（`*Netu.dll`）**，严禁硬编码 `Assembly.Load("Eplan.EplApi.DataModelu")`（在 2027 上会加载到 native twin 抛出 `BadImageFormatException`！）。

标准跨版本反射解析器：
```csharp
static Assembly[] _asms;
static Type FindType(string fullName)
{
    if (_asms == null) _asms = AppDomain.CurrentDomain.GetAssemblies();
    foreach (Assembly a in _asms)
    {
        try { Type t = a.GetType(fullName); if (t != null) return t; }
        catch { }
    }
    // 优先尝试 2027+ 的 *Netu，再回退到 2022–2026 的 *u
    string[] candidates = new string[] {
        "Eplan.EplApi.DataModelNetu", "Eplan.EplApi.HEServicesNetu", "Eplan.EplApi.EServicesNetu",
        "Eplan.EplApi.DataModelu",    "Eplan.EplApi.HEServicesu",    "Eplan.EplApi.EServicesu"
    };
    foreach (string c in candidates)
    {
        try
        {
            Type t = Assembly.Load(c).GetType(fullName);
            if (t != null) { _asms = AppDomain.CurrentDomain.GetAssemblies(); return t; }
        }
        catch { }
    }
    throw new Exception("Could not resolve EPLAN type: " + fullName);
}
```
- **Pro Panel 3D 安装空间要点**：不要调用 `XCabCreateInstallationSpace`（在 QuietMode 下会因抑制对话框而什么也不建），应通过反射创建 `LockingStep` → 获取 `project` → 访问 `project.InstallationSpaces` 与 `Insert` 宏插入。

---

## 4. `EplanRemoteClient` 外部远程控制要点（2023 / 2025 / 2026 / 2027）

1. **版本开关差异**：
   - EPLAN 2023：远程服务默认开启；
   - **EPLAN 2025 / 2026+**：必须手动在 **文件 → 设置 → 工作站 → 接口 → 远程访问** 中勾选 **「允许通过 Remote Client 远程访问」** 并重启 EPLAN，否则完全不监听端口（默认 gRPC 49152，动态分配）。
2. **动态端口发现**：永远通过 `EplanRemoteClient.GetActiveEplanServersOnLocalMachine(out servers)` 动态发现端口，不要写死 `49152`；EPLAN 进程名为 `W3u`。
3. **局域网安全提醒**：EPLAN 2026 的远程端口默认绑定在局域网网卡和 `[::1]` 上（而非仅 `127.0.0.1`），开启该选项后请确保本地防火墙仅放行本机回环。
4. **Python (`pythonnet`) 调 `out` 参数陷阱**：`GetActiveEplanServersOnLocalMachine` 的 `out` 列表在 `pythonnet` 中通过**返回值**传出，传入的空 List 本身保持为空。
5. **伪异步命令防挂死**：长耗时外部远程串行调用（`reports` / `translate` / `backup`）时，必须开独立后台监视线程周期泵送消息循环并在 `finally` 中 `Join()` 回收，且所有 EPLAN 命令严格单线程串行执行。
