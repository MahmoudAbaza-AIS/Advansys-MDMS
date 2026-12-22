"""Build the Word deliverables from the Markdown sources on the Advansys template.

Usage (from the repository root):
    python tools/docs/build_word.py [--template "AIS Template (1).docx"] [--out docs/word] [--date 2026-12-21]

Each document is a copy of the template:
- the cover page, header and footer keep the template's layout;
- the cover type label, cover table, footer code, document information tables and core properties are filled in;
- the template's sample body ("Introduction", "Purpose", "Scope", "Policy") is replaced by the Markdown content;
- the table of contents is rebuilt from the headings and marked for update when Word opens the file.

The Markdown files stay the editable source. Do not edit the generated .docx files by hand.
Needs python-docx (MIT licence).
"""
from __future__ import annotations

import argparse
import datetime as dt
import re
import sys
from pathlib import Path

import docx
from docx.enum.text import WD_BREAK
from docx.oxml import OxmlElement
from docx.oxml.ns import qn
from docx.shared import Cm, Pt, RGBColor
from docx.table import Table
from docx.text.paragraph import Paragraph

ROOT = Path(__file__).resolve().parents[2]
BRAND = "2C6AA6"
PREPARED_BY = "Mahmoud Abaza"
APPROVER = "Mahmoud Abbas"
CONFIDENTIALITY = "Advansys Confidential"
VERSION = "1.0"
OPEN_DECISIONS = "SRS v0.3 (Q-01), Q-04, Q-05, Q-06, Q-07, Q-09, Q-21 and Q-25 (SqlClient SNI licence)"
DOCUMENT_FONT = "Aptos"  # decision brief: "Aptos in documents, Manrope in the app" (Q-24 resolved 2026-12-21)

EVIDENCE = [
    "docs/project/evidence/local-run-2026-12-13-publish.md",
    "docs/project/evidence/m2-simulator.md",
    "docs/project/evidence/data-providers.md",
    "docs/project/evidence/baseline-2026-12-16.md",
    "docs/project/evidence/phase-b-2026-12-16.md",
    "docs/project/evidence/phase-c1-overview-2026-12-16.md",
    "docs/project/evidence/phase-c2-masterdata-2026-12-17.md",
    "docs/project/evidence/phase-c3-measurement-2026-12-17.md",
    "docs/project/evidence/load-benchmark-2026-12-20.md",
    "docs/project/evidence/release-2026-12-21.md",
    "docs/project/evidence/follow-up-2026-12-21.md",
    "docs/project/evidence/phase-f-2026-12-21.md",
    "docs/project/evidence/oracle-decision-request.md",
    "docs/project/evidence/role-matrix-approval.md",
    "docs/project/evidence/i18n-review/summary.md",
    "docs/project/evidence/i18n-review/formats.md",
]

DOCUMENTS = [
    dict(file="ADV-MDMS-Local-Run-and-Publish-Pack.docx", ref="ADV-MDMS-PUB-001",
         title="Local Run and Publish Document", single=True,
         sources=["docs/ADV-MDMS-Local-Run-and-Publish-Pack.md"],
         summary="Local run of the MDMS solution, scoring of the 32 decisions, release candidate 0.1.0"),
    dict(file="ADV-MDMS-M1-Architecture-and-Database-Design.docx", ref="ADV-MDMS-ARC-001",
         title="Architecture and Database Design",
         sources=["docs/architecture/c4-initial.md", "docs/architecture/c4-components.md",
                  "docs/architecture/c4-code.md", "docs/architecture/sequence-diagrams.md",
                  "docs/architecture/deployment.md", "docs/adr/README.md",
                  *[f"docs/adr/{n}" for n in [
                      "0001-source-precedence-and-evidence.md", "0002-plain-adonet-data-layer.md",
                      "0003-generated-schema-from-one-model.md", "0004-database-identities.md",
                      "0005-partitioning-and-retention.md", "0006-utc-storage-local-business-day.md",
                      "0007-api-documentation-scalar.md", "0008-in-house-mediator.md", "0009-layer-boundaries.md"]],
                  "docs/database/erd.md", "docs/database/data-dictionary.md"],
         summary="C4 levels 1-4, sequences, deployment, ADRs, ERD and data dictionary"),
    dict(file="ADV-MDMS-Technical-Documentation.docx", ref="ADV-MDMS-TEC-001",
         title="Technical Documentation",
         sources=["docs/technical/configuration-reference.md", "docs/technical/technology-inventory.md",
                  "docs/technical/vee-and-ingestion-rules.md", "docs/technical/sizing-model.md"],
         summary="Configuration reference, technology inventory, VEE rules, sizing model"),
    dict(file="ADV-MDMS-Installation-and-Operations-Guide.docx", ref="ADV-MDMS-INS-001",
         title="Installation and Operations Guide",
         sources=["docs/deployment/README.md", "docs/deployment/startup-guide.md",
                  "docs/deployment/windows-server-iis.md", "docs/deployment/identity-providers.md", "docs/architecture/deployment.md"],
         summary="Deployment guides, startup guide, Windows Server and IIS, identity providers"),
    dict(file="ADV-MDMS-HES-Simulator-Guide.docx", ref="ADV-MDMS-SIM-001",
         title="HES Simulator Guide",
         sources=["hes-simulator/README.md", "docs/project/evidence/m2-simulator.md"],
         summary="HES simulator guide and evidence"),
    dict(file="ADV-MDMS-User-Guide.docx", ref="ADV-MDMS-USR-001", title="User Guide",
         sources=["docs/user-guide.md"], summary="User guide"),
    dict(file="ADV-MDMS-Test-Plan-and-Report.docx", ref="ADV-MDMS-TST-001", title="Test Plan and Report",
         sources=["docs/project/test-plan.md", "docs/project/milestone-exit-criteria.md", *EVIDENCE], summary="Test plan and recorded evidence"),
]

NUMBER_PREFIX = re.compile(r"^(?:§\s*)?\d+(?:\.\d+)*\.?\s+(?=\S)")
INLINE = re.compile(r"(`[^`]+`)|(\*\*[^*]+\*\*)|(!?\[[^\]]*\]\([^)]+\))|(?<![\w*])\*(?!\s)([^*]+?)\*(?![\w*])")
LIST_ITEM = re.compile(r"^(\s*)([-*+]|\d+\.)\s+(.*)$")


# ---------------------------------------------------------------- template handling

def apply_document_font(document, font: str) -> int:
    """Set every text font of the template to `font` (decision 30 brief: "Aptos in documents").

    Changes the theme's major and minor Latin fonts, the style and default fonts, and any direct run fonts in the
    body, headers and footers. Code runs (Consolas) are left as they are. Layout, colours and sizes are unchanged.
    Returns the number of rFonts elements changed.
    """
    attrs = ("ascii", "hAnsi", "cs", "eastAsia")
    theme_attrs = ("asciiTheme", "hAnsiTheme", "cstheme", "eastAsiaTheme")
    changed = 0
    elements = [document.styles.element, document.element]
    for section in document.sections:
        for part in (section.header, section.footer, section.first_page_header, section.first_page_footer,
                     section.even_page_header, section.even_page_footer):
            if not part.is_linked_to_previous:
                elements.append(part._element)
    for root in elements:
        for rf in root.iter(qn("w:rFonts")):
            if rf.get(qn("w:ascii")) == "Consolas":
                continue
            for a in theme_attrs:
                rf.attrib.pop(qn(f"w:{a}"), None)
            for a in attrs:
                rf.set(qn(f"w:{a}"), font)
            changed += 1
    # Numbered-list labels: text fonts follow the document font; bullet glyph fonts (Symbol, Wingdings,
    # Courier New "o") stay, because the bullet characters are defined in those fonts.
    for rf in document.part.numbering_part.element.iter(qn("w:rFonts")):
        if rf.get(qn("w:ascii")) not in (None, "Symbol", "Wingdings", "Courier New"):
            for a in attrs:
                rf.set(qn(f"w:{a}"), font)
            changed += 1
    for rel in document.part.rels.values():
        if rel.reltype.endswith("/theme"):
            theme = rel.target_part
            xml = theme.blob.decode("utf-8")
            xml = re.sub(r'(<a:(?:major|minor)Font>\s*<a:latin typeface=")[^"]*(")', rf"\g<1>{font}\g<2>", xml)
            theme._blob = xml.encode("utf-8")
    return changed


class TemplateDoc:
    def __init__(self, template: Path):
        self.doc = docx.Document(str(template))
        body = self.doc.element.body
        children = list(body.iterchildren())
        texts = [Paragraph(e, self.doc).text.strip() if e.tag == qn("w:p") else None for e in children]
        sdt = next(i for i, e in enumerate(children) if e.tag == qn("w:sdt"))
        control = texts.index("Document Information and Control")
        self.toc = children[sdt]
        self.control_heading = children[control]
        self.cover_table, self.history, self.distribution, self.info, self.revisions = self.doc.tables[:5]
        for e in children[sdt + 1:control]:
            body.remove(e)
        self.toc_entries: list[tuple[int, str, str]] = []
        self.counters = [0, 0, 0, 0]
        self.bookmark = 0
        apply_document_font(self.doc, DOCUMENT_FONT)
        self.page_break()

    # ---- element creation, always placed before the document-control section
    def _place(self, element):
        self.control_heading.addprevious(element)
        return element

    def paragraph(self, style: str | None = "Normal", text: str | None = None) -> Paragraph:
        p = self.doc.add_paragraph(style=style)
        self._place(p._p)
        if text:
            add_inline(p, text)
        return p

    def page_break(self):
        p = self.paragraph()
        p.add_run().add_break(WD_BREAK.PAGE)

    def heading(self, level: int, text: str):
        text = NUMBER_PREFIX.sub("", strip_md(text)).strip() or text
        level = max(1, min(level, 4))
        self.counters[level - 1] += 1
        for i in range(level, 4):
            self.counters[i] = 0
        number = ".".join(str(n) for n in self.counters[:level])
        p = self.paragraph(f"Heading {level}")
        name = None
        if level <= 2:
            self.bookmark += 1
            name = f"_TocMdms{self.bookmark:04d}"
            start = OxmlElement("w:bookmarkStart")
            start.set(qn("w:id"), str(9000 + self.bookmark))
            start.set(qn("w:name"), name)
            p._p.append(start)
        p.add_run(text)
        if name:
            end = OxmlElement("w:bookmarkEnd")
            end.set(qn("w:id"), str(9000 + self.bookmark))
            p._p.append(end)
            self.toc_entries.append((level, number, text, name))

    def table(self, rows: list[list[str]]):
        cols = max(len(r) for r in rows)
        t = self.doc.add_table(rows=len(rows), cols=cols)
        self._place(t._tbl)
        t.style = self.doc.styles["Advansys Table temlate"]
        size = Pt(8) if cols > 4 else Pt(9)
        for r, row in enumerate(rows):
            for c in range(cols):
                cell = t.cell(r, c)
                p = cell.paragraphs[0]
                p.style = self.doc.styles["Table Column Heading" if r == 0 else "Table Content"]
                value = row[c] if c < len(row) else ""
                for i, line in enumerate(value.split("\n")):
                    if i:
                        p = cell.add_paragraph(style="Table Content")
                    add_inline(p, line, size=size, bold=r == 0, color="FFFFFF" if r == 0 else None)
                if r == 0:
                    shade(cell._tc, BRAND)
        mark_header_row(t)
        self.paragraph()

    def code(self, lines: list[str], lang: str):
        if lang == "mermaid":
            note = self.paragraph()
            run = note.add_run("Diagram source (Mermaid). Render it with any Mermaid viewer.")
            run.italic = True
            run.font.size = Pt(8)
        for line in lines or [""]:
            p = self.paragraph()
            shade_paragraph(p, "F2F2F2")  # before spacing and indent, so python-docx keeps the schema order
            fmt = p.paragraph_format
            fmt.space_before = fmt.space_after = Pt(0)
            fmt.left_indent = Cm(0.3)
            run = p.add_run(line.replace("\t", "    ") or " ")
            run.font.name = "Consolas"
            run._r.get_or_add_rPr().get_or_add_rFonts().set(qn("w:hAnsi"), "Consolas")
            run.font.size = Pt(8)
        self.paragraph()

    def image(self, path: Path, alt: str):
        p = self.paragraph()
        p.add_run().add_picture(str(path), width=Cm(15))
        if alt:
            cap = self.paragraph()
            r = cap.add_run(alt)
            r.italic = True
            r.font.size = Pt(8)

    # ---- template fields
    def fill(self, meta: dict, date: dt.date, sources: list[str]):
        when = date.strftime("%d-%b-%Y")
        set_cells(self.cover_table, 1, [meta["ref"], VERSION, when, CONFIDENTIALITY, PREPARED_BY,
                                        f"{APPROVER} (pending)"])
        set_row(self.history.rows[1], [VERSION, when, PREPARED_BY, "", f"{APPROVER} (pending)",
                                       "First issue on the Advansys template. " + meta["summary"], "All"])
        for row, name in zip(self.distribution.rows[1:], [f"{APPROVER} (requester)", PREPARED_BY,
                                                           "Advansys MDMS project team"]):
            set_cell(row.cells[1], name)
        set_cells(self.info, 1, [f"Advansys MDMS - {meta['title']}", f"docs/word/{meta['file']}", VERSION,
                                 when, "0", "-"])
        set_row(self.revisions.rows[1], ["0", when, PREPARED_BY, "No", VERSION])

        body = self.doc.element.body
        for t in body.iter(qn("w:t")):
            if t.text == "Policy" and any(a.tag == qn("w:txbxContent") for a in t.iterancestors()):
                t.text = meta["title"]
            elif t.text and t.text.strip() == "Aug-2026":
                t.text = date.strftime("%b-%Y")
        # The template's cover has only the logo at the top. Text added to the first paragraph is drawn over the
        # logo, so the cover keeps the template layout and the product name stays in the document information table.

        footer_code = f"{meta['ref']} V{VERSION} {date.strftime('%b %Y')}"
        for section in self.doc.sections:
            for part in (section.first_page_footer, section.footer):
                ts = list(part._element.iter(qn("w:t")))
                for i, t in enumerate(ts):
                    if t.text == "AIS_ ":
                        t.text = footer_code
                        for follower in ts[i + 1:i + 9]:
                            follower.text = ""

        props = self.doc.core_properties
        props.title = f"Advansys MDMS - {meta['title']}"
        props.subject = meta["summary"]
        props.author = PREPARED_BY
        props.last_modified_by = PREPARED_BY
        props.keywords = meta["ref"]
        props.comments = (f"Generated by tools/docs/build_word.py from {len(sources)} Markdown source(s); "
                          "see the chapter About this document")[:255]
        props.revision = 1
        stamp = dt.datetime.combine(date, dt.time(12, 0))
        props.created = props.modified = stamp
        props.last_printed = stamp
        for part in self.doc.part.package.parts:
            if str(part.partname) == "/docProps/custom.xml":
                xml = part.blob.decode("utf-8")
                xml = re.sub(r'<property [^>]*name="(GrammarlyDocumentId|_dlc_DocIdItemGuid)".*?</property>', "",
                             xml, flags=re.S)
                part._blob = xml.encode("utf-8")

        settings = self.doc.settings.element
        if settings.find(qn("w:updateFields")) is None:
            upd = OxmlElement("w:updateFields")
            upd.set(qn("w:val"), "true")
            settings.append(upd)

        Paragraph(self.control_heading, self.doc).paragraph_format.page_break_before = True
        self._trim_trailing_empty_paragraphs()
        self._rebuild_toc()

    def _trim_trailing_empty_paragraphs(self):
        """Removes the empty paragraphs after the last document-control table.

        The template ends with several empty paragraphs after its last table, and one of them holds a drawing.
        When the document-control section fills its page, the empty paragraphs move to a further, blank page.
        Empty paragraphs without a drawing are removed; the paragraph with the drawing stays.
        """
        body = self.doc.element.body
        children = list(body.iterchildren())
        tables = [i for i, e in enumerate(children) if e.tag == qn("w:tbl")]
        if not tables:
            return
        for e in children[tables[-1] + 1:]:
            if e.tag != qn("w:p"):
                continue
            text = "".join(t.text or "" for t in e.iter(qn("w:t"))).strip()
            has_drawing = any(True for _ in e.iter(qn("w:drawing"))) or any(True for _ in e.iter(qn("w:pict")))
            has_section = any(True for _ in e.iter(qn("w:sectPr")))
            if not text and not has_drawing and not has_section:
                body.remove(e)

    def _rebuild_toc(self):
        content = self.toc.find(qn("w:sdtContent"))
        paras = content.findall(qn("w:p"))
        for p in paras[2:]:
            content.remove(p)
        entries = self.toc_entries or [(1, "1", "Contents", None)]
        for i, (level, number, text, anchor) in enumerate(entries):
            p = OxmlElement("w:p")
            ppr = OxmlElement("w:pPr")
            style = OxmlElement("w:pStyle")
            style.set(qn("w:val"), f"TOC{level}")
            ppr.append(style)
            p.append(ppr)
            if i == 0:
                p.append(fld("begin"))
                p.append(instr(' TOC \\o "1-2" \\h \\z \\u '))
                p.append(fld("separate"))
            link = OxmlElement("w:hyperlink")
            if anchor:
                link.set(qn("w:anchor"), anchor)
            link.append(text_run(f"{number}\t{text}"))
            p.append(link)
            if i == len(entries) - 1:
                p.append(fld("end"))
            content.append(p)

    def save(self, path: Path):
        path.parent.mkdir(parents=True, exist_ok=True)
        self.doc.save(str(path))


# ---------------------------------------------------------------- XML helpers

def fld(kind: str):
    r = OxmlElement("w:r")
    f = OxmlElement("w:fldChar")
    f.set(qn("w:fldCharType"), kind)
    r.append(f)
    return r


def instr(code: str):
    r = OxmlElement("w:r")
    t = OxmlElement("w:instrText")
    t.set(qn("xml:space"), "preserve")
    t.text = code
    r.append(t)
    return r


def text_run(text: str):
    r = OxmlElement("w:r")
    parts = text.split("\t")
    for i, part in enumerate(parts):
        if i:
            r.append(OxmlElement("w:tab"))
        t = OxmlElement("w:t")
        t.set(qn("xml:space"), "preserve")
        t.text = part
        r.append(t)
    return r


def shade(tc, color: str):
    tcpr = tc.get_or_add_tcPr()
    shd = OxmlElement("w:shd")
    shd.set(qn("w:val"), "clear")
    shd.set(qn("w:color"), "auto")
    shd.set(qn("w:fill"), color)
    tcpr.append(shd)


def shade_paragraph(p: Paragraph, color: str):
    shd = OxmlElement("w:shd")
    shd.set(qn("w:val"), "clear")
    shd.set(qn("w:color"), "auto")
    shd.set(qn("w:fill"), color)
    p._p.get_or_add_pPr().append(shd)


def mark_header_row(t: Table):
    trpr = t.rows[0]._tr.get_or_add_trPr()
    header = OxmlElement("w:tblHeader")
    trpr.append(header)


def set_cell(cell, value: str):
    p = cell.paragraphs[0]
    for r in list(p.runs):
        r._r.getparent().remove(r._r)
    p.add_run(value)


def set_cells(table: Table, column: int, values: list[str]):
    for row, value in zip(table.rows, values):
        set_cell(row.cells[column], value)


def set_row(row, values: list[str]):
    for cell, value in zip(row.cells, values):
        set_cell(cell, value)


# ---------------------------------------------------------------- Markdown

def strip_md(text: str) -> str:
    text = re.sub(r"!?\[([^\]]*)\]\([^)]+\)", r"\1", text)
    return text.replace("**", "").replace("`", "")


def add_inline(p: Paragraph, text: str, size=None, bold=False, color=None):
    text = re.sub(r"<br\s*/?>", " ", text).replace("\\|", "|").replace("\\*", "*").replace("\\_", "_")
    pos = 0

    def run(s, **fmt):
        if not s:
            return
        r = p.add_run(s)
        r.bold = fmt.get("bold") or bold or None
        r.italic = fmt.get("italic")
        if fmt.get("code"):
            r.font.name = "Consolas"
            r._r.get_or_add_rPr().get_or_add_rFonts().set(qn("w:hAnsi"), "Consolas")
        if size:
            r.font.size = size
        elif fmt.get("code"):
            r.font.size = Pt(9)
        if color:
            r.font.color.rgb = RGBColor.from_string(color)

    for m in INLINE.finditer(text):
        run(text[pos:m.start()])
        code, strong, link, italic = m.groups()
        if code:
            run(code[1:-1], code=True)
        elif strong:
            run(strong[2:-2], bold=True)
        elif link:
            label, url = re.match(r"!?\[([^\]]*)\]\(([^)]+)\)", link).groups()
            label = label.replace("`", "")
            run(label or url)
            if url.startswith("http") and label and label != url:
                run(f" ({url})")
        elif italic:
            run(italic, italic=True)
        pos = m.end()
    run(text[pos:])


def split_row(line: str) -> list[str]:
    line = line.strip()
    if line.startswith("|"):
        line = line[1:]
    if line.endswith("|") and not line.endswith("\\|"):
        line = line[:-1]
    return [c.strip() for c in re.split(r"(?<!\\)\|", line)]


def render(doc: TemplateDoc, source: Path, single: bool):
    lines = source.read_text(encoding="utf-8").splitlines()
    i, para, in_comment = 0, [], False
    skipped_title = False

    def flush():
        if para:
            doc.paragraph("Normal", " ".join(s.strip() for s in para))
            para.clear()

    while i < len(lines):
        line = lines[i]
        stripped = line.strip()
        if in_comment:
            in_comment = "-->" not in line
            i += 1
            continue
        if stripped.startswith("<!--"):
            flush()
            in_comment = "-->" not in stripped
            i += 1
            continue
        fence = re.match(r"^\s*(```+|~~~+)\s*([\w-]*)", line)
        if fence:
            flush()
            mark, lang = fence.groups()
            block = []
            i += 1
            while i < len(lines) and not lines[i].strip().startswith(mark):
                block.append(lines[i])
                i += 1
            doc.code(block, lang)
            i += 1
            continue
        heading = re.match(r"^(#{1,6})\s+(.*?)\s*#*$", stripped)
        if heading:
            flush()
            level = len(heading.group(1))
            if single:
                if level == 1 and not skipped_title:
                    skipped_title = True
                    i += 1
                    continue
                level -= 1
            doc.heading(level, heading.group(2))
            i += 1
            continue
        if stripped.startswith("|") and i + 1 < len(lines) and re.match(r"^\s*\|?\s*:?-{3,}", lines[i + 1]):
            flush()
            rows = [split_row(line)]
            i += 2
            while i < len(lines) and lines[i].strip().startswith("|"):
                rows.append(split_row(lines[i]))
                i += 1
            doc.table(rows)
            continue
        image = re.match(r"^!\[([^\]]*)\]\(([^)\s]+)\)", stripped)
        if image:
            flush()
            path = (source.parent / image.group(2)).resolve()
            if path.suffix.lower() in {".png", ".jpg", ".jpeg"} and path.exists():
                doc.image(path, image.group(1))
            else:
                doc.paragraph("Normal", f"[Image: {image.group(1) or image.group(2)}]")
            i += 1
            continue
        item = LIST_ITEM.match(line)
        if item:
            flush()
            indent, marker, text = item.groups()
            i += 1
            while i < len(lines) and lines[i].strip() and not LIST_ITEM.match(lines[i]) \
                    and lines[i].startswith(" ") and not lines[i].strip().startswith(("|", "```")):
                text += " " + lines[i].strip()
                i += 1
            depth = len(indent.expandtabs(4)) // 2
            if marker[0].isdigit():
                p = doc.paragraph("List Paragraph")
                add_inline(p, f"{marker} {text}")
            else:
                p = doc.paragraph("Bullet", None)
                add_inline(p, text)
            if depth:
                p.paragraph_format.left_indent = Cm(0.63 * (depth + 1))
            continue
        if stripped.startswith(">"):
            flush()
            quote = []
            while i < len(lines) and lines[i].strip().startswith(">"):
                quote.append(lines[i].strip()[1:].strip())
                i += 1
            p = doc.paragraph("Normal")
            p.paragraph_format.left_indent = Cm(0.6)
            add_inline(p, " ".join(quote))
            for r in p.runs:
                r.italic = True
            continue
        if re.match(r"^(-{3,}|\*{3,}|_{3,})$", stripped) or not stripped:
            flush()
            i += 1
            continue
        para.append(line)
        i += 1
    flush()


def about(doc: TemplateDoc, meta: dict, date: dt.date):
    doc.heading(1, "About this document")
    doc.paragraph("Normal", f"This document is part of the Advansys MDMS release candidate 0.1.0. It was generated on "
                            f"{date.isoformat()} by `tools/docs/build_word.py` from the Markdown sources listed below, "
                            "which remain the editable source. Each source starts a new chapter.")
    for s in meta["sources"]:
        doc.paragraph("Bullet", f"`{s}`")
    doc.paragraph("Normal", "Results are reported as PASS, FAIL, BLOCKED or NOT RUN, and only checks run on this build "
                            "count as evidence. Defaults labelled PROPOSED are not approved. Owner decisions that remain "
                            f"open: {OPEN_DECISIONS} (see `docs/project/open-decisions.md`).")


def build(meta: dict, template: Path, out: Path, date: dt.date):
    doc = TemplateDoc(template)
    if not meta.get("single"):
        about(doc, meta, date)
    for s in meta["sources"]:
        src = ROOT / s
        if not src.exists():
            raise FileNotFoundError(s)
        if not meta.get("single"):
            doc.page_break()
        render(doc, src, bool(meta.get("single")))
    doc.fill(meta, date, meta["sources"])
    doc.save(out / meta["file"])
    return len(doc.toc_entries)


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--template", default="AIS Template (1).docx")
    ap.add_argument("--out", default="docs/word")
    ap.add_argument("--date", default=dt.date.today().isoformat())
    ap.add_argument("--only", help="build only the file with this name")
    args = ap.parse_args()
    template = (ROOT / args.template) if not Path(args.template).is_absolute() else Path(args.template)
    if not template.exists():
        sys.exit(f"Template not found: {template}")
    date = dt.date.fromisoformat(args.date)
    for meta in DOCUMENTS:
        if args.only and meta["file"] != args.only:
            continue
        n = build(meta, template, ROOT / args.out, date)
        print(f"{meta['file']}: {n} contents entries")


if __name__ == "__main__":
    main()
