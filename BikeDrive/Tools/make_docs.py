# /// script
# requires-python = ">=3.10"
# dependencies = ["reportlab>=4.2,<5", "python-docx>=1.1,<2"]
# ///
"""Draw the BikeDrive diagrams and assemble the real WPF screenshot report."""

from __future__ import annotations

import math
from pathlib import Path
import sqlite3
import struct

from docx import Document
from docx.shared import Inches, Pt, RGBColor
from reportlab.lib.colors import HexColor, white
from reportlab.pdfgen.canvas import Canvas

ROOT = Path(__file__).resolve().parents[1]
DOCS = ROOT / "Docs"
INK = HexColor("#282443")
ACCENT = HexColor("#483D8B")
PALE = HexColor("#F1EFFA")


def page(name, size, title, caption):
    canvas = Canvas(str(DOCS / name), pagesize=size)
    canvas.setTitle(title)
    canvas.setFillColor(INK)
    canvas.setFont("Helvetica-Bold", 21)
    canvas.drawString(34, size[1] - 38, title)
    canvas.setFont("Helvetica", 10)
    canvas.drawString(35, size[1] - 56, caption)
    return canvas


def arrow(canvas, points):
    canvas.setStrokeColor(ACCENT)
    canvas.setFillColor(ACCENT)
    canvas.setLineWidth(1.2)
    for (x1, y1), (x2, y2) in zip(points, points[1:]):
        canvas.line(x1, y1, x2, y2)
    x, y = points[-1]
    angle = math.atan2(y - points[-2][1], x - points[-2][0])
    head = canvas.beginPath()
    head.moveTo(x, y)
    for offset in (-0.48, 0.48):
        head.lineTo(x - 7 * math.cos(angle + offset), y - 7 * math.sin(angle + offset))
    head.close()
    canvas.drawPath(head, fill=1, stroke=0)


def er_diagram():
    positions = {
        "categories": (35, 554, 190), "manufacturers": (35, 473, 190),
        "suppliers": (35, 392, 190), "units": (35, 311, 190),
        "products": (325, 550, 195), "orders": (585, 550, 205),
        "order_items": (444, 270, 205), "order_statuses": (884, 560, 180),
        "pickup_points": (884, 480, 180), "users": (884, 399, 180),
        "roles": (884, 246, 180),
    }
    with sqlite3.connect(":memory:") as database:
        database.executescript((ROOT / "Data" / "schema.sql").read_text(encoding="utf-8"))
        names = {row[0] for row in database.execute(
            "SELECT name FROM sqlite_schema WHERE type='table' AND name NOT LIKE 'sqlite_%'"
        )}
        if names != positions.keys():
            raise ValueError("ER diagram layout must match the SQLite tables")
        columns = {name: database.execute(f"PRAGMA table_info({name})").fetchall() for name in names}
        links = {name: database.execute(f"PRAGMA foreign_key_list({name})").fetchall() for name in names}

    def field_y(table, field):
        idx = next(i for i, column in enumerate(columns[table]) if column[1] == field)
        return positions[table][1] - 30 - 15 * idx

    c = page("BikeDrive-ER.pdf", (1100, 650), "BikeDrive | SQLite entity relationships",
             "PK: primary key   FK: foreign key   Arrow points from the referencing row (many) to its parent (one).")
    for table, foreign in links.items():
        for _, _, parent, child_col, parent_col, *_ in foreign:
            x, top, width = positions[table]
            px, ptop, pwidth = positions[parent]
            start_y = field_y(table, child_col)
            stop_y = field_y(parent, parent_col)
            if table == "order_items":
                bottom = ptop - 23 - len(columns[parent]) * 15 - 5
                src_x = x if parent == "products" else x + width
                end_x = px + pwidth - 85 if parent == "products" else px + pwidth // 2
                route = [(src_x, start_y), (end_x, start_y), (end_x, bottom)]
            elif table == "users" and parent == "roles":
                source_bottom = top - 23 - len(columns[table]) * 15 - 5
                route = [(x + width / 2, source_bottom), (px + pwidth / 2, ptop)]
            elif px < x:
                route = [(x, start_y), (px + pwidth, stop_y)]
            else:
                route = [(x + width, start_y), (px, stop_y)]
            arrow(c, route)
    for table, (x, top, width) in positions.items():
        height = 28 + len(columns[table]) * 15
        c.setStrokeColor(ACCENT)
        c.setFillColor(PALE)
        c.rect(x, top - height, width, height, stroke=1, fill=1)
        c.setFillColor(ACCENT)
        c.rect(x, top - 20, width, 20, stroke=0, fill=1)
        c.setFillColor(white)
        c.setFont("Helvetica-Bold", 10)
        c.drawString(x + 8, top - 14, table)
        c.setFillColor(INK)
        c.setFont("Helvetica", 9)
        foreign_cols = {row[3] for row in links[table]}
        for _, name, kind, _, _, pk in columns[table]:
            marks = " ".join(filter(None, ("PK" if pk else "", "FK" if name in foreign_cols else "")))
            c.drawString(x + 8, field_y(table, name) - 3, name)
            c.drawRightString(x + width - 8, field_y(table, name) - 3, " ".join(filter(None, (kind, marks))))
    c.setFont("Helvetica", 10)
    c.drawString(35, 32, "order_items uses a composite primary key. Referenced products are restricted from deletion; deleting an order cascades to its lines.")
    c.save()


def shape(canvas, kind, center, size, text):
    x, y = center
    w, h = size
    canvas.setFillColor(PALE)
    canvas.setStrokeColor(ACCENT)
    if kind == "terminal":
        canvas.roundRect(x - w/2, y - h/2, w, h, 14, fill=1)
    elif kind == "process":
        canvas.rect(x - w/2, y - h/2, w, h, fill=1)
    elif kind == "connector":
        canvas.circle(x, y, h/2, fill=1)
    else:
        if kind == "decision":
            corners = [(x-w/2, y), (x, y+h/2), (x+w/2, y), (x, y-h/2)]
        else:
            corners = [(x-w/2, y-h/2), (x+w/2-13, y-h/2),
                       (x+w/2, y+h/2), (x-w/2+13, y+h/2)]
        outline = canvas.beginPath()
        outline.moveTo(*corners[0])
        for point in corners[1:]:
            outline.lineTo(*point)
        outline.close()
        canvas.drawPath(outline, fill=1)
    canvas.setFillColor(INK)
    canvas.setFont("Helvetica-Bold", 11)
    lines = text.splitlines()
    for i, line in enumerate(lines):
        canvas.drawCentredString(x, y - 4 + 7 * (len(lines) - 1) - 14 * i, line)


def flowchart():
    c = page("BikeDrive-flowchart.pdf", (920, 750), "BikeDrive | application algorithm",
             "GOST 19.701-90 flowchart symbols: terminal, input/output, process, decision, and connector.")
    nodes = [
        ("terminal", (450, 656), (95, 30), "Start"),
        ("process", (450, 605), (228, 42), "Open local SQLite catalog\nInitialize if absent"),
        ("data", (450, 545), (250, 40), "Show sign-in and accept\ncredentials or guest selection"),
        ("decision", (450, 478), (170, 60), "Guest selected?"),
        ("process", (93, 416), (142, 42), "Show guest catalog\nwithout filters"),
        ("decision", (450, 386), (212, 69), "Credentials valid?"),
        ("data", (696, 386), (172, 40), "Show sign-in error"),
        ("connector", (824, 386), (26, 26), "A"),
        ("connector", (824, 545), (26, 26), "A"),
        ("decision", (450, 296), (125, 63), "User role?"),
        ("process", (220, 207), (156, 48), "Client: view catalog\nwithout filters"),
        ("process", (450, 207), (200, 48), "Manager: search, filter, sort;\nview orders without editing"),
        ("process", (704, 207), (222, 48), "Admin: staff views and CRUD;\nvalidate and persist edits"),
        ("decision", (450, 102), (222, 62), "Back to sign-in?"),
        ("connector", (680, 102), (26, 26), "A"),
        ("terminal", (450, 32), (95, 30), "End"),
    ]
    for route in (
        [(450, 641), (450, 626)], [(450, 584), (450, 565)],
        [(450, 525), (450, 508)], [(811, 545), (574, 545)],
        [(365, 478), (93, 478), (93, 437)], [(450, 448), (450, 420.5)],
        [(556, 386), (610, 386)], [(782, 386), (811, 386)],
        [(450, 351.5), (450, 327.5)],
        [(387.5, 296), (220, 296), (220, 231)], [(450, 264.5), (450, 231)],
        [(512.5, 296), (704, 296), (704, 231)],
        [(93, 395), (93, 102), (339, 102)], [(220, 183), (220, 150), (450, 150), (450, 133)],
        [(450, 183), (450, 133)], [(704, 183), (704, 150), (450, 150), (450, 133)],
        [(561, 102), (667, 102)], [(450, 71), (450, 47)],
    ):
        arrow(c, route)
    for node in nodes:
        shape(c, *node)
    c.setFont("Helvetica", 10)
    for x, y, label in (
        (194, 485, "Yes"), (460, 435, "No"), (575, 393, "No"), (460, 338, "Yes"),
        (246, 302, "Client"), (461, 248, "Manager"), (648, 302, "Admin"),
        (597, 109, "Yes"), (460, 56, "No"),
    ):
        c.drawString(x, y, label)
    c.save()


def screenshot_report():
    captions = [
        ("01-login.png", "Sign-in", "The application starts with password sign-in and guest access."),
        ("02-invalid-login.png", "Invalid credentials", "The login form stays open and explains the failed sign-in."),
        ("03-guest.png", "Guest catalog", "A guest may browse the catalog but cannot open orders or apply staff filters."),
        ("04-manager-catalog.png", "Manager catalog", "Text search, the 19% discount range, and descending price order run together."),
        ("05-manager-orders.png", "Manager orders", "Order data is visible but the manager has no order edit controls."),
        ("06-admin-catalog.png", "Administrator catalog", "The administrator can add, change, or delete products."),
        ("07-product-editor.png", "Product editor", "The form loads the selected product; its internal ID is read-only."),
        ("08-order-editor.png", "Order editor", "The form loads order fields and the existing line items."),
    ]
    report = Document()
    report.core_properties.author = ""
    report.core_properties.title = "BikeDrive functional screenshots"
    normal = report.styles["Normal"]
    normal.font.name = "Arial"
    normal.font.size = Pt(10)
    normal.font.color.rgb = RGBColor(40, 36, 67)
    report.add_heading("BikeDrive functional screenshots", 0)
    report.add_paragraph("Views rendered by the actual WPF application against a disposable demo database.")
    for index, (file_name, title, description) in enumerate(captions):
        if index:
            report.add_page_break()
        report.add_heading(f"{index + 1}. {title}", level=1)
        report.add_paragraph(description)
        image = DOCS / "Screenshots" / file_name
        with image.open("rb") as file:
            header = file.read(24)
        if header[:8] != b"\x89PNG\r\n\x1a\n":
            raise ValueError(f"Invalid PNG: {image}")
        width, height = struct.unpack(">II", header[16:24])
        report.add_picture(str(image), width=Inches(min(6.3, 7.5 * width / height)))
    report.save(DOCS / "BikeDrive-screenshots.docx")


if __name__ == "__main__":
    DOCS.mkdir(exist_ok=True)
    er_diagram()
    flowchart()
    screenshot_report()
