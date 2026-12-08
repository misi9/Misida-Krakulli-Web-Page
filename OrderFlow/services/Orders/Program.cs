using System.Net;

var builder = WebApplication.CreateBuilder(args);
var orders = new OrderStore(builder.Configuration["DatabasePath"] ?? "data/orders.db");
builder.Services.AddHttpClient("Catalog", client =>
{
    client.BaseAddress = new Uri(builder.Configuration["CatalogUrl"] ?? "http://127.0.0.1:5081/");
    client.Timeout = TimeSpan.FromSeconds(5);
});
var app = builder.Build();

app.MapGet("/api/orders", () => orders.List());
app.MapGet("/api/orders/{id:int}", (int id) =>
    orders.Find(id) is { } order ? Results.Ok(order) : Results.NotFound());
app.MapGet("/api/dashboard", () => orders.Summary());

app.MapPost("/api/orders", (
    OrderInput input, IHttpClientFactory clients, CancellationToken cancellationToken) =>
    SaveItems(input, clients, cancellationToken, items =>
    {
        var order = orders.Create(items);
        return Results.Created($"/api/orders/{order.Id}", order);
    }));

app.MapPut("/api/orders/{id:int}", async (
    int id, OrderInput input, IHttpClientFactory clients, CancellationToken cancellationToken) =>
{
    var order = orders.Find(id);
    if (order is null)
        return Results.NotFound();
    if (order.Status != "pending")
        return Results.Conflict(new { message = "Puoi modificare solo gli ordini in attesa." });

    return await SaveItems(input, clients, cancellationToken, items =>
        orders.Update(order, items) is { } updated
            ? Results.Ok(updated)
            : Results.Conflict(new { message = "L’ordine è cambiato. Ricarica i dati prima di modificarlo." }),
        order.Items);
});

app.MapPatch("/api/orders/{id:int}/status", (int id, StatusInput input) =>
{
    if (input.Status is not ("completed" or "cancelled"))
        return Results.BadRequest(new { message = "Stato non valido." });

    if (orders.UpdateStatus(id, input.Status))
        return Results.NoContent();

    var order = orders.Find(id);
    if (order is null)
        return Results.NotFound();

    // A repeat of the same request has the same result.
    return order.Status == input.Status
        ? Results.NoContent()
        : Results.Conflict(new { message = "L’ordine è già chiuso." });
});

app.Run();

static async Task<IResult> SaveItems(OrderInput input, IHttpClientFactory clients,
    CancellationToken cancellationToken, Func<List<OrderItem>, IResult> save, List<OrderItem>? existing = null)
{
    var lines = input.GetItems();
    if (lines.Length == 0 || lines.Any(line => line is null || line.ProductId <= 0 || line.Quantity is < 1 or > 1000))
        return Results.BadRequest(new { message = "Seleziona almeno un prodotto e indica una quantità da 1 a 1000 per ogni riga." });

    if (lines.Select(line => line!.ProductId).Distinct().Count() != lines.Length)
        return Results.BadRequest(new { message = "Usa una sola riga per ciascun prodotto." });

    var previousItems = (existing ?? []).ToDictionary(item => item.ProductId);
    using var catalog = clients.CreateClient("Catalog");
    var items = new List<OrderItem>();
    try
    {
        foreach (var line in lines)
        {
            if (previousItems.TryGetValue(line!.ProductId, out var previous))
            {
                items.Add(previous with
                {
                    Quantity = line.Quantity,
                    TotalCents = (long)previous.UnitPriceCents * line.Quantity
                });
                continue;
            }

            using var response = await catalog.GetAsync($"api/products/{line.ProductId}", cancellationToken);
            if (response.StatusCode == HttpStatusCode.NotFound)
                return Results.BadRequest(new { message = "Un prodotto selezionato non è più disponibile." });

            response.EnsureSuccessStatusCode();
            var product = await response.Content.ReadFromJsonAsync<CatalogProduct>(cancellationToken);
            if (product is null)
                return CatalogUnavailable();

            items.Add(new OrderItem(product.Id, product.Name, product.PriceCents, line.Quantity,
                (long)product.PriceCents * line.Quantity));
        }
    }
    catch (HttpRequestException)
    {
        return CatalogUnavailable();
    }
    catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
    {
        return CatalogUnavailable();
    }
    catch (System.Text.Json.JsonException)
    {
        return CatalogUnavailable();
    }

    return save(items);
}

static IResult CatalogUnavailable() =>
    Results.Json(new { message = "Catalogo non disponibile. Riprova tra poco." }, statusCode: 503);

record CatalogProduct(int Id, string Name, int PriceCents);
record OrderLineInput(int ProductId, int Quantity);
record OrderInput(OrderLineInput?[]? Items, int? ProductId, int? Quantity)
{
    public OrderLineInput?[] GetItems() =>
        Items ?? (ProductId is int id && Quantity is int quantity ? [new(id, quantity)] : []);
}
record StatusInput(string? Status);
record OrderItem(int ProductId, string ProductName, int UnitPriceCents, int Quantity, long TotalCents);
record Order(int Id, string Status, string CreatedAt, long TotalCents, List<OrderItem> Items)
{
    // Keep the original fields available for clients reading a single-product order.
    private OrderItem? SingleItem => Items.Count == 1 ? Items[0] : null;
    public int? ProductId => SingleItem?.ProductId;
    public string? ProductName => SingleItem?.ProductName;
    public int? UnitPriceCents => SingleItem?.UnitPriceCents;
    public int? Quantity => SingleItem?.Quantity;
}
record OrderSummary(long OrderCount, long PendingCount, long RevenueCents);
