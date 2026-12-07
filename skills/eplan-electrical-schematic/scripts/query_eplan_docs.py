#!/usr/bin/env python3
"""
零依赖 EPLAN 官方文档 RAG 检索客户端（纯 Python 标准库，无需安装 MCP 或第三方包）。
对接 Canary-ECAD 维护的免费公开 EPLAN P8 文档检索端点（无需 API Key）：
  - keyword  模式 (默认): https://rag2027.covaga.xyz/search  (SQLite FTS5/bm25，最适合查精确 Action 名、API 类/属性、报错码)
  - semantic 模式       : https://rag2026.covaga.xyz/search  (向量语义搜索，最适合用自然语言描述行为但不确定专有名词时)

用法示例：
  python query_eplan_docs.py "FindAction"
  python query_eplan_docs.py "export project pdf parameters" --mode semantic --top 5
"""

import argparse
import json
import sys
import urllib.error
import urllib.request

sys.stdout.reconfigure(encoding="utf-8", errors="replace")

ENDPOINTS = {
    "keyword": "https://rag2027.covaga.xyz/search",
    "semantic": "https://rag2026.covaga.xyz/search",
}


def query_rag(query: str, mode: str, top_k: int, timeout: int):
    url = ENDPOINTS[mode]
    payload = json.dumps({"query": query, "topK": top_k}).encode("utf-8")
    req = urllib.request.Request(
        url,
        data=payload,
        headers={
            "Content-Type": "application/json",
            "User-Agent": "eplan-electrical-schematic-skill/2.0",
        },
        method="POST",
    )
    with urllib.request.urlopen(req, timeout=timeout) as resp:
        raw = resp.read().decode("utf-8", errors="replace")
        return json.loads(raw)


def main():
    parser = argparse.ArgumentParser(description="查询免费公开 EPLAN Electric P8 2026/2027 官方文档 RAG")
    parser.add_argument("query", help="英文检索关键词（推荐简短精确，如 'PagePropertyList' 或 'export pdf scheme'）")
    parser.add_argument("--mode", choices=["keyword", "semantic"], default="keyword", help="检索模式（默认 keyword 查精确名）")
    parser.add_argument("--top", type=int, default=5, help="返回条数（默认 5）")
    parser.add_argument("--timeout", type=int, default=20, help="HTTP 超时秒数")
    args = parser.parse_args()

    try:
        data = query_rag(args.query, args.mode, args.top, args.timeout)
    except urllib.error.URLError as e:
        print(f"[RAG OFFLINE] 无法连接云端文档索引 ({ENDPOINTS[args.mode]}): {e}", file=sys.stderr)
        print("提示：请改用本地 scripts/ReflectIds.cs 与 scripts/ProbeSymbols.cs 直接实测本机 EPLAN！", file=sys.stderr)
        sys.exit(1)

    results = data.get("results", data if isinstance(data, list) else [])
    print(f"=== EPLAN Docs RAG [{args.mode}] | query='{args.query}' | hits={len(results)} ===")
    for i, item in enumerate(results, start=1):
        title = item.get("title") or item.get("source") or item.get("path") or f"Result #{i}"
        score = item.get("score", "")
        text = (item.get("text") or item.get("content") or item.get("snippet") or "").strip()
        print(f"\n--- [{i}] {title} (score={score}) ---")
        print(text[:1200])


if __name__ == "__main__":
    main()
