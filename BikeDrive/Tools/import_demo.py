# /// script
# requires-python = ">=3.10"
# dependencies = ["openpyxl>=3.1,<4"]
# ///
"""Convert the authorized BikeDrive exercise workbooks into a SQLite seed."""

import argparse
import base64
import hashlib
import secrets
from datetime import datetime
from decimal import Decimal
from pathlib import Path

from openpyxl import load_workbook

ROOT = Path(__file__).resolve().parents[1]
ITERATIONS = 210_000
ROLES = {"Авторизированный клиент": 1, "Менеджер": 2, "Администратор": 3}


def rows(path: Path, *, header: bool = True) -> list[tuple]:
    workbook = load_workbook(path, data_only=True, read_only=True)
    try:
        values = [r for r in workbook.active.values if r[0] is not None]
    finally:
        workbook.close()
    return values[int(header) :]


def sql_value(value: object) -> str:
    if value is None:
        return "NULL"
    if isinstance(value, int):
        return str(value)
    return "'" + str(value).replace("'", "''") + "'"


def insert(table: str, *values: object) -> str:
    return f"INSERT INTO {table} VALUES ({', '.join(map(sql_value, values))});"


def as_date(value: object, *, invalid_order_date: bool = False) -> str | None:
    if isinstance(value, datetime):
        return value.date().isoformat()
    if invalid_order_date and value == "30.02.2023":
        return None
    raise ValueError("Unexpected date in the order workbook.")


def minor_units(value: object) -> int:
    scaled = Decimal(str(value)) * 100
    if scaled != scaled.to_integral_value():
        raise ValueError("Unexpected precision in the product workbook.")
    return int(scaled)


def seed(source: Path) -> str:
    statements = [
        "-- BikeDrive exercise data. Passwords are PBKDF2-HMAC-SHA256 only.",
        "-- Order 7: the source date 30.02.2023 is invalid; ordered_on is NULL.",
    ]
    for name, identity in ROLES.items():
        statements.append(insert("roles", identity, name))

    user_ids = {}
    users = rows(source / "user_import.xlsx")
    if len(users) != 10 or any(
        row[0] not in ROLES or not isinstance(row[3], str) or len(row[3]) != 6
        for row in users
    ):
        raise ValueError("Unexpected account data; do not import without approval.")
    for identity, (role, name, login, password, *_) in enumerate(users, 1):
        salt = secrets.token_bytes(16)
        digest = hashlib.pbkdf2_hmac("sha256", password.encode(), salt, ITERATIONS)
        user_ids[name.strip()] = identity
        statements.append(
            insert(
                "users",
                identity,
                ROLES[role],
                name.strip(),
                login.strip(),
                base64.b64encode(salt).decode(),
                base64.b64encode(digest).decode(),
            )
        )

    points = rows(next(source.glob("П*import.xlsx")), header=False)
    for identity, (address, *_) in enumerate(points, 1):
        statements.append(insert("pickup_points", identity, address.strip()))

    dictionaries: dict[str, dict[str, int]] = {}

    def lookup(table: str, value: str) -> int:
        key = value.strip()
        entries = dictionaries.setdefault(table, {})
        if key not in entries:
            entries[key] = len(entries) + 1
            statements.append(insert(table, entries[key], key))
        return entries[key]

    product_ids = {}
    for identity, row in enumerate(rows(source / "Tovar.xlsx"), 1):
        article, name, unit, price, supplier, maker, category, off, stock, desc, photo = row
        product_ids[article.strip()] = identity
        statements.append(
            insert(
                "products",
                identity,
                article.strip(),
                name.strip(),
                lookup("categories", category),
                (desc or "").strip(),
                lookup("manufacturers", maker),
                lookup("suppliers", supplier),
                minor_units(price),
                lookup("units", unit),
                int(stock),
                minor_units(off or 0),
                f"Assets/{Path(photo).stem}.JPG" if photo else None,
            )
        )

    for row in rows(next(source.glob("З*import.xlsx"))):
        identity, articles, ordered, delivery, point, name, code, status, *_ = row
        statements.append(
            insert(
                "orders",
                int(identity),
                lookup("order_statuses", status),
                int(point),
                user_ids[name.strip()],
                str(code),
                as_date(ordered, invalid_order_date=identity == 7),
                as_date(delivery),
            )
        )
        parts = [part.strip() for part in articles.split(",")]
        for article, count in zip(parts[::2], parts[1::2], strict=True):
            statements.append(
                insert("order_items", int(identity), product_ids[article], int(count))
            )
    return "\n".join(statements) + "\n"


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("fixture_folder", type=Path)
    args = parser.parse_args()
    (ROOT / "Data" / "seed.sql").write_text(
        seed(args.fixture_folder), encoding="utf-8", newline="\n"
    )
    print("Demo seed written; no plaintext credentials exported.")


if __name__ == "__main__":
    main()
