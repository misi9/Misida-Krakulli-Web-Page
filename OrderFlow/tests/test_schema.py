from pathlib import Path
import sqlite3
import unittest


SERVICES = Path(__file__).resolve().parents[1] / "services"


def initialize(database, service):
    schema = SERVICES / service / "schema.sql"
    database.executescript(schema.read_text(encoding="utf-8"))


class SchemaTests(unittest.TestCase):
    def setUp(self):
        self.database = sqlite3.connect(":memory:")
        self.addCleanup(self.database.close)
        self.database.execute("PRAGMA foreign_keys = ON")

    def add_item(self, order_id, position, product_id, name, price_cents, quantity):
        self.database.execute(
            """INSERT INTO order_items (order_id, position, product_id, product_name, unit_price_cents, quantity)
               VALUES (?, ?, ?, ?, ?, ?)""",
            (order_id, position, product_id, name, price_cents, quantity),
        )

    def test_catalog_seeds_once_and_does_not_restore_deleted_products(self):
        initialize(self.database, "Catalog")
        self.assertEqual(self.database.execute("SELECT COUNT(*) FROM products").fetchone(), (3,))
        self.database.execute("DELETE FROM products WHERE name = 'Notebook'")
        self.database.commit()
        initialize(self.database, "Catalog")
        self.assertEqual(self.database.execute("SELECT COUNT(*) FROM products").fetchone(), (2,))

    def test_order_views_group_lines_and_count_completed_revenue(self):
        initialize(self.database, "Orders")
        before = self.database.execute("SELECT * FROM order_summary").fetchone()
        self.assertEqual(before, (0, 0, 0))
        self.database.executemany("INSERT INTO orders (status) VALUES (?)", [("pending",), ("completed",), ("cancelled",)])
        for order_id in range(1, 4):
            self.add_item(order_id, 1, 1, "Notebook", 1290, 2)
            self.add_item(order_id, 2, 2, "Penna stilografica", 850, 1)

        line_totals = self.database.execute(
            "SELECT total_cents FROM order_item_details WHERE order_id = 1 ORDER BY position"
        ).fetchall()
        self.assertEqual(line_totals, [(2580,), (850,)])
        totals = self.database.execute("SELECT total_cents FROM order_details ORDER BY id").fetchall()
        self.assertEqual(totals, [(3430,), (3430,), (3430,)])
        self.assertEqual(self.database.execute("SELECT * FROM order_summary").fetchone(), (3, 1, 3430))

    def test_order_total_can_exceed_a_32_bit_integer(self):
        initialize(self.database, "Orders")
        self.database.execute("INSERT INTO orders DEFAULT VALUES")
        self.add_item(1, 1, 1, "Prodotto di prova", 100000000, 1000)
        self.add_item(1, 2, 2, "Altro prodotto di prova", 100000000, 1000)
        self.assertEqual(self.database.execute("SELECT total_cents FROM order_details").fetchone(), (200000000000,))

    def test_constraints_reject_invalid_values(self):
        initialize(self.database, "Catalog")
        initialize(self.database, "Orders")
        self.database.execute("INSERT INTO orders DEFAULT VALUES")
        self.add_item(1, 1, 1, "Notebook", 1290, 1)
        with self.assertRaises(sqlite3.IntegrityError):
            self.database.execute("INSERT INTO products (name, price_cents) VALUES ('Notebook', 0)")
        with self.assertRaises(sqlite3.IntegrityError):
            self.add_item(1, 2, 2, "Penna stilografica", 850, 0)
        with self.assertRaises(sqlite3.IntegrityError):
            self.add_item(1, 2, 1, "Notebook", 1290, 1)
        with self.assertRaises(sqlite3.IntegrityError):
            self.add_item(2, 1, 2, "Penna stilografica", 850, 1)


if __name__ == "__main__":
    unittest.main()
