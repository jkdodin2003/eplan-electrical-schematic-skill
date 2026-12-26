<div align="center">

# ⚡ EPLAN Electric P8 Industrial AI Skill (v2.2.0)

[简体中文](./README.md) | **English**

> **Full native support for EPLAN Electric P8 `2.7–2.9 SP1` & `2022–2027`!**
> Empower **Claude Code, Codex, Antigravity, Cursor, and DeepSeek Harness** to author, retrofit, audit, and package **IEC/GB-compliant native `.zw1` electrical schematics** with **official symbol/macro/vendor component sourcing (zero line-drawn fakes), zero-collision publication layout, existing-project rework guardrails, metadata hygiene, and isolated empty-directory restore verification.**

[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](./LICENSE)
[![EPLAN Support](https://img.shields.io/badge/EPLAN%20P8-2.7--2.9%20%7C%202022--2027-success.svg)](#full-version-compatibility-matrix)
[![Component Policy](https://img.shields.io/badge/Components-Official%20Libs%20%26%20Data%20Portal%20Only-crimson.svg)](#key-highlights-v220)
[![Release](https://img.shields.io/badge/Release-v2.2.0-brightgreen.svg)](https://github.com/jkdodin2003/eplan-electrical-schematic-skill/releases/tag/v2.2.0)
[![Compatible Agents](https://img.shields.io/badge/Agents-Claude%20Code%20%7C%20Codex%20%7C%20Antigravity%20%7C%20Cursor%20%7C%20DeepSeek-orange.svg)](#30-second-quick-install)

**Sister Project**: Need headless **AutoCAD / AutoCAD Electrical (ACADE 2020–2027+)** TrustedDWG schematics & cabinet layouts? Check out 👉 [`autocad-electrical-schematic-skill`](https://github.com/jkdodin2003/autocad-electrical-schematic-skill)

</div>

---

## 🎯 Why Generic AI Agents Break EPLAN Electric P8 Projects

Without strict native API discipline and engineering gates, generic AI agents routinely fail in **6 critical ways**:

1. **Drawing fake wires and components with plain graphics (`Line` / `Rectangle`)**: Looks like a schematic, yet has zero EPLAN electrical netlists, zero connection points, zero wire numbers, and zero cross-references.
2. **Cross-generation API crashes**: Applying EPLAN 2022+ APIs (`Backup.Project` 11 args, `PinPotentialType`, `.zw9`) onto **EPLAN 2.9** breaks compilation; opening a 2.9 project in 2024+ makes it unreadable on client EPLAN 2.9 stations.
3. **Unreadable colliding labels**: Relying on default docked text causes device tags, ratings, wire numbers, handles, and cable bars to pile over wires.
4. **Destructive legacy project retrofits**: Blindly splitting shared-potential terminals explodes physical terminal counts, orphaned manual bridges break jumper logic, report page ordering breaks, new `005-039` warnings appear, and **local Windows usernames contaminate all title blocks (Property `11022`) and PDF metadata**.
5. **Unresolved EPLAN Standard Check errors**: `001-010`, `001-024`, `001-025`, `005-018`, `005-025`, `007-005`, `007-009`, `P007019`, `P005025`.
6. **Shipping unverified drafts**: Skipping 180 DPI visual page QA, object-level PDF jump checks, and isolated empty-directory `.zw1` restore verification.

**`eplan-electrical-schematic-skill`** packages battle-tested offline **64-bit native EPLAN API tooling** (`.NET Framework 4.x` + `.NET 8 *Netu.dll`) and **5 verification gates** — no fragile GUI clicks, no bloated 199-tool MCP burning 49k tokens per turn.

---

## 🧩 Full Version Compatibility Matrix

| Dimension | EPLAN 2.7 – 2.9 SP1 | EPLAN 2022 – 2026 | EPLAN 2027+ | Auto-Adaptation |
| :--- | :--- | :--- | :--- | :--- |
| **Runtime & DLLs** | `.NET Framework 4.x` (`*u.dll`) | `.NET Framework 4.8.1` (`*u.dll`) | `.NET 8` (`*Netu.dll`) | `scripts/build.ps1` auto-detects and switches `csc.exe` / `dotnet build` |
| **Compile Flag** | Auto `/define:EPLAN_LEGACY_2X` | None | `net8.0-windows` | Single C# codebase builds across 2.9 and 2022–2027 |
| **`Backup.Project`** | 12 args (`Backup.Medium.Disk`) | 11 args | 11 args | Handled automatically in `ReleaseVerify.cs` |
| **Templates** | `.ept` + `.zw9` (`C:`–`F:`) | `.zw9` | `.zw9` | Auto-probed via `preflight_check.ps1` & `ProbeSymbols.cs` |

---

## ✨ Key Highlights (v2.2.0)

1. **Strict Component Sourcing Policy (Zero Line-Drawn Fakes)**:
   - Every schematic symbol and panel component must come from local official libraries (`IEC_symbol` / `IEC_single_symbol` / `GB_symbol` / `SPECIAL`), verified `.ema`/`.ems` macros, or authentic vendor `.edz`/`.ema`/2D CAD data from **EPLAN Data Portal** or manufacturer portals — never loose lines/rectangles.
2. **Cross-Generation Native Offline API Toolchain**:
   - `build.ps1` + `NativeRunner.cs` seamlessly handle EPLAN `2.7–2.9`, `2022–2026`, and `2027+ (.NET 8 *Netu.dll)` with UTF-8 `/codepage:65001` safety and `using (new LockingStep())` transaction discipline.
3. **Existing-Project Rework & Multi-Level Terminal Guardrails (`existing-project-rework.md`)**:
   - Captures pre-edit non-terminal netlist fingerprints (`nets_before.txt`), baseline check counts (`baseline_check.tsv`), physical terminal counts, and original title-block author before touching a single object.
4. **Zero Username / Metadata Leakage (`EPLAN_CUSTOM_USER`)**:
   - Overrides `app.User` before `app.Init()`, keeps restored project names clean, and enforces `visual_qa_audit.py --forbid-env-user` across PDF body, Info dict, and XMP metadata.
5. **5-Gate Release Verification & Object-Level PDF Jump Checks**:
   - `Standard` check (`0 Errors / 0 Warnings`) → `wires.tsv` netlist audit → 180 DPI PNG visual inspection → `ReleaseVerify.cs` isolated empty-directory `.zw1` backup & restore → `page_manifest_gate.py` & `pdf_object_gate.py` object-level link verification.

---

## 🚀 30-Second Quick Install

### Option 1: Universal `skills` CLI
```bash
npx skills add jkdodin2003/eplan-electrical-schematic-skill
```

### Option 2: PowerShell Safe Installer (Never Overwrites Existing Copies)
```powershell
git clone https://github.com/jkdodin2003/eplan-electrical-schematic-skill.git
cd eplan-electrical-schematic-skill

# Universal Agents (~/.agents/skills/eplan-electrical-schematic)
powershell -ExecutionPolicy Bypass -File .\deploy.ps1 -Target Agents -InstallVisualDeps

# DeepSeek Harness (~/.dsh/skills/eplan-electrical-schematic)
powershell -ExecutionPolicy Bypass -File .\deploy.ps1 -Target DeepSeek -InstallVisualDeps
```

### Option 3: AI Agent Auto-Deploy
Hand this repo and [`AGENT_AUTO_DEPLOY.md`](./AGENT_AUTO_DEPLOY.md) to Claude Code / Codex / Antigravity / Cursor / DeepSeek Harness. Run offline regression tests anytime (no EPLAN needed):
```powershell
python -m unittest discover -s tests -v
```

---

## 🌐 Industrial Automation AI Ecosystem (`jkdodin2003`)

| Repository | Domain & Capabilities |
| :--- | :--- |
| **[`eplan-electrical-schematic-skill`](https://github.com/jkdodin2003/eplan-electrical-schematic-skill)** *(This Repo)* | EPLAN Electric P8 (2.7–2.9 & 2022–2027) native API schematics, legacy rework & `.zw1` 5-gate QA |
| **[`autocad-electrical-schematic-skill`](https://github.com/jkdodin2003/autocad-electrical-schematic-skill)** | Headless AutoCAD / ACADE (2020–2027+) TrustedDWG schematics, retrofits & 1:1 cabinet layouts |
| **[`inovance-autoshop-mcp`](https://github.com/jkdodin2003/inovance-autoshop-mcp)** | Zero-GUI Headless MCP & Skill for Inovance AutoShop PLCs (H5U / Easy / H3U, 50+ models) |
| **[`xinje-automation-mcp`](https://github.com/jkdodin2003/xinje-automation-mcp)** | Zero-GUI Headless MCP & Skill for Xinje PLC (`XDPPro` LD/C/ST) & TouchWin HMI (`.txp`) |
| **[`proface-gpproex-mcp`](https://github.com/jkdodin2003/proface-gpproex-mcp)** | Zero-GUI Headless MCP & Skill for Pro-face GP-Pro EX (`.prx`/`.prxe`, 231 HMIs, 132 PLC drivers) |
| **[`ai-ics-guide`](https://github.com/jkdodin2003/ai-ics-guide)** | Desktop AI ICS Playbook & Launcher (Tauri v2) to assemble deployment prompts & SOPs in one click |

---

## 📄 License & Credits

Released under the [MIT License](./LICENSE). See full credits & references in [中文主文档](./README.md). This independent open-source project is not affiliated with EPLAN GmbH & Co. KG.
