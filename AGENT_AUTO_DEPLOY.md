# 🤖 给 AI Agent（DeepSeek Harness / Claude Code / Codex / Antigravity）的自动部署指令书

> 如果用户把本仓库地址或压缩包发给了你，并要求你**自动安装、部署和调教 EPLAN 电气绘图技能（v2.2.0，支持 EPLAN 2.7–2.9 与 2022–2027）**，请严格按下方 5 个步骤顺序执行，并在最后输出标准部署回执。

---

## 步骤 1：运行安全不覆盖的一键部署与环境体检脚本

在仓库根目录下按当前 Agent 类型执行：

```powershell
# 通用 Agent（安装到 %USERPROFILE%\.agents\skills\eplan-electrical-schematic）
powershell -ExecutionPolicy Bypass -File .\deploy.ps1 -Target Agents

# DeepSeek Harness（安装到 %USERPROFILE%\.dsh\skills\eplan-electrical-schematic）
powershell -ExecutionPolicy Bypass -File .\deploy.ps1 -Target DeepSeek
```

该脚本将**安全且无破坏地**完成：
1. 检查目标目录是否已存在旧版技能（`-Target Agents` 同时检查旧版 `.codex\skills\eplan-electrical-schematic`）：若已存在则**立即中止、绝不静默覆盖**，提示先备份再迁移；
2. 校验 17 项核心脚本与手册全部齐全，并在暂存目录逐项比对 SHA-256 后再原子移入技能目录；
3. 自动执行 `scripts\preflight_check.ps1` 扫描本机 EPLAN 版本（`2.7–2.9`、`2022–2026` 或 `2027+ .NET 8 *Netu.dll`）、检测是否存在 **2.x 与 2022+ 同机混装许可冲突**、检查 `.zw9`/`.ept` 模板、图框 `.fn1`、宏 `.ema` 及 Python 依赖；
4. 若本机检测到 EPLAN 与编译器，自动跑一次**零破坏、不启动 EPLAN 进程**的 `ReflectIds` 只读编译冒烟测试。

---

## 步骤 2：补齐 Python 视觉与 PDF 核验依赖（强烈推荐）

查看步骤 1 的体检输出中 `视觉质检依赖` 一项：
- 若 `pypdfium2`、`pdfplumber`、`PIL`、`numpy`、`pypdf` 任意一项为 `False`，请执行：
  ```powershell
  pip install pypdfium2 pdfplumber pillow numpy pypdf
  ```
- 若本机未安装 Python，请提醒用户安装 64 位 Python 3.10+（否则会缺失防压线/元数据复扫与器件级 PDF 跳转门禁能力）。

---

## 步骤 3：测试零依赖云端 EPLAN 官方文档 RAG（只读验证）

按实际安装路径执行一次轻量测试，确认网络可访问免费公开的 2026/2027 官方文档检索（无需任何 MCP 进程与 Token）：

```powershell
python "$env:USERPROFILE\.agents\skills\eplan-electrical-schematic\scripts\query_eplan_docs.py" "PagePropertyList" --top 2
```
（使用 `-Target DeepSeek` 时把 `.agents` 换为 `.dsh`。）
- 纯内网环境无法访问外网时完全不影响主制图功能——直接使用本地 `ProbeSymbols.cs` 与 `ReflectIds.cs` 实测本机 EPLAN 即可。

---

## 步骤 4：关于 MCP 服务的智能决策（默认不装重型本地 MCP！）

- **默认结论**：**不需要**安装本地 `eplan-mcp`！本技能内置的离线原生 API 主引擎覆盖 **EPLAN 2.7–2.9 与 2022–2027 全版本**，零常驻进程崩溃、零 `pythonnet` 冲突、零额外 49k Token 上下文损耗。
- **仅当用户明确提出**「我要在 DeepSeek Harness 里加远程文档 MCP，或者我需要一边开着 EPLAN 2025–2027 窗口一边实时操控界面」时，才查阅 [`optional-mcp/MCP_DECISION_AND_SETUP.md`](./optional-mcp/MCP_DECISION_AND_SETUP.md) 并**先备份 `~/.dsh/profiles/desktop/cordis.patch.yml`** 再按需增量合并。

---

## 步骤 5：向用户输出标准「部署就绪回执」并提醒重启会话

完成以上步骤后，请向用户如实汇报（未测项明确标出，不伪装通过）：
1. **Skill 安装路径**：实际落盘路径（注明尚未验证新会话 Agent 加载）；
2. **本机 EPLAN 探测结果**：检测到的 EPLAN 版本、运行时模式（`legacy 2.x` / `netfx48` / `net8 *Netu.dll`）、是否存在 2.x 与 2022+ 混装告警、公共模板 `.zw9`/`.ept` 与图框路径；
3. **冒烟测试结果**：`ReflectIds` 编译测试结果、Python 5 项依赖状态、云端 RAG 文档连通性；
4. **生效提醒**：提示用户**启动新会话**加载新技能；之后输入 `/eplan-electrical-schematic` 或直接发新图/改图需求，Agent 就会先读 `start-here.md`（改老图先读 `existing-project-rework.md`），按实测证据闭环交付。
