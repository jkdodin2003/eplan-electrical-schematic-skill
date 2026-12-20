#!/usr/bin/env python3
"""
EPLAN 导出 PDF 自动化视觉与几何质检脚本。
功能：
  1) 检查图幅物理尺寸（默认断言 A3: 420×297 mm，支持 --format A1/A3/ANY）；
  2) 将每页渲染为高清 PNG（默认 180 DPI）供 AI 逐页目检；
  3) 基于 pdfplumber 扫描每页文字边界盒的重叠碰撞与越框风险；
  4) 扫描图面正文 + PDF 文档元数据（Info 字典与 XMP）中的禁用残留词（如模板旧人名、本机用户名或临时测试后缀）；
  5) 支持 --compare <restored.pdf> 逐页像素级比对原工程 PDF 与独立还原 PDF 是否 0 差异。

依赖：pip install pypdfium2 pdfplumber pillow numpy pypdf
"""

import argparse
import hashlib
import os
import sys
from pathlib import Path

sys.stdout.reconfigure(encoding="utf-8", errors="replace")

PT_TO_MM = 25.4 / 72.0


def box_overlap_area(a, b):
    dx = min(a[2], b[2]) - max(a[0], b[0])
    dy = min(a[3], b[3]) - max(a[1], b[1])
    if dx <= 0 or dy <= 0:
        return 0.0
    return dx * dy


def render_pages(pdf_path: Path, out_dir: Path, dpi: int):
    import pypdfium2 as pdfium

    out_dir.mkdir(parents=True, exist_ok=True)
    doc = pdfium.PdfDocument(str(pdf_path))
    scale = dpi / 72.0
    png_paths = []
    for i, page in enumerate(doc):
        pil_img = page.render(scale=scale).to_pil().convert("RGB")
        p = out_dir / f"page_{i + 1:02d}.png"
        pil_img.save(p)
        png_paths.append(p)
    return len(doc), png_paths


def audit_geometry_and_text(pdf_path: Path, expected_fmt: str, forbidden_words: list):
    import pdfplumber

    issues = []
    with pdfplumber.open(str(pdf_path)) as pdf:
        for idx, page in enumerate(pdf.pages, start=1):
            w_mm = float(page.width) * PT_TO_MM
            h_mm = float(page.height) * PT_TO_MM
            print(f"[Page {idx}] Size = {w_mm:.1f} x {h_mm:.1f} mm")

            if expected_fmt == "A3":
                if abs(w_mm - 420.0) > 1.0 or abs(h_mm - 297.0) > 1.0:
                    issues.append(f"Page {idx}: 图幅尺寸非 A3 ({w_mm:.1f}x{h_mm:.1f} mm)")
            elif expected_fmt == "A1":
                if abs(w_mm - 841.0) > 1.5 or abs(h_mm - 594.0) > 1.5:
                    issues.append(f"Page {idx}: 图幅尺寸非 A1 ({w_mm:.1f}x{h_mm:.1f} mm)")

            full_text = page.extract_text() or ""
            for bad in forbidden_words:
                if bad and bad.lower() in full_text.lower():
                    issues.append(f"Page {idx}: 发现禁用残留词 '{bad}'")

            words = page.extract_words(x_tolerance=1.2, y_tolerance=1.2)
            boxes = []
            for w in words:
                x0 = float(w["x0"]) * PT_TO_MM
                x1 = float(w["x1"]) * PT_TO_MM
                top = float(w["top"]) * PT_TO_MM
                bottom = float(w["bottom"]) * PT_TO_MM
                y0 = h_mm - bottom
                y1 = h_mm - top
                txt = w["text"].strip()
                if not txt:
                    continue
                # 外框越界检测 (A3 外框 5..415, 5..292)
                if expected_fmt == "A3":
                    if x0 < 4.0 or x1 > 416.0 or y0 < 4.0 or y1 > 293.0:
                        issues.append(f"Page {idx}: 文本越出外框 '{txt}' @ ({x0:.1f},{y0:.1f})-({x1:.1f},{y1:.1f})")
                boxes.append((x0, y0, x1, y1, txt))

            # 检测非同行的严重文字重叠
            overlap_hits = 0
            for i in range(len(boxes)):
                a = boxes[i]
                area_a = max((a[2] - a[0]) * (a[3] - a[1]), 1e-6)
                for j in range(i + 1, len(boxes)):
                    b = boxes[j]
                    area_b = max((b[2] - b[0]) * (b[3] - b[1]), 1e-6)
                    ov = box_overlap_area(a, b)
                    ratio = ov / min(area_a, area_b)
                    if ratio > 0.22:
                        overlap_hits += 1
                        if overlap_hits <= 12:
                            issues.append(
                                f"Page {idx}: 文字重叠 ({ratio:.0%}) '{a[4]}' <-> '{b[4]}' @ ({a[0]:.1f},{a[1]:.1f})"
                            )
            print(f"[Page {idx}] Words={len(boxes)}, TextOverlapWarnings={overlap_hits}")
    return issues


def audit_pdf_metadata(pdf_path: Path, forbidden_words: list):
    issues = []
    if not forbidden_words:
        return issues
    try:
        from pypdf import PdfReader
    except ImportError:
        print("[Metadata] 跳过 Info/XMP 深度扫描（未安装 pypdf，建议 pip install pypdf）")
        return issues

    reader = PdfReader(str(pdf_path))
    meta = reader.metadata or {}
    for k, v in meta.items():
        if v is None:
            continue
        vs = str(v)
        for bad in forbidden_words:
            if bad and bad.lower() in vs.lower():
                issues.append(f"PDF Metadata[{k}]: 发现禁用残留词 '{bad}' -> '{vs}'")

    xmp_raw = ""
    try:
        xmp = reader.xmp_metadata
        if xmp is not None and getattr(xmp, "stream", None) is not None:
            xmp_raw = xmp.stream.get_data().decode("utf-8", errors="replace")
    except Exception:
        xmp_raw = ""
    if xmp_raw:
        for bad in forbidden_words:
            if bad and bad.lower() in xmp_raw.lower():
                issues.append(f"PDF XMP Metadata: 发现禁用残留词 '{bad}'")
    print(f"[Metadata] Scanned Info keys={len(meta)}, XMP bytes={len(xmp_raw)}")
    return issues


def compare_pdfs_pixelwise(pdf_a: Path, pdf_b: Path, dpi: int = 144):
    import numpy as np
    import pypdfium2 as pdfium

    doc_a = pdfium.PdfDocument(str(pdf_a))
    doc_b = pdfium.PdfDocument(str(pdf_b))
    if len(doc_a) != len(doc_b):
        return [f"页数不一致: {len(doc_a)} vs {len(doc_b)}"]

    scale = dpi / 72.0
    diffs = []
    for i in range(len(doc_a)):
        arr_a = np.asarray(doc_a[i].render(scale=scale).to_pil().convert("RGB"))
        arr_b = np.asarray(doc_b[i].render(scale=scale).to_pil().convert("RGB"))
        if arr_a.shape != arr_b.shape:
            diffs.append(f"Page {i + 1}: 尺寸不一致 {arr_a.shape} vs {arr_b.shape}")
            continue
        diff_px = int((arr_a != arr_b).any(axis=2).sum())
        print(f"[Compare Page {i + 1}] Differing pixels @ {dpi} dpi = {diff_px}")
        if diff_px > 0:
            diffs.append(f"Page {i + 1}: 存在 {diff_px} 个差异像素")
    return diffs


def main():
    parser = argparse.ArgumentParser(description="EPLAN 导出 PDF 渲染与自动化质检脚本")
    parser.add_argument("pdf", help="待检测的 EPLAN 导出 PDF 路径")
    parser.add_argument("--out-dir", default="qa_renders", help="高清 PNG 渲染输出目录")
    parser.add_argument("--dpi", type=int, default=180, help="渲染 DPI（默认 180）")
    parser.add_argument("--format", choices=["A3", "A1", "ANY"], default="A3", help="期望图幅")
    parser.add_argument(
        "--forbid",
        default="Administrator,ESS_Sample,TemplateUser,_独立还原核验",
        help="逗号分隔的禁用模板/内部残留词（同时检查正文与 PDF Info/XMP 元数据）",
    )
    parser.add_argument(
        "--forbid-env-user",
        action="store_true",
        help="自动把当前操作系统登录用户名加入禁用残留词列表，防止本机用户名泄露到标题栏或 PDF 元数据",
    )
    parser.add_argument("--compare", default="", help="可选：与独立还原导出的 PDF 逐页像素级对比")
    args = parser.parse_args()

    pdf_path = Path(args.pdf).resolve()
    if not pdf_path.exists():
        raise FileNotFoundError(pdf_path)

    sha = hashlib.sha256(pdf_path.read_bytes()).hexdigest()
    print(f"[Audit] PDF = {pdf_path}")
    print(f"[Audit] SHA256 = {sha}")

    pages, pngs = render_pages(pdf_path, Path(args.out_dir), args.dpi)
    print(f"[Render] Rendered {pages} pages to {Path(args.out_dir).resolve()}")
    for p in pngs:
        print(f"  -> {p}")

    forbid = [x.strip() for x in args.forbid.split(",") if x.strip()]
    if args.forbid_env_user:
        env_user = (os.environ.get("USERNAME") or os.environ.get("USER") or "").strip()
        if env_user and env_user.lower() not in [x.lower() for x in forbid]:
            forbid.append(env_user)
    issues = audit_geometry_and_text(pdf_path, args.format, forbid)
    issues.extend(audit_pdf_metadata(pdf_path, forbid))

    if args.compare:
        cmp_issues = compare_pdfs_pixelwise(pdf_path, Path(args.compare).resolve())
        issues.extend(cmp_issues)

    if issues:
        print("\n[AUDIT WARNINGS / ISSUES]:")
        for item in issues:
            print("  - " + item)
        sys.exit(2)

    print("\n[AUDIT PASS] 尺寸、文本防重叠、禁用词清零（及像素一致率）全部通过！请继续人工/AI 逐页目检 PNG。")


if __name__ == "__main__":
    main()
