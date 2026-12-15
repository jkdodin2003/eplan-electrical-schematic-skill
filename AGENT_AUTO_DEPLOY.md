# 🤖 给 AI Agent（DeepSeek Harness / Claude Code / Codex / Antigravity）的自动部署指令书

> 如果用户把本仓库地址或压缩包发给了你，并要求你**自动安装、部署和调教 EPLAN 电气绘图技能**，请严格按下方 5 个步骤顺序执行，并在最后输出标准部署回执。

---

## 步骤 1：运行一键部署与环境体检脚本

在仓库根目录下执行：

```powershell
powershell -ExecutionPolicy Bypass -File .\deploy.ps1
```

默认首次安装到 `%USERPROFILE%\.agents\skills\eplan-electrical-schematic`；DeepSeek Harness 用 `-Target DeepSeek` 安装到 `.dsh\skills`。已有目标目录或通用安装发现旧 `.codex\skills\eplan-electrical-schematic` 时，脚本停止，不覆盖、不合并。保留旧目录，并先备份用户改动，再单独迁移；不要把备份留在技能扫描目录内。

脚本先核对核心文件，再暂存并校验复制。环境体检、可选的 ReflectIds 检查和实际 Agent 加载是不同结果；安装后用新会话核对技能来源、版本及调用，不以复制成功代替。
---

## 步骤 2：补齐 Python 视觉质检依赖（强烈推荐）

查看步骤 1 的体检输出中 `视觉质检依赖` 一项：
- 若 `pypdfium2`、`pdfplumber`、`PIL`、`numpy` 任意一项为 `False`，请执行：
  ```powershell
  pip install pypdfium2 pdfplumber pillow numpy
  ```
- 若本机未安装 Python，请提醒用户安装 64 位 Python 3.10+（否则会缺失自动化防压线体检与高清转图核验能力）。

---

## 步骤 3：测试零依赖云端 EPLAN 官方文档 RAG（只读验证）

下例使用默认安装路径；DeepSeek 目标请改用实际的 `.dsh\skills` 路径。执行一次轻量测试，确认网络可访问免费公开的 2027 FTS5 官方文档检索（无需任何 MCP 进程与 Token）：

```powershell
python "$env:USERPROFILE\.agents\skills\eplan-electrical-schematic\scripts\query_eplan_docs.py" "PagePropertyList" --top 2
```
- 如果是纯内网环境无法访问外网，也完全不影响主制图功能——直接使用本地 `ProbeSymbols.cs` 与 `ReflectIds.cs` 实测本机 EPLAN 即可。

---

## 步骤 4：关于 MCP 服务的智能决策（默认不装重型本地 MCP！）

- **默认结论**：**不需要**安装本地 `eplan-mcp`！本技能内置的「离线 64 位原生 API 编译主引擎 + `query_eplan_docs.py` + `visual_qa_audit.py` + `ReleaseVerify.cs`」已经提供 100% 满血出图与 0 错 0 警验收能力，且 **0 常驻进程崩溃、0 `pythonnet` 冲突、0 额外 49k Token 上下文损耗、兼容 EPLAN 2022–2027 全版本**。
- **仅当用户明确提出**「我要在 DeepSeek Harness 里加远程文档 MCP，或者我需要一边开着 EPLAN 2025–2027 窗口一边实时操控界面」时，才查阅 [`optional-mcp/MCP_DECISION_AND_SETUP.md`](./optional-mcp/MCP_DECISION_AND_SETUP.md) 并**先备份 `~/.dsh/profiles/desktop/cordis.patch.yml`** 再按需增量合并。

---

## 步骤 5：向用户输出标准「部署就绪回执」并提醒重启会话

完成以上步骤后，请向用户简洁汇报：
1. **Skill 安装路径**：已安装至 `.dsh\skills\eplan-electrical-schematic` 等对应目录；
2. **本机 EPLAN 探测结果**：检测到的 EPLAN 版本、运行时模式（`netfx48 *u.dll` 或 `net8 *Netu.dll`）、模板/图框/宏路径；
3. **冒烟测试结果**：`ReflectIds` 编译测试是否 PASS、Python 视觉质检依赖是否全绿、云端 RAG 文档检索是否连通；
4. **生效提醒**：提示用户**重启当前 DeepSeek Harness / Agent 会话**以加载新技能；之后只要发电气需求（或输入 `/eplan-electrical-schematic`），Agent 就会严格按照“先探库 → 定制国标图框 → 原生 API 建库 → 0 错 0 警校验 → 转图逐页精修 → `.zw1` 独立还原交付”全流程稳定出图！
