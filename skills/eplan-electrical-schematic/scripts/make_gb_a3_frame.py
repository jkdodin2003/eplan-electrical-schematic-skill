#!/usr/bin/env python3
"""
EPLAN Electric P8 参数化中文国标 GB/IEC A3 图框 (.fn1) 生成器。
核心特性：
1) 自动探测本机 EPLAN 公共图框目录下的 GB_A3_002.fn1（或其他 A3 .fn1）作为结构底座；
2) 将 EPLAN O21 内部网格属性 (A261=10×40mm, A262=6×43.5mm, A263=10/25) 与可见行列号 (1..10, A..F) 100% 物理对齐；
3) 绑定动态属性字段 11011 (页标题 PAGE_NOMINATIOMN) 与 11012 (页码 PAGE_COUNTER)；
4) 支持 --install-to-eplan 自动拷贝到本机 EPLAN 主数据图框目录，便于 Masterdata().AddToProjectEx 直接导入。
"""

import argparse
import shutil
import sys
from copy import deepcopy
from pathlib import Path
from xml.etree import ElementTree as ET

sys.stdout.reconfigure(encoding="utf-8", errors="replace")


def find_base_frame() -> Path:
    search_roots = [
        Path(r"C:\Users\Public\EPLAN\Data\图框"),
        Path(r"C:\Users\Public\EPLAN\Data\PlotFrames"),
    ]
    preferred = ["GB_A3_002.fn1", "GB_A3_001.fn1", "FN1_001.fn1"]
    for root in search_roots:
        if not root.exists():
            continue
        for name in preferred:
            hits = list(root.rglob(name))
            if hits:
                return hits[0]
        any_fn1 = list(root.rglob("*.fn1"))
        if any_fn1:
            return any_fn1[0]
    raise FileNotFoundError("未在本机 EPLAN 公共数据目录找到 .fn1 基模板，请用 --base-fn1 显式指定。")


def build_frame(args: argparse.Namespace) -> Path:
    base_fn1 = Path(args.base_fn1) if args.base_fn1 else find_base_frame()
    print(f"[Frame] Using base template: {base_fn1}")

    root = ET.parse(base_fn1).getroot()
    root.set("Name", args.name)
    root.set("Source", "")
    root.set("SourceProject", "")

    frame = root.find("O21")
    if frame is None:
        raise ValueError(f"基模板缺少 O21 节点: {base_fn1}")

    frame.set("A902", args.name)
    # 10 列 × 40 mm = 400 mm (x: 10..410)，6 行 × 43.5 mm = 261 mm (y: 25..286)
    frame.set("A261", ";".join(["40"] * 10))
    frame.set("A262", ";".join(["43.5"] * 6))
    frame.set("A263", "10/25")

    props = frame.find("P11")
    props.set("P12033", "420")
    props.set("P12034", "297")
    props.set("P18011", f"zh_CN@{args.project} GB/IEC A3 电气图框;")

    line_tpl = deepcopy(frame.find("O31"))
    text_tpl = deepcopy(frame.find("O30"))
    field_candidates = [e for e in frame.findall("O53") if e.get("A771") == "11011"]
    if not field_candidates:
        field_candidates = frame.findall("O53")
    field_tpl = deepcopy(field_candidates[0])

    for child in list(frame):
        if child is not props:
            frame.remove(child)

    def add(el):
        el.set("A1", el.tag[1:] + "/" + str(740000 + len(frame)))
        frame.append(el)

    def fline(x1, y1, x2, y2, w=0.18):
        e = deepcopy(line_tpl)
        e.attrib.update(A531=f"{x1}/{y1}", A532=f"{x2}/{y2}", A412="0", A414=str(w))
        add(e)

    def fplace(e, x, y, h, align):
        e.attrib.update(A501=f"{x}/{y}", A412="0", A506="0")
        style_node = e.find("S54x505")
        if style_node is not None:
            style_node.attrib.update(A961=str(h), A965="0", A966=str(align), A967="0", A968="0")
        add(e)

    def flabel(val, x, y, h, align=4):
        e = deepcopy(text_tpl)
        e.set("A511", "zh_CN@" + val + ";")
        fplace(e, x, y, h, align)

    def ffield(pid, x, y, h, align=4):
        e = deepcopy(field_tpl)
        e.set("A771", str(pid))
        e.set("A772", "0")
        e.set("A773", "0")
        fplace(e, x, y, h, align)

    # 外框 (0.35 mm) 与内框 (0.25 / 0.35 mm)
    for x1, y1, x2, y2 in [(5, 5, 415, 5), (415, 5, 415, 292), (415, 292, 5, 292), (5, 292, 5, 5)]:
        fline(x1, y1, x2, y2, 0.35)
    fline(5, 286, 415, 286, 0.25)
    fline(5, 25, 415, 25, 0.35)
    fline(10, 25, 10, 286, 0.25)
    fline(410, 25, 410, 286, 0.25)

    # 顶部 1..10 列网格刻度
    for n in range(10):
        x = 10 + n * 40
        if n > 0:
            fline(x, 286, x, 292, 0.18)
        flabel(str(n + 1), x + 20, 289.0, 2.3, 5)

    # 左右 A..F 行网格刻度
    for n in range(6):
        y_top = 286 - n * 43.5
        if n > 0:
            fline(5, y_top, 10, y_top, 0.18)
            fline(410, y_top, 415, y_top, 0.18)
        yc = y_top - 21.75
        flabel(chr(65 + n), 7.5, yc, 2.3, 5)
        flabel(chr(65 + n), 412.5, yc, 2.3, 5)

    # 底部中文国标标题栏 (y = 5..25)
    for x in [108, 224, 304, 346, 384]:
        fline(x, 5, x, 25, 0.25)
    fline(5, 15, 108, 15, 0.18)
    fline(304, 15, 415, 15, 0.18)
    fline(318, 5, 318, 25, 0.18)
    fline(358, 5, 358, 25, 0.18)
    fline(396, 15, 396, 25, 0.18)

    # 栏 1：单位与部门
    flabel(args.company, 56.5, 20.0, 2.6, 5)
    flabel(args.dept, 56.5, 10.0, 2.05, 5)
    # 栏 2：项目名称
    flabel("项目名称", 111.5, 21.5, 1.85, 4)
    flabel(args.project, 111.5, 12.0, 2.75, 4)
    # 栏 3：图纸名称（动态读取页面属性 11011）
    flabel("图纸名称", 227.5, 21.5, 1.85, 4)
    ffield(11011, 227.5, 12.0, 2.95, 4)
    # 栏 4：设计与审核
    flabel("设计", 311.0, 20.0, 2.0, 5)
    flabel(args.designer, 332.0, 20.0, 2.35, 5)
    flabel("审核", 311.0, 10.0, 2.0, 5)
    flabel(args.reviewer, 332.0, 10.0, 2.35, 5)
    # 栏 5：日期与图幅
    flabel("日期", 352.0, 20.0, 2.0, 5)
    flabel(args.date, 371.0, 20.0, 2.1, 5)
    flabel("图幅", 352.0, 10.0, 2.0, 5)
    flabel("A3 / IEC", 371.0, 10.0, 2.15, 5)
    # 栏 6：图号与动态页码（11012）
    flabel("图号", 390.0, 20.0, 2.0, 5)
    flabel(args.drawing_no, 405.5, 20.0, 2.1, 5)
    flabel("第", 388.0, 10.0, 1.95, 5)
    ffield(11012, 394.5, 10.0, 2.25, 5)
    flabel(f"/ {args.total_pages} 页", 404.8, 10.0, 1.95, 5)

    out_dir = Path(args.out_dir)
    out_dir.mkdir(parents=True, exist_ok=True)
    out_path = out_dir / f"{args.name}.fn1"
    ET.ElementTree(root).write(out_path, encoding="utf-8", xml_declaration=True)
    print(f"[Frame] Generated: {out_path}")

    if args.install_to_eplan:
        target = base_fn1.parent / out_path.name
        shutil.copy2(out_path, target)
        print(f"[Frame] Installed to EPLAN master data: {target}")

    return out_path


def main():
    parser = argparse.ArgumentParser(description="生成 EPLAN 中文国标 GB/IEC A3 自定义图框 (.fn1)")
    parser.add_argument("--name", required=True, help="图框名称（不含 .fn1，如 PROJ_GB_A3）")
    parser.add_argument("--company", required=True, help="单位 / 公司 / 学院名称")
    parser.add_argument("--dept", default="电气自动化工程部", help="部门 / 专业班级")
    parser.add_argument("--project", required=True, help="项目名称")
    parser.add_argument("--designer", default="电气工程师", help="设计人")
    parser.add_argument("--reviewer", default="审核工程师", help="审核人")
    parser.add_argument("--date", default="2026-12-01", help="设计日期 (YYYY-MM-DD)")
    parser.add_argument("--drawing-no", default="EL-01", help="图号")
    parser.add_argument("--total-pages", type=int, default=3, help="总页数")
    parser.add_argument("--out-dir", default=".", help="输出目录")
    parser.add_argument("--base-fn1", default="", help="可选：显式指定基模板 .fn1 路径")
    parser.add_argument("--install-to-eplan", action="store_true", help="同时拷贝到本机 EPLAN 图框主数据目录")
    args = parser.parse_args()
    build_frame(args)


if __name__ == "__main__":
    main()
