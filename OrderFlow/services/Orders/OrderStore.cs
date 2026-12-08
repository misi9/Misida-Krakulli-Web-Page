using Microsoft.Data.Sqlite;

sealed class OrderStore
{
    private readonly string connectionString;

    public OrderStore(string path)
    {
        path = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = path,
            ForeignKeys = true
        }.ToString();

        using var db = Open();
        Initialize(db);
    }

    private static void Initialize(SqliteConnection db)
    {
        using var transaction = db.BeginTransaction();
        using var command = db.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "PRAGMA user_version";
        var version = (long)command.ExecuteScalar()!;
        if (version == 1)
        {
            transaction.Commit();
            return;
        }
        if (version != 0)
            throw new InvalidOperationException($"Versione del database Ordini non supportata: {version}.");

        command.CommandText = "SELECT EXISTS(SELECT 1 FROM sqlite_master WHERE type = 'table' AND name = 'orders')";
        var hasLegacyOrders = (long)command.ExecuteScalar()! == 1;
        if (hasLegacyOrders)
        {
            command.CommandText = """
                DROP VIEW IF EXISTS order_summary;
                DROP VIEW IF EXISTS order_details;
                ALTER TABLE orders RENAME TO single_product_orders;
                """;
            command.ExecuteNonQuery();
        }

        command.CommandText = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "schema.sql"));
        command.ExecuteNonQuery();

        if (hasLegacyOrders)
        {
            command.CommandText = """
                INSERT INTO orders (id, status, created_at)
                SELECT id, status, created_at FROM single_product_orders;

                INSERT INTO order_items (order_id, position, product_id, product_name, unit_price_cents, quantity)
                SELECT id, 1, product_id, product_name, unit_price_cents, quantity FROM single_product_orders;

                INSERT INTO sqlite_sequence (name, seq)
                SELECT 'orders', seq FROM sqlite_sequence
                WHERE name = 'single_product_orders'
                  AND NOT EXISTS (SELECT 1 FROM sqlite_sequence WHERE name = 'orders');

                UPDATE sqlite_sequence
                SET seq = MAX(seq, COALESCE((SELECT seq FROM sqlite_sequence WHERE name = 'single_product_orders'), 0))
                WHERE name = 'orders';

                DROP TABLE single_product_orders;
                """;
            command.ExecuteNonQuery();
        }

        command.CommandText = "PRAGMA user_version = 1";
        command.ExecuteNonQuery();
        transaction.Commit();
    }

    public List<Order> List()
    {
        using var db = Open();
        return ReadOrders(db);
    }

    public Order? Find(int id)
    {
        using var db = Open();
        return ReadOrders(db, id).SingleOrDefault();
    }

    public Order Create(IReadOnlyList<OrderItem> items)
    {
        using var db = Open();
        using var transaction = db.BeginTransaction();
        using var insert = db.CreateCommand();
        insert.Transaction = transaction;
        insert.CommandText = "INSERT INTO orders DEFAULT VALUES RETURNING id";
        var id = checked((int)(long)insert.ExecuteScalar()!);

        InsertItems(db, transaction, id, items);
        var order = ReadOrders(db, id, transaction).Single();
        transaction.Commit();
        return order;
    }

    public Order? Update(Order original, IReadOnlyList<OrderItem> items)
    {
        using var db = Open();
        using var transaction = db.BeginTransaction();
        var current = ReadOrders(db, original.Id, transaction).SingleOrDefault();
        if (current is null || current.Status != "pending" || !current.Items.SequenceEqual(original.Items))
            return null;

        using var delete = db.CreateCommand();
        delete.Transaction = transaction;
        delete.CommandText = "DELETE FROM order_items WHERE order_id = $id";
        delete.Parameters.AddWithValue("$id", original.Id);
        delete.ExecuteNonQuery();

        InsertItems(db, transaction, original.Id, items);
        var order = ReadOrders(db, original.Id, transaction).Single();
        transaction.Commit();
        return order;
    }

    private static void InsertItems(SqliteConnection db, SqliteTransaction transaction, int id,
        IReadOnlyList<OrderItem> items)
    {
        using var insert = db.CreateCommand();
        insert.Transaction = transaction;
        insert.CommandText = """
            INSERT INTO order_items (order_id, position, product_id, product_name, unit_price_cents, quantity)
            VALUES ($orderId, $position, $productId, $name, $price, $quantity)
            """;
        insert.Parameters.AddWithValue("$orderId", id);
        var position = insert.Parameters.Add("$position", SqliteType.Integer);
        var productId = insert.Parameters.Add("$productId", SqliteType.Integer);
        var name = insert.Parameters.Add("$name", SqliteType.Text);
        var price = insert.Parameters.Add("$price", SqliteType.Integer);
        var quantity = insert.Parameters.Add("$quantity", SqliteType.Integer);

        for (var index = 0; index < items.Count; index++)
        {
            var item = items[index];
            position.Value = index + 1;
            productId.Value = item.ProductId;
            name.Value = item.ProductName;
            price.Value = item.UnitPriceCents;
            quantity.Value = item.Quantity;
            insert.ExecuteNonQuery();
        }
    }

    public bool UpdateStatus(int id, string status)
    {
        using var db = Open();
        using var command = db.CreateCommand();
        command.CommandText = "UPDATE orders SET status = $status WHERE id = $id AND status = 'pending'";
        command.Parameters.AddWithValue("$status", status);
        command.Parameters.AddWithValue("$id", id);
        return command.ExecuteNonQuery() == 1;
    }

    public OrderSummary Summary()
    {
        using var db = Open();
        using var command = db.CreateCommand();
        command.CommandText = "SELECT order_count, pending_count, revenue_cents FROM order_summary";
        using var row = command.ExecuteReader();
        row.Read();
        return new OrderSummary(row.GetInt64(0), row.GetInt64(1), row.GetInt64(2));
    }

    private SqliteConnection Open()
    {
        var connection = new SqliteConnection(connectionString);
        connection.Open();
        return connection;
    }

    private static List<Order> ReadOrders(SqliteConnection db, int? id = null, SqliteTransaction? transaction = null)
    {
        using var command = db.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            SELECT orders.id, orders.status, orders.created_at, orders.total_cents,
                   items.product_id, items.product_name, items.unit_price_cents, items.quantity, items.total_cents
            FROM order_details AS orders
            JOIN order_item_details AS items ON items.order_id = orders.id
            """;
        if (id is not null)
        {
            command.CommandText += "\nWHERE orders.id = $id";
            command.Parameters.AddWithValue("$id", id.Value);
        }
        command.CommandText += "\nORDER BY orders.id DESC, items.position";

        using var rows = command.ExecuteReader();
        var orders = new List<Order>();
        Order? current = null;
        while (rows.Read())
        {
            var orderId = rows.GetInt32(0);
            if (current is null || current.Id != orderId)
            {
                current = new Order(orderId, rows.GetString(1), rows.GetString(2), rows.GetInt64(3), []);
                orders.Add(current);
            }

            current.Items.Add(new OrderItem(rows.GetInt32(4), rows.GetString(5), rows.GetInt32(6),
                rows.GetInt32(7), rows.GetInt64(8)));
        }

        return orders;
    }
}
