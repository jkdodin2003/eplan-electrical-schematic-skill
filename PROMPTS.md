# 一键调教 AI 出图实战提示词模板 (Prompts)

## 1. 给 AI Agent 的「自动部署指令」（下载/克隆仓库后直接粘贴）

```text
请帮我部署这个 EPLAN 电气绘图技能仓库（eplan-electrical-schematic-skill），严格按里面的 AGENT_AUTO_DEPLOY.md 执行：
1. 执行 deploy.ps1 将 skills/eplan-electrical-schematic 安装到我的 ~/.dsh/skills/ 和 ~/.agents/skills/（以及 ~/.codex/skills/）；
2. 检查并补齐 Python 视觉质检依赖（pypdfium2 pdfplumber pillow numpy）；
3. 跑完本机 EPLAN 版本体检、只读 API 编译冒烟测试以及云端官方 RAG 文档连通性测试；
4. 先不要擅自安装重型本地 MCP（按 AGENT_AUTO_DEPLOY.md 默认模式即可），最后给我输出一份完整的中文部署就绪体检报告。
```

---

## 2. 部署重启后，日常画图的「一键满血出图指令」

```text
请启用 /eplan-electrical-schematic 技能，严格按照六阶段流程和十条红线完成本次 EPLAN 电气原理图设计，绝对禁止跳步：
1. 先输出完整页码规划、元器件型号清单与电位/线号表；
2. 先运行 preflight_check.ps1 和 ProbeSymbols.cs 实测我本机 EPLAN 符号与引脚坐标（不确定的 API/Action 用 query_eplan_docs.py 或 ReflectIds.cs 查实，严禁盲猜）；
3. 用 make_gb_a3_frame.py --install-to-eplan 生成本项目专用中文国标 A3 图框并对齐网格；
4. 参考 examples/minimal_3page_blueprint.cs，走离线 64 位原生 API 路线生成工程（禁止用 Line 画假连线、T 节点全用 TLRU/TLRO + POINT_WIRING、属性全先 NoLabels 再 Undock 精排、触点映像放 0V 蓝线下方、图层去蓝）；
5. 必须跑到 EPLAN Standard 校验 0 Errors / 0 Warnings，再用 visual_qa_audit.py 转 180 DPI 高清 PNG 并亲自逐页审查精修，确保零压线、零重叠、美观疏朗；
6. 最后跑 ReleaseVerify.cs 完成 .zw1 备份 -> 独立空目录还原 -> 还原后 0 错 0 警 -> 导出最终交付级彩色 PDF。

以下是本次项目的具体工艺与电气要求：
（在这里粘贴你的需求、器件清单或参考草图）
```
