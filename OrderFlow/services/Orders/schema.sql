CREATE TABLE IF NOT EXISTS orders (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    status TEXT NOT NULL DEFAULT 'pending' CHECK (status IN ('pending', 'completed', 'cancelled')),
    created_at TEXT NOT NULL DEFAULT (strftime('%Y-%m-%dT%H:%M:%fZ', 'now'))
);

CREATE TABLE IF NOT EXISTS order_items (
    order_id INTEGER NOT NULL REFERENCES orders(id) ON DELETE CASCADE,
    position INTEGER NOT NULL CHECK (position >= 1),
    product_id INTEGER NOT NULL CHECK (product_id > 0),
    product_name TEXT NOT NULL,
    unit_price_cents INTEGER NOT NULL CHECK (unit_price_cents BETWEEN 1 AND 100000000),
    quantity INTEGER NOT NULL CHECK (quantity BETWEEN 1 AND 1000),
    PRIMARY KEY (order_id, position),
    UNIQUE (order_id, product_id)
);

CREATE VIEW IF NOT EXISTS order_item_details AS
SELECT order_id, position, product_id, product_name, unit_price_cents, quantity,
       unit_price_cents * quantity AS total_cents
FROM order_items;

CREATE VIEW IF NOT EXISTS order_details AS
SELECT orders.id, orders.status, orders.created_at,
       SUM(order_item_details.total_cents) AS total_cents
FROM orders
JOIN order_item_details ON order_item_details.order_id = orders.id
GROUP BY orders.id, orders.status, orders.created_at;

CREATE VIEW IF NOT EXISTS order_summary AS
SELECT COUNT(*) AS order_count,
       COUNT(CASE WHEN status = 'pending' THEN 1 END) AS pending_count,
       COALESCE(SUM(CASE WHEN status = 'completed' THEN total_cents END), 0) AS revenue_cents
FROM order_details;
