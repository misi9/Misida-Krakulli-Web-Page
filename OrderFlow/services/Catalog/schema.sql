CREATE TABLE IF NOT EXISTS products (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    name TEXT NOT NULL CHECK (length(trim(name)) BETWEEN 1 AND 100),
    price_cents INTEGER NOT NULL CHECK (price_cents BETWEEN 1 AND 100000000)
);

CREATE TABLE IF NOT EXISTS seed_history (name TEXT PRIMARY KEY);

BEGIN;
INSERT INTO products (name, price_cents)
SELECT 'Notebook', 1290 WHERE NOT EXISTS (SELECT 1 FROM seed_history WHERE name = 'demo-catalog')
UNION ALL
SELECT 'Penna stilografica', 850 WHERE NOT EXISTS (SELECT 1 FROM seed_history WHERE name = 'demo-catalog')
UNION ALL
SELECT 'Planner settimanale', 1590 WHERE NOT EXISTS (SELECT 1 FROM seed_history WHERE name = 'demo-catalog');
INSERT OR IGNORE INTO seed_history (name) VALUES ('demo-catalog');
COMMIT;
