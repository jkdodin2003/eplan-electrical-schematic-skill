# 关于 EPLAN MCP 服务的专业评估与按需接入指南

## 一、核心结论：为什么默认**不需要**安装重型本地 MCP？

我们对 GitHub 上最成熟的 EPLAN MCP 方案（`Canary-ECAD/eplan-mcp`、以及基于它的 `DSH_Eplan` Bundle）做了逐行源码与实战对比，结论非常明确：

| 对比项 | 默认方案：本技能离线原生 API 引擎 + 零依赖 RAG CLI | 重型方案：本地 `eplan-mcp` (199 工具) |
| :--- | :--- | :--- |
| **出图质量与速度** | **极高**（一个 C# 强类型文件 10 秒生成 3~32 页出版级 0 错 0 警图纸 + 独立还原验收） | 偏慢（每次调用生成一个小脚本发给运行中的 EPLAN，逐个操作效率低且不包含排版美学规则） |
| **DeepSeek 上下文开销** | **极省**（0 个额外常驻 MCP tool schema） | `full` 模式 199 个工具每轮吞掉约 **49,000 tokens**，极易干扰 DeepSeek 选型与推理 |
| **EPLAN 版本兼容性** | **2.7–2.9 & 2022–2027 全版本通吃** | 仅良好支持 EPLAN 2024–2027，老版本 2022/2.9 兼容性差 |
| **部署稳定性与安全** | **零额外进程、零 `pythonnet` 依赖冲突、不暴露网络端口** | 需安装 64 位 `pythonnet` 虚拟环境、在 EPLAN 手动打开「远程访问」并重启，且 EPLAN 2026+ 的 `49152` 端口会监听在局域网网卡上 |

因此，**对于 95% 的“画电气原理图 / 改图 / 导出 PDF 和 `.zw1`”需求，直接用本 Skill 的主引擎已经是最强形态，完全不需要折腾本地 MCP！**

---

## 二、两种按需可选的 MCP 增强方案（仅在确有需求时启用）

### 可选方案 A：仅接入「免费官方远程 EPLAN 文档 RAG MCP」（轻量、零本机依赖）
如果你希望 AI 不需要调 Python 命令、直接通过原生 MCP 工具检索 EPLAN 2026/2027 官方手册，可把 [`dsh_rag_mcp_snippet.yml`](./dsh_rag_mcp_snippet.yml) 中的片段**追加**到 `~/.dsh/profiles/desktop/cordis.patch.yml`（修改前务必先备份原文件！需要本机已装 Node.js / `npx`）。

> 提示：即便不配这个 MCP，本 Skill 里的 `scripts/query_eplan_docs.py` 也已经直接接通了完全相同的云端 RAG 端点，纯 Python 零依赖即可查！

### 可选方案 B：接入本地 `Canary-ECAD/eplan-mcp`（仅当你需要“开着 EPLAN 2025–2027 GUI 窗口边看边实时交互”时）
前提条件：
1. 本机安装 **EPLAN Electric P8 2024 / 2025 / 2026 / 2027**；
2. 在 EPLAN 中打开 **文件 → 设置 → 工作站 → 接口 → 远程访问**，勾选 **允许通过 Remote Client 远程访问** 并重启 EPLAN（建议在 Windows 防火墙仅允许本机回环访问 49152 端口）；
3. 安装开源仓库并强制开启 **`discovery` 精简模式**（只发布 13 个工具，严禁在 DeepSeek Harness 中开 199 工具的 `full` 模式以免撑爆上下文）：

```powershell
git clone https://github.com/Canary-ECAD/eplan-mcp.git C:\Tools\eplan-mcp
python -m venv C:\Tools\eplan-mcp\python\.venv
C:\Tools\eplan-mcp\python\.venv\Scripts\pip.exe install -r C:\Tools\eplan-mcp\python\mcp_server\requirements.txt
```

随后在 `~/.dsh/profiles/desktop/cordis.patch.yml` 中备份后追加：
```yaml
- insert:
    - id: mcp-eplan-local
      name: '@deepseek-ai/dsh-mcp-client'
      config:
        serverName: eplan
        transport: stdio
        command: 'C:\Tools\eplan-mcp\python\.venv\Scripts\python.exe'
        args:
          - 'C:\Tools\eplan-mcp\python\mcp_server\server.py'
        toolCallTimeoutMs: 180000
        env:
          EPLAN_MCP_MODE: 'discovery'
```
重启 DeepSeek Harness 后即可同时拥有“实时 GUI 操控 + 本 Skill 出版级制图与 5 重零错误验收规范”。
