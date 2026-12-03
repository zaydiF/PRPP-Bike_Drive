"""Export a one-page ER PDF from the Comfort SQLite schema."""

import sqlite3
from contextlib import closing
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
BOXES = {
    "product_type": (40, 405, 205),
    "material_type": (40, 247, 205),
    "product": (310, 390, 205),
    "product_workshop": (580, 365, 210),
    "workshop": (580, 205, 210),
}
LINKS = {
    ("product_type", "product"): (
        [(245, 352), (310, 352)],
        (254, 358),
        (291, 358),
    ),
    ("material_type", "product"): (
        [(245, 214), (277, 214), (277, 259), (310, 259)],
        (254, 218),
        (291, 265),
    ),
    ("product", "product_workshop"): (
        [(515, 315), (580, 315)],
        (523, 321),
        (561, 321),
    ),
    ("workshop", "product_workshop"): (
        [(685, 205), (685, 281)],
        (692, 214),
        (692, 268),
    ),
}


def diagram(connection: sqlite3.Connection) -> str:
    commands = []

    def text(x: int, y: int, size: int, value: str, bold: bool = False) -> str:
        font = "F2" if bold else "F1"
        value = value.replace("\\", "\\\\").replace("(", "\\(").replace(")", "\\)")
        return f"BT /{font} {size} Tf 1 0 0 1 {x} {y} Tm ({value}) Tj ET"

    tables = {
        row[0]
        for row in connection.execute(
            "SELECT name FROM sqlite_master WHERE type = 'table' ORDER BY name"
        )
    }
    if tables != BOXES.keys():
        raise ValueError("Update diagram layout to match the changed tables")
    links = set()
    commands += [
        "0.11 0.16 0.29 rg",
        text(40, 458, 25, "Comfort | Product database", True),
        text(40, 433, 11, "Entity relationships generated from SQLite schema metadata"),
    ]
    for table, (x, top, width) in BOXES.items():
        columns = connection.execute(f"PRAGMA table_info({table})").fetchall()
        foreign = {
            row[3]: row[2]
            for row in connection.execute(f"PRAGMA foreign_key_list({table})")
        }
        links.update((parent, table) for parent in foreign.values())
        unique_names = set()
        for index in connection.execute(f"PRAGMA index_list({table})"):
            if index[2] and index[3] == "u":
                fields = connection.execute(f"PRAGMA index_info({index[1]})").fetchall()
                if len(fields) == 1:
                    unique_names.add(fields[0][2])

        height = 33 + 17 * len(columns)
        commands += [
            "0.82 0.87 1 rg",
            f"{x} {top - 24} {width} 24 re f",
            "0.21 0.36 0.74 RG 1.1 w",
            f"{x} {top - height} {width} {height} re S",
            "0.11 0.16 0.29 rg",
            text(x + 10, top - 16, 12, table, True),
        ]
        for offset, column in enumerate(columns):
            _, name, _, _, _, pk_position = column
            markers = []
            if pk_position:
                markers.append(f"PK{pk_position}" if table == "product_workshop" else "PK")
            if name in foreign:
                markers.append("FK")
            if name in unique_names:
                markers.append("UQ")
            y = top - 40 - 17 * offset
            commands.append(text(x + 10, y, 10, name))
            commands.append(text(x + width - 52, y, 9, " / ".join(markers), True))

    if links != LINKS.keys():
        raise ValueError("Update diagram layout to match the changed foreign keys")
    for points, one, many in LINKS.values():
        path = " ".join(
            f"{x} {y} {'m' if index == 0 else 'l'}"
            for index, (x, y) in enumerate(points)
        )
        commands += [
            "0.21 0.36 0.74 RG 1.1 w",
            path + " S",
            text(*one, 9, "1", True),
            text(*many, 9, "0..*", True),
        ]
    commands += [
        "0.82 0.87 1 RG 1 w 40 89 m 790 89 l S",
        text(40, 66, 10, "PK = primary key; FK = foreign key; UQ = unique. PK1 + PK2 = composite key."),
        text(40, 45, 10, "Each child references one parent per link. Article is not unique."),
        text(40, 24, 10, "The product_catalog view derives total minutes; the total is not stored."),
    ]
    return "\n".join(commands) + "\n"


def write_pdf(path: Path, drawing: str) -> None:
    stream = drawing.encode("ascii")
    objects = [
        b"<< /Type /Catalog /Pages 2 0 R >>",
        b"<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
        b"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 830 485] "
        b"/Resources << /Font << /F1 4 0 R /F2 5 0 R >> >> /Contents 6 0 R >>",
        b"<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>",
        b"<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold >>",
        b"<< /Length %d >>\nstream\n" % len(stream) + stream + b"endstream",
    ]
    document = bytearray(b"%PDF-1.4\n")
    offsets = [0]
    for index, obj in enumerate(objects, 1):
        offsets.append(len(document))
        document.extend(b"%d 0 obj\n" % index + obj + b"\nendobj\n")
    xref = len(document)
    document.extend(b"xref\n0 %d\n0000000000 65535 f \n" % len(offsets))
    for offset in offsets[1:]:
        document.extend(b"%010d 00000 n \n" % offset)
    document.extend(
        b"trailer\n<< /Size %d /Root 1 0 R >>\nstartxref\n%d\n%%%%EOF\n"
        % (len(offsets), xref)
    )
    path.write_bytes(document)


def main() -> None:
    with closing(sqlite3.connect(":memory:")) as connection:
        connection.executescript((ROOT / "Database" / "schema.sql").read_text("utf-8"))
        drawing = diagram(connection)
    output = ROOT / "Docs" / "Comfort-ER.pdf"
    output.parent.mkdir(exist_ok=True)
    write_pdf(output, drawing)


if __name__ == "__main__":
    main()
