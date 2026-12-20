# 五重交付验收闭环与 EPLAN 全版本生产级避坑自修复字典

> 融合一线 EPLAN 2.7–2.9 与 2022–2027 真机交付 5 重零错验收闭环、老图返工复盘经验，以及 GitHub 开源社区（`Canary-ECAD` / `Suplanus`）实测验证的生产级陷阱。

---

## 一、五重不可妥协的交付验收门槛

1. **门槛 ① · EPLAN `Standard` 校验 0 错 0 警**：代码运行 `Generate().Connections` + `Check().VerifyProject(p, "Standard")` 并导出 `eplan-check.tsv`，硬性要求 **`Errors == 0 && Warnings == 0`**。
2. **门槛 ② · 网表与逻辑闭环复核（`wires.tsv`）**：核对每条回路的起点/终点、线号、线色、电位连通性，验证急停/安全链断开时受控线圈真正失电、无悬空未连引脚、无误短路。
3. **门槛 ③ · PDF 几何、文本与元数据自动体检（`scripts/visual_qa_audit.py`）**：强制校验 A3/A1 毫米尺寸误差 `< 1.0 mm`、文本碰撞与出框扫描、以及正文 + PDF Info/XMP 元数据中的禁用残留词（`--forbid-env-user` 防本机用户名、`Administrator`、`ESS_Sample`、临时后缀泄露）全部清零。
4. **门槛 ④ · 逐页高清渲染目检（AI 必须亲眼看 PNG！）**：180 DPI 渲染逐页查看——重点挑出断路器操作柄撞字、电缆杠压线号、跨页参考错位、封面表格溢格、局部拥挤等肉眼瑕疵，迭代微调 2~3 轮至出版级。
5. **门槛 ⑤ · `.zw1` 备份 → 独立空目录还原 → 像素零差异终验（`scripts/ReleaseVerify.cs`）**：打包自包含 `.zw1` → 在全新空目录 `Restore().Project` → 对还原工程重跑 `Standard` 0 错 0 警 → 由**还原工程**导出最终交付 PDF → 可选 `--compare` 确认与原 PDF **0 像素差异**。

---

## 二、电气制图与拓扑高频报错自修复字典

先记录完整代码、原始消息、报错对象和 EPLAN 版本。代码与描述冲突或找不到对应版本说明时，保留图纸并标记需复核，不自动改动。


| 报错现象 / 代码 | 根因 | 真机验证的根治方法 |
| :--- | :--- | :--- |
| **`007-009`：线圈无匹配触点** | 放了线圈但未放对应触点，或主/辅功能标记错误、设备标号拼写不一致 | 补齐真实受控回路触点；线圈 `IsMainFunction = true`，触点 `false` 且 `f.Name` 完全一致 |
| **`007-005`：缺少主功能** | 仅放了进线辅点/分布式辅功能，未在项目中放置对应主功能或主黑盒 | 补建对应设备的主黑盒或主功能并确保位号 `f.Name` 一致 |
| **`001-010`：缺少端子排定义** | 放了端子但未在项目级建端子排定义 | 为每个活跃端子排创建 `TerminalStrip`（`FunctionDefinition(p, Category.TerminalDefText, 1, 1)`），`Name = 完整排位号` |
| **`001-024`：端子鞍形跳线/内部侧方向冲突** | 同排端子间母线短接误连到了外部侧引脚（`pin.Index == 1`），或遗留手动跳线冲突 | 清空旧手动跳线索引属性 `20350/20351`；将外部侧互联端子变体翻转 180°（`0↔2, 1↔3, 4↔6, 5↔7`）对齐到内部侧并重算连接 |
| **`001-025`：多余跳线连接点代号** | 重设端子引脚代号时未清空跳线脚 `[3]`/`[4]` | 显式设置 `FUNC_CONNECTIONDESIGNATION[3] = ""` 与 `[4] = ""` |
| **`005-018`：连接定义点属性冲突** | 同一电位连续段上放了相互矛盾的多个 CDP（常见于 N/PE 母线或 SPD 支路） | 同一连续电位段只保留一个权威 CDP，或用断路器/端子清晰隔离不同区段 |
| **`005-039`：目标表达类型不同** | 老图改造或混用表达类型（多线/单线/总览/端子连接表达）导致目标类型不匹配 | 改老图前记录基线数量，**严禁改图后该警告数量上涨**；核对受影响端子/器件的表达类型与连接目标 |
| **[`P007019`](https://www.eplan.help/en-us/Infoportal/Content/Plattform/2025/Content/htm/messages_p_007019.htm)** | 受保护的主功能或主端子新增或修改的功能不符合所分配部件的功能模板 | 定位报错对象，对比其功能定义、改动与部件功能模板；核对选型后纠正不匹配项。不按此代码重画 T 节点或提高连接限制。 |
| **[`P005025`](https://www.eplan.help/en-us/Infoportal/Content/Plattform/2026/Content/htm/messages_p_005025.htm) / `005-025`** | 连接点实际连接超过该点配置的目标数量 | 核对网表、`Number of targets` 和实物接线限制，必要时改为“主干直通 + 单支路 T 接”。不存在通用的“两根线”判据；不要仅为清警告提高限制。 |
| **热继电器 `FT3` 接线逻辑警告** | 进线引脚默认类型非普通接线点 | 引脚 `1, 3, 5` 设 `fr.Properties.FUNC_LOGDEF_TYPE[p] = (int)Pin.ConnPointType.Wireing;` |
| **PE 导线连普通端子报电位冲突** | 接地端子未切换 PE 功能定义 | 设 `FunctionDefinition` 为 `"PE terminal, 2 connection points"`（或 `Category.Terminal, 6, 3`）或引脚 `PinPotential = PE` |
| **端子间桥接段缺线号/线色** | 自动 CDP 偶尔跳过纯端子-端子桥接 | 遍历 `ConnectionDefPoints.Length == 0` 的连接，在中点手动补放 `CDPNG` 再重算连接 |
| **跨页中断点 `BP` 无页码跳转** | 未调 `AdjustFullName` 或名称不一致 | 两端 `VisibleName` 完全一致 + `new NameService(pg).AdjustFullName(bp)` + 开启 `INTERRUPTIONPOINT_CROSSREFERENCE` |
| **`ContactImage` 压住 0V 蓝线** | 默认 `AutoAlign = true` 贴在线圈下缘 | `Generate().Connections` 后设 `ci.AutoAlign = false; ci.Location = P(colX, yBot - 9.0);` |
| **改了属性 `Location` 但位置不动** | 属性处于停靠（Docked）状态 | 修改前必须先调用 `if (t.IsDocked) t.UndockText();` |
| **导出 PDF 符号线条发蓝** | 模板 Layer `100..499` 默认 ColorId=5 | 建库后把 `Id >= 100 && Id < 500 && Pen.ColorId == 5` 统一改为 `0` 并 `l.Store()` |
| **DXF 底图导入后空白或巨大** | `DXFPage` 默认将 DXF 坐标按米 ×1000 | 图纸 mm 底图按 `XScale = YScale = scale / 1000.0` 缩放 |

---

## 三、EPLAN 2.7–2.9 与 2022–2027 底层平台与脚本生产级陷阱（必读！）

1. **脚本静默编译失败伪装成“挂死超时”**：
   - 在 EPLAN 2026 及以前版本的内嵌脚本引擎中，编译器仅支持 **C# 5**（不支持 `?.`、`$"..."`、`nameof`、字典索引初始化器 `new Dictionary { ["k"] = v }`）。
   - 更致命的是：`ExecuteScript` 在编译失败时仍返回成功，脚本根本不会运行，外部轮询结果文件就只会等到超时！
   - **对策**：首选本技能的离线 `csc.exe` / `dotnet build` 编译路线（编译错当场暴露）；若走内嵌脚本路线，严守 C# 5 语法，且遇到超时第一步先读 `SysMessagesCollection` 查找 `CS####` 编译报错行（注意读取级别属性是 `.MessageLevel`，不是 `.Level`！）。
2. **禁止对一次性 `[Start]` 脚本调用 `RegisterScript`**：
   - `RegisterScript` 仅用于注册常驻钩子（`[DeclareAction]`/`[DeclareEventHandler]`）；对仅有 `[Start]` 的脚本先注册会产生警告并白白浪费 ~44% 的远程调用耗时，直接 `ExecuteScript` 即可。
3. **绝对不要用 `XPrjActionProjectClose` 或 GUI 焦点操作项目**：
   - `XPrjActionProjectClose` 关闭的是 GUI 导航器当前选中的项目，多选时会把用户真实工程连同测试副本一起关掉！
   - **正确做法**：从 `ProjectManager.OpenProjects` 按 `ProjectLinkFilePath` 精确比对找到目标对象，直接调用 `project.Close()`，并核对前后打开项目列表。
4. **旧版本工程报错 `"does not match any existing software version"`**：
   - 在 QuietMode 下用新版 EPLAN 打开旧版保存的工程会静默拒绝打开。
   - **正确做法**：先执行 `XPrjActionUpgradeProjects /PROJECT:<path.elk>` 完成单向升级（会在同目录留下 `pr_V*.zw1` 备份，临时沙盒注意清理）后再打开。
5. **EPLAN 2027 `*Netu.dll` 与 native twin 混淆陷阱**：
   - EPLAN 2027 运行在 `.NET 8`，托管程序集名为 `Eplan.EplApi.*Netu.dll`，切勿引用或 `Assembly.Load` 同目录的 `*u.dll`（native twin）。
6. **序列化活的 EPLAN 对象导致死循环卡死**：
   - 切勿把 `MDPropertyValue`、EPLAN `Function`/`Page` 等托管包装对象直接丢给 JSON 序列化器，必须先显式提取为纯 `string`/`double`/`int`。
7. **外部远程调用时的伪异步命令阻塞**：
   - 外部应用调用 `reports`/`translate`/`backup` 等命令后可能永远不返回；需要后台监控线程周期泵送消息循环，且所有 EPLAN 操作严格单线程串行，所有 `IDisposable` 对象必须 `using`/`finally` 释放，`Progress.EndPart(true)` 必须放进 `finally`。
8. **离线 API 修改/新建图纸时本机用户名写入标题栏（属性 `11022`）与 PDF 元数据**：
   - 不设置 `app.User` 直接跑离线工具，EPLAN 会把本机 Windows 登录名硬刻进所有修改页的 `11022` 与导出 PDF 的 Info/XMP 元数据；改老图前务必设置环境变量 `EPLAN_CUSTOM_USER=<原图统一作者>`（新建干净图按需设中性占位符），并用 `visual_qa_audit.py --forbid-env-user` 复扫正文与元数据。
9. **EPLAN 2.9 与 2024+ 同机混装许可冲突**：
   - 在已有 EPLAN 2.9 的 Windows 机器上安装 2024+ 会覆写 `EPLAN License Client 9.1.x`，导致 2.9 `app.Init()` 挂死或报 `MAX 73.04`；必须分机/分虚拟机隔离，且绝不能用高版本出图冒充 2.9。
