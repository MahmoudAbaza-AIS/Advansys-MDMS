"""Extract headings, paragraphs and tables from .docx/.pptx files to Markdown.

Standard library only (zipfile + xml.etree). Used to read reference documents
locally; output goes to reference/_extracted/ which is git-ignored.

Usage: python -I tools/docs/extract_office_text.py <input-dir> <output-dir>
"""
from __future__ import annotations

import re
import sys
import zipfile
from pathlib import Path
from xml.etree import ElementTree as ET

W = "{http://schemas.openxmlformats.org/wordprocessingml/2006/main}"
A = "{http://schemas.openxmlformats.org/drawingml/2006/main}"


def _para_text(p: ET.Element) -> str:
    parts = []
    for node in p.iter():
        if node.tag == W + "t" and node.text:
            parts.append(node.text)
        elif node.tag == W + "tab":
            parts.append("\t")
        elif node.tag == W + "br":
            parts.append(" ")
    return "".join(parts).strip()


def _style(p: ET.Element) -> str:
    ppr = p.find(W + "pPr")
    if ppr is None:
        return ""
    ps = ppr.find(W + "pStyle")
    return ps.get(W + "val", "") if ps is not None else ""


def docx_to_md(path: Path) -> str:
    with zipfile.ZipFile(path) as z:
        root = ET.fromstring(z.read("word/document.xml"))
        media = [n for n in z.namelist() if n.startswith("word/media/")]
    body = root.find(W + "body")
    out: list[str] = [f"<!-- extracted from {path.name}; images: {len(media)} -->"]
    for el in body:
        if el.tag == W + "p":
            t = _para_text(el)
            if not t:
                continue
            st = _style(el)
            m = re.match(r"(?i)heading\s*(\d)", st) or re.match(r"(?i)^(title)$", st)
            if m:
                lvl = 1 if m.group(1).lower() == "title" else int(m.group(1)) + 1
                out.append("\n" + "#" * min(lvl, 6) + " " + t)
            else:
                out.append(t)
        elif el.tag == W + "tbl":
            rows = []
            for tr in el.iter(W + "tr"):
                cells = []
                for tc in tr.findall(W + "tc"):
                    cells.append(" ".join(_para_text(p) for p in tc.iter(W + "p")).replace("|", "\\|").strip())
                rows.append(cells)
            if rows:
                width = max(len(r) for r in rows)
                out.append("")
                for i, r in enumerate(rows):
                    r = r + [""] * (width - len(r))
                    out.append("| " + " | ".join(r) + " |")
                    if i == 0:
                        out.append("|" + "---|" * width)
                out.append("")
    return "\n".join(out) + "\n"


def pptx_to_md(path: Path) -> str:
    out = [f"<!-- extracted from {path.name} -->"]
    with zipfile.ZipFile(path) as z:
        slides = sorted(
            (n for n in z.namelist() if re.match(r"ppt/slides/slide\d+\.xml$", n)),
            key=lambda n: int(re.findall(r"\d+", n)[0]),
        )
        for n in slides:
            root = ET.fromstring(z.read(n))
            num = re.findall(r"\d+", n)[0]
            out.append(f"\n## Slide {num}")
            for p in root.iter(A + "p"):
                t = "".join(x.text or "" for x in p.iter(A + "t")).strip()
                if t:
                    out.append(t)
    return "\n".join(out) + "\n"


def main() -> int:
    src, dst = Path(sys.argv[1]), Path(sys.argv[2])
    dst.mkdir(parents=True, exist_ok=True)
    for f in sorted(src.iterdir()):
        if f.suffix == ".docx":
            text = docx_to_md(f)
        elif f.suffix == ".pptx":
            text = pptx_to_md(f)
        else:
            continue
        (dst / (f.stem + ".md")).write_text(text, encoding="utf-8")
        print(f"{f.name}: {len(text.splitlines())} lines")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
