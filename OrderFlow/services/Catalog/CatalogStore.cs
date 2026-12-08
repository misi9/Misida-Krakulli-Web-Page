using Microsoft.Data.Sqlite;

sealed class CatalogStore
{
    private readonly string connectionString;

    public CatalogStore(string path)
    {
        path = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        connectionString = new SqliteConnectionStringBuilder { DataSource = path }.ToString();

        using var db = Open();
        using var command = db.CreateCommand();
        command.CommandText = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "schema.sql"));
        command.ExecuteNonQuery();
    }

    public List<Product> List()
    {
        using var db = Open();
        using var command = db.CreateCommand();
        command.CommandText = "SELECT id, name, price_cents FROM products ORDER BY name COLLATE NOCASE, id";
        using var rows = command.ExecuteReader();

        var products = new List<Product>();
        while (rows.Read())
            products.Add(ReadProduct(rows));
        return products;
    }

    public Product? Find(int id)
    {
        using var db = Open();
        using var command = db.CreateCommand();
        command.CommandText = "SELECT id, name, price_cents FROM products WHERE id = $id";
        command.Parameters.AddWithValue("$id", id);
        using var row = command.ExecuteReader();
        return row.Read() ? ReadProduct(row) : null;
    }

    public Product Create(ProductInput input)
    {
        using var db = Open();
        using var command = db.CreateCommand();
        command.CommandText = """
            INSERT INTO products (name, price_cents) VALUES ($name, $price)
            RETURNING id, name, price_cents
            """;
        AddProductParameters(command, input);
        using var row = command.ExecuteReader();
        row.Read();
        return ReadProduct(row);
    }

    public bool Update(int id, ProductInput input)
    {
        using var db = Open();
        using var command = db.CreateCommand();
        command.CommandText = "UPDATE products SET name = $name, price_cents = $price WHERE id = $id";
        command.Parameters.AddWithValue("$id", id);
        AddProductParameters(command, input);
        return command.ExecuteNonQuery() == 1;
    }

    public bool Delete(int id)
    {
        using var db = Open();
        using var command = db.CreateCommand();
        command.CommandText = "DELETE FROM products WHERE id = $id";
        command.Parameters.AddWithValue("$id", id);
        return command.ExecuteNonQuery() == 1;
    }

    private SqliteConnection Open()
    {
        var connection = new SqliteConnection(connectionString);
        connection.Open();
        return connection;
    }

    private static void AddProductParameters(SqliteCommand command, ProductInput input)
    {
        command.Parameters.AddWithValue("$name", input.Name!.Trim());
        command.Parameters.AddWithValue("$price", input.PriceCents);
    }

    private static Product ReadProduct(SqliteDataReader row) =>
        new(row.GetInt32(0), row.GetString(1), row.GetInt32(2));
}
