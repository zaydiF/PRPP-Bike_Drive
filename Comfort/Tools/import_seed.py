"""Create seed.sql from the five original Comfort XLSX workbooks."""

import argparse
import re
import sqlite3
from decimal import Decimal
from pathlib import Path
from xml.etree import ElementTree as ET
from zipfile import ZipFile

NS = {"s": "http://schemas.openxmlformats.org/spreadsheetml/2006/main"}
SOURCES = {
    "Material_type": ("Тип материала", "Процент потерь сырья"),
    "Product_type": ("Тип продукции", "Коэффициент типа продукции"),
    "Products": (
        "Тип продукции",
        "Наименование продукции",
        "Артикул",
        "Минимальная стоимость для партнера",
        "Основной материал",
    ),
    "Workshops": ("Название цеха", "Тип цеха", "Количество человек для производства"),
    "Product_workshops": (
        "Наименование продукции",
        "Название цеха",
        "Время изготовления, ч",
    ),
}


def workbook_rows(directory: Path, source: str) -> list[tuple[str, ...]]:
    path = directory / f"{source}_import.xlsx"
    width = len(SOURCES[source])
    with ZipFile(path) as book:
        strings = [
            "".join(node.text or "" for node in entry.findall(".//s:t", NS))
            for entry in ET.fromstring(book.read("xl/sharedStrings.xml"))
        ]
        sheet = ET.fromstring(book.read("xl/worksheets/sheet1.xml"))
        rows = []
        for row in sheet.findall(".//s:row", NS):
            cells = {}
            for cell in row.findall("s:c", NS):
                value = cell.findtext("s:v", namespaces=NS)
                if value is None:
                    continue
                column = re.sub(r"\d+$", "", cell.attrib["r"])
                cells[column] = strings[int(value)] if cell.get("t") == "s" else value
            if cells:
                if sorted(cells) != [chr(65 + index) for index in range(width)]:
                    raise ValueError(f"{path.name}: unexpected cells in row {row.get('r')}")
                rows.append(tuple(cells[chr(65 + index)] for index in range(width)))
    if not rows or tuple(value.strip() for value in rows[0]) != SOURCES[source]:
        raise ValueError(f"{path.name}: unexpected headers")
    return rows[1:]


def key(text: str) -> str:
    return " ".join(text.split())


def identifiers(rows: list[tuple[str, ...]], column: int = 0) -> dict[str, int]:
    result = {}
    for row_id, row in enumerate(rows, 1):
        name = key(row[column])
        if name in result:
            raise ValueError(f"Ambiguous foreign-key name: {name!r}")
        result[name] = row_id
    return result


def excel_decimal(raw: str) -> Decimal:
    # Excel represents numeric cells with at most 15 significant digits.
    return Decimal(format(Decimal(raw), ".15g"))


def whole(value: Decimal) -> int:
    if value != value.to_integral_value():
        raise ValueError(f"Expected a whole value, got {value}")
    return int(value)


def sql_literal(value: str | int | Decimal) -> str:
    if isinstance(value, str):
        return "'" + value.replace("'", "''") + "'"
    return str(value)


def insert(table: str, columns: str, rows: list[tuple]) -> str:
    values = ",\n".join(
        "    (" + ", ".join(map(sql_literal, row)) + ")" for row in rows
    )
    return f"INSERT INTO {table} ({columns}) VALUES\n{values};"


def seed_sql(input_directory: Path) -> str:
    types = workbook_rows(input_directory, "Product_type")
    materials = workbook_rows(input_directory, "Material_type")
    workshops = workbook_rows(input_directory, "Workshops")
    products = workbook_rows(input_directory, "Products")
    assignments = workbook_rows(input_directory, "Product_workshops")
    type_ids = identifiers(types)
    material_ids = identifiers(materials)
    workshop_ids = identifiers(workshops)
    product_ids = identifiers(products, 1)
    statements = [
        "-- Comfort workbook fixtures. Regenerate using Tools/import_seed.py.",
        insert(
            "product_type",
            "product_type_id, name, coefficient",
            [(i, name, excel_decimal(value)) for i, (name, value) in enumerate(types, 1)],
        ),
        insert(
            "material_type",
            "material_type_id, name, loss_fraction",
            [
                (i, name, excel_decimal(value))
                for i, (name, value) in enumerate(materials, 1)
            ],
        ),
        insert(
            "workshop",
            "workshop_id, name, category, worker_count",
            [
                (i, name, category, whole(excel_decimal(workers)))
                for i, (name, category, workers) in enumerate(workshops, 1)
            ],
        ),
        insert(
            "product",
            "product_id, product_type_id, name, article, partner_price_cents, material_type_id",
            [
                (
                    i,
                    type_ids[key(type_name)],
                    name,
                    article,
                    whole(excel_decimal(price) * 100),
                    material_ids[key(material_name)],
                )
                for i, (type_name, name, article, price, material_name) in enumerate(
                    products, 1
                )
            ],
        ),
        insert(
            "product_workshop",
            "product_id, workshop_id, duration_minutes",
            [
                (
                    product_ids[key(product_name)],
                    workshop_ids[key(workshop_name)],
                    whole(excel_decimal(hours) * 60),
                )
                for product_name, workshop_name, hours in assignments
            ],
        ),
    ]
    return "\n\n".join(statements) + "\n"


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("input_directory", type=Path)
    args = parser.parse_args()
    database_dir = Path(__file__).resolve().parents[1] / "Database"
    seed = seed_sql(args.input_directory)
    connection = sqlite3.connect(":memory:")
    with connection:
        connection.executescript((database_dir / "schema.sql").read_text("utf-8"))
        connection.executescript(seed)
        violations = connection.execute("PRAGMA foreign_key_check").fetchall()
        if violations:
            raise ValueError(f"Foreign-key violations: {violations}")
    connection.close()
    (database_dir / "seed.sql").write_text(seed, encoding="utf-8", newline="\n")


if __name__ == "__main__":
    main()
