"""Check a disposable SQLite copy using the same schema and seed as the app."""

import sqlite3
from pathlib import Path

DATA = Path(__file__).resolve().parents[1] / "Data"


def main() -> None:
    with sqlite3.connect(":memory:") as db:
        db.execute("PRAGMA foreign_keys = ON")
        db.executescript((DATA / "schema.sql").read_text(encoding="utf-8"))
        db.executescript((DATA / "seed.sql").read_text(encoding="utf-8"))
        assert not db.execute("PRAGMA foreign_key_check").fetchall()
        for table, count in (
            ("products", 10),
            ("orders", 10),
            ("users", 10),
            ("pickup_points", 36),
        ):
            assert db.execute(f"SELECT COUNT(*) FROM {table}").fetchone() == (count,)
        assert db.execute(
            "SELECT ordered_on, delivery_on FROM orders WHERE id = 7"
        ).fetchone() == (None, "2023-04-26")
        assert db.execute("SELECT COUNT(*) FROM order_items").fetchone() == (20,)
        try:
            db.execute("DELETE FROM products WHERE id = 1")
        except sqlite3.IntegrityError:
            pass
        else:
            raise AssertionError("Deletion must fail while a product is referenced.")
    print("SQLite schema checks passed.")


if __name__ == "__main__":
    main()
